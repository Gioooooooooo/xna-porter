"""Decoded wave banks for the runtime mixer (xna/native/audio): XACT .xwb -> .cmwb.

Every entry is decoded at build time (XMA by FFmpeg, see content/xma.py; PCM and ADPCM
entries of PC-style banks are decoded the same way through a WAV wrapper) and stored in a
codec the PPU decodes for free while mixing:

  IMA ADPCM  (default) Microsoft IMA ADPCM blocks (FFmpeg's adpcm_ima_wav encoder),
             4 bits per sample: 1024-byte blocks for banks kept in memory, 2048-byte blocks
             for streamed banks
  PCM16      16-bit big-endian PCM in 1024-frame blocks (4x the size; best quality)
  Vorbis     (streamed banks only) one Ogg Vorbis file per entry (FFmpeg's libvorbis), about a
             third of IMA ADPCM at quality 3; the runtime's stream thread decodes it with
             stb_vorbis into 1024-frame blocks of 16-bit PCM, so block_align is 1024 x 2 x channels
             and the stored size is the Ogg file's

at the entry's own sample rate and channel count (the mixer resamples to 48 kHz).

.cmwb layout (big-endian):

  0   char[4]  'CMWB'
  4   u32      version (1)
  8   u32      flags: bit 0 = streamed (the runtime reads blocks from disk while playing)
  12  u32      entry count
  16  u32      data offset (start of the wave data; 2048-aligned for streamed banks)
  20  char[32] bank name (XACT szBankName: sound banks refer to wave banks by this name)
  52  u32[3]   reserved
  64  entries, 32 bytes each:
      u8 codec (1 PCM16 BE, 2 IMA ADPCM, 4 Ogg Vorbis), u8 channels, u16 block align (bytes, all channels),
      u32 sample rate, u32 frames, u32 frames per block, u32 offset (from the data offset),
      u32 size, u32 loop start (frames), u32 loop length (frames, 0 = no loop region)
  data offset: the waves, each a whole number of blocks

A JSON manifest (<bank>.cmwb.json) lists every entry with its XACT source fields, the
decoded length and the signal checks of content/xma.analyze.
"""
from __future__ import annotations

import array
import hashlib
import json
import math
import os
import struct
import sys
import time
from concurrent.futures import ThreadPoolExecutor

from . import xact, xma

CODEC_PCM16BE, CODEC_IMA, CODEC_VORBIS = 1, 2, 4
CODEC_NAMES = {"pcm16": CODEC_PCM16BE, "ima": CODEC_IMA, "vorbis": CODEC_VORBIS}
CODEC_LABEL = {v: k for k, v in CODEC_NAMES.items()}
VORBIS_QUALITY = 3.0     # libvorbis -q:a (build_audio.py --vorbis-quality)
PCM_BLOCK_FRAMES = 1024
IMA_BLOCK_MEMORY = 1024
IMA_BLOCK_STREAM = 2048
STREAM_ALIGN = 2048
MEMORY_ALIGN = 16
FLAG_STREAMED = 1
CACHE_VERSION = 3

# checks of a decoded wave (content/xma.analyze). Samples are converted to 16 bits with
# clamping: FFmpeg's float output exceeds 1.0 on loud effects (up to 1.67 in Charlie
# Murder's fx bank), and the Xbox 360's XMA decoder also delivers clamped 16-bit PCM (as
# Xenia models it), so the clipping is the console's.
MIN_RMS_DB = -75.0      # quieter than this over the whole wave: silent decode
MAX_HF_RATIO = 1.2      # above this the manifest notes the wave as noise-like (white noise ~2.0)
MAX_DURATION_DEFICIT = 1024   # FFmpeg returns Duration - (384..768) for XMA


class AudioBuildError(Exception):
    pass


# ----------------------------------------------------------------------------- IMA ADPCM

IMA_STEPS = [7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80,
             88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598,
             658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327,
             3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289,
             16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767]
IMA_INDEX = [-1, -1, -1, -1, 2, 4, 6, 8]


def ima_frames_per_block(block_align: int, channels: int) -> int:
    return (block_align // channels - 4) * 2 + 1


def decode_ima_block(blk: bytes, channels: int) -> list:
    """Reference decoder of one Microsoft IMA ADPCM block -> interleaved samples, as the runtime
    decodes it (xna/native/audio/cmaudio.c): per channel a 4-byte header {i16 LE sample,
    u8 step index, 0}, then groups of 4 bytes per channel (8 nibbles, low nibble first); the
    difference is ((2n + 1) * step) >> 3, the reconstruction FFmpeg's encoder tracks."""
    pred, idx, out = [], [], [[] for _ in range(channels)]
    for c in range(channels):
        p, i = struct.unpack_from("<hB", blk, 4 * c)
        pred.append(p)
        idx.append(min(88, i))
        out[c].append(p)
    o = 4 * channels
    while o + 4 * channels <= len(blk):
        for c in range(channels):
            for byte in blk[o + 4 * c:o + 4 * c + 4]:
                for nib in (byte & 15, byte >> 4):
                    step = IMA_STEPS[idx[c]]
                    d = ((2 * (nib & 7) + 1) * step) >> 3
                    pred[c] = max(-32768, min(32767, pred[c] - d if nib & 8 else pred[c] + d))
                    idx[c] = max(0, min(88, idx[c] + IMA_INDEX[nib & 7]))
                    out[c].append(pred[c])
        o += 4 * channels
    return [out[c][k] for k in range(len(out[0])) for c in range(channels)]


def decode_entry_blocks(d: dict) -> array.array:
    """A .cmwb entry (codec, channels, block_align, frames, data) back to 16-bit samples."""
    ch, align, frames = d["channels"], d["block_align"], d["frames"]
    out = array.array("h")
    if d["codec"] == CODEC_IMA:
        for o in range(0, len(d["data"]), align):
            out.extend(decode_ima_block(d["data"][o:o + align], ch))
    else:
        out.frombytes(d["data"])
        if sys.byteorder == "little":
            out.byteswap()
    del out[frames * ch:]
    return out


def snr_db(ref: array.array, test: array.array) -> float:
    n = min(len(ref), len(test))
    s = sum(v * v for v in ref[:n])
    e = sum((a - b) * (a - b) for a, b in zip(ref[:n], test[:n]))
    return round(10 * math.log10(s / e), 1) if e and s else 999.0


def _swapped(pcm: array.array) -> bytes:
    a = array.array("h", pcm)
    a.byteswap()
    return a.tobytes()


def encode(ffmpeg: str, pcm: array.array, channels: int, rate: int, codec: int, ima_block: int) -> dict:
    """16-bit samples -> runtime codec blocks."""
    frames = len(pcm) // channels
    if codec == CODEC_VORBIS:
        raw = pcm.tobytes() if sys.byteorder == "little" else _swapped(pcm)
        ogg = xma.ffmpeg_run(ffmpeg, ["-f", "s16le", "-ar", str(rate), "-ac", str(channels), "-i", "pipe:0",
                                      "-c:a", "libvorbis", "-q:a", "%g" % VORBIS_QUALITY, "-f", "ogg", "pipe:1"], raw)
        if ogg[:4] != b"OggS":
            raise AudioBuildError("FFmpeg did not write an Ogg stream")
        return {"codec": CODEC_VORBIS, "channels": channels, "rate": rate, "frames": frames,
                "block_align": PCM_BLOCK_FRAMES * 2 * channels, "frames_per_block": PCM_BLOCK_FRAMES, "data": ogg}
    if codec == CODEC_IMA:
        raw = pcm.tobytes() if sys.byteorder == "little" else _swapped(pcm)
        wav = xma.parse_wav(xma.ffmpeg_run(ffmpeg, ["-f", "s16le", "-ar", str(rate), "-ac", str(channels), "-i", "pipe:0",
                                                    "-c:a", "adpcm_ima_wav", "-block_size", str(ima_block), "-f", "wav", "pipe:1"], raw))
        if wav.get("tag") != 0x11 or wav["channels"] != channels:
            raise AudioBuildError(f"unexpected FFmpeg output format {wav.get('tag')}/{wav.get('channels')}")
        align = wav["block_align"]
        fpb = wav.get("samples_per_block") or ima_frames_per_block(align, channels)
        if fpb != ima_frames_per_block(align, channels):
            raise AudioBuildError(f"IMA block of {align} bytes with {fpb} frames")
        nblocks = max(1, (frames + fpb - 1) // fpb)
        data = wav["data"][:nblocks * align]
        if len(data) < nblocks * align:
            raise AudioBuildError("IMA data shorter than its sample count")
        return {"codec": CODEC_IMA, "channels": channels, "rate": rate, "frames": frames,
                "block_align": align, "frames_per_block": fpb, "data": data}
    align = PCM_BLOCK_FRAMES * 2 * channels
    nblocks = max(1, (frames + PCM_BLOCK_FRAMES - 1) // PCM_BLOCK_FRAMES)
    data = (_swapped(pcm) if sys.byteorder == "little" else pcm.tobytes()).ljust(nblocks * align, b"\0")
    return {"codec": CODEC_PCM16BE, "channels": channels, "rate": rate, "frames": frames,
            "block_align": align, "frames_per_block": PCM_BLOCK_FRAMES, "data": data}


# ----------------------------------------------------------------------------- one entry

def _decode_source(ffmpeg: str, wb: xact.WaveBank, e: xact.WaveEntry, raw: bytes) -> array.array:
    f = e.format
    if f.codec == "XMA":
        return xma.decode_xma(ffmpeg, raw, f.channels, f.rate, e.duration, e.loop_start, e.loop_length)
    if f.codec == "PCM":
        if f.bits_per_sample == 16:
            a = array.array("h")
            a.frombytes(raw[:len(raw) // 2 * 2])
            if wb.big_endian != (sys.byteorder == "big"):
                a.byteswap()
            return a
        return array.array("h", ((b - 128) << 8 for b in raw))
    if f.codec == "ADPCM":   # MS ADPCM (PC banks): FFmpeg decodes it from a WAV wrapper
        align = f.block_align
        spb = (align // f.channels - 7) * 2 + 2
        coefs = [(256, 0), (512, -256), (0, 0), (192, 64), (240, 0), (460, -208), (392, -232)]
        ext = struct.pack("<HH", spb, len(coefs)) + b"".join(struct.pack("<hh", a, b) for a, b in coefs)
        fmt = struct.pack("<HHIIHHH", 2, f.channels, f.rate, f.rate * align // spb, align, 4, len(ext)) + ext
        body = b"WAVE" + b"fmt " + struct.pack("<I", len(fmt)) + fmt + b"data" + struct.pack("<I", len(raw)) + raw
        pcm = xma.ffmpeg_run(ffmpeg, ["-f", "wav", "-i", "pipe:0", "-f", "s16le", "pipe:1"],
                             b"RIFF" + struct.pack("<I", len(body)) + body)
        a = array.array("h")
        a.frombytes(pcm)
        if sys.byteorder == "big":
            a.byteswap()
        return a
    raise AudioBuildError(f"entry {e.index}: codec {f.codec} not handled (WMA wave banks are not supported)")


def build_entry(ffmpeg: str, xwb_path: str, wb: xact.WaveBank, e: xact.WaveEntry, codec: int, ima_block: int,
                cache_dir: str | None, measure_snr: bool) -> dict:
    with open(xwb_path, "rb") as f:
        f.seek(e.offset)
        raw = f.read(e.length)
    key = hashlib.sha1(raw + struct.pack(">IIIIIII", CACHE_VERSION, codec, ima_block, e.format.raw, e.duration,
                                         int(measure_snr),
                                         int(VORBIS_QUALITY * 100) if codec == CODEC_VORBIS else 0)).hexdigest()[:20]
    cpath = os.path.join(cache_dir, f"{key}.bin") if cache_dir else None
    if cpath and os.path.exists(cpath):
        with open(cpath, "rb") as f:
            n, = struct.unpack(">I", f.read(4))
            meta = json.loads(f.read(n))
            meta["data"] = f.read()
        if len(meta["data"]) == meta["size"]:
            meta["cached"] = True
            return meta
    pcm = _decode_source(ffmpeg, wb, e, raw)
    ch = e.format.channels
    if len(pcm) // ch == 0:
        raise AudioBuildError(f"entry {e.index}: FFmpeg returned no samples")
    d = encode(ffmpeg, pcm, ch, e.format.rate, codec, ima_block)
    d["check"] = xma.analyze(pcm, ch)
    if e.format.codec == "XMA":
        d["xma_frames"] = xma.frame_count(raw)
    if measure_snr and codec == CODEC_IMA:
        d["ima_snr_db"] = snr_db(pcm, decode_entry_blocks(d))
    d["size"] = len(d["data"])
    if cpath:
        meta = {k: v for k, v in d.items() if k != "data"}
        blob = json.dumps(meta).encode()
        tmp = cpath + f".{os.getpid()}.{id(d)}.tmp"
        with open(tmp, "wb") as f:
            f.write(struct.pack(">I", len(blob)) + blob + d["data"])
        os.replace(tmp, cpath)
    return d


# ----------------------------------------------------------------------------- bank

def write_cmwb(out_path: str, name: str, decoded: list, loops: list, streamed: bool):
    align = STREAM_ALIGN if streamed else MEMORY_ALIGN
    n = len(decoded)
    head = 64 + 32 * n
    data_off = (head + align - 1) // align * align
    table = b""
    pos = 0
    places = []
    for d, (ls, ll) in zip(decoded, loops):
        pos = (pos + align - 1) // align * align
        table += struct.pack(">BBHIIIIIII", d["codec"], d["channels"], d["block_align"], d["rate"], d["frames"],
                             d["frames_per_block"], pos, len(d["data"]), ls, ll)
        places.append(pos)
        pos += len(d["data"])
    nm = name.encode("latin-1")[:31]
    header = b"CMWB" + struct.pack(">IIII", 1, FLAG_STREAMED if streamed else 0, n, data_off) + nm.ljust(32, b"\0")
    header = header.ljust(64, b"\0")
    tmp = out_path + ".tmp"
    with open(tmp, "wb") as f:
        f.write(header + table)
        f.write(b"\0" * (data_off - head))
        for p, d in zip(places, decoded):
            cur = f.tell() - data_off
            if cur < p:
                f.write(b"\0" * (p - cur))
            f.write(d["data"])
    os.replace(tmp, out_path)


def read_cmwb(path: str, with_data: bool = False) -> dict:
    with open(path, "rb") as f:
        head = f.read(64)
        if head[:4] != b"CMWB":
            raise AudioBuildError(f"{path}: not a CMWB file")
        ver, flags, n, data_off = struct.unpack_from(">IIII", head, 4)
        name = head[20:52].split(b"\0", 1)[0].decode("latin-1")
        table = f.read(32 * n)
        entries = []
        for i in range(n):
            c, ch, al, rate, frames, fpb, off, size, ls, ll = struct.unpack_from(">BBHIIIIIII", table, 32 * i)
            d = {"codec": c, "channels": ch, "block_align": al, "rate": rate, "frames": frames,
                 "frames_per_block": fpb, "offset": off, "size": size, "loop_start": ls, "loop_length": ll}
            if with_data:
                f.seek(data_off + off)
                d["data"] = f.read(size)
            entries.append(d)
    return {"version": ver, "streamed": bool(flags & FLAG_STREAMED), "name": name, "data_offset": data_off,
            "entries": entries}


def build_wavebank(xwb_path: str, out_path: str, ffmpeg: str, codec: int = CODEC_IMA, streamed: bool | None = None,
                   jobs: int = 8, cache_dir: str | None = None, snr_every: int = 0, log=print) -> dict:
    """Decode every entry of an XACT wave bank and write the runtime wave bank (.cmwb) and its
    manifest (.cmwb.json). snr_every=N measures the IMA quality on every Nth entry."""
    wb = xact.read_wavebank_header(xwb_path)
    if streamed is None:
        streamed = wb.streaming
    if codec == CODEC_VORBIS and not streamed:
        raise AudioBuildError("Vorbis is for streamed banks only (the runtime decodes it on the stream thread)")
    ima_block = IMA_BLOCK_STREAM if streamed else IMA_BLOCK_MEMORY
    bank = os.path.splitext(os.path.basename(xwb_path))[0]
    t0 = time.time()
    if cache_dir:
        os.makedirs(cache_dir, exist_ok=True)

    def work(e):
        try:
            return build_entry(ffmpeg, xwb_path, wb, e, codec, ima_block, cache_dir,
                               bool(snr_every) and e.index % snr_every == 0)
        except Exception as ex:   # noqa: BLE001 - reported per entry
            return {"error": f"{type(ex).__name__}: {ex}"}

    with ThreadPoolExecutor(max(1, jobs)) as ex:
        decoded = list(ex.map(work, wb.entries))
    errors = [(e.index, d["error"]) for e, d in zip(wb.entries, decoded) if "error" in d]
    if errors:
        raise AudioBuildError(f"{bank}: {len(errors)} entries failed, first: {errors[0]}")
    loops = [(e.loop_start, e.loop_length) for e in wb.entries]
    write_cmwb(out_path, wb.name, decoded, loops, streamed)
    manifest = []
    problems = []
    for e, d in zip(wb.entries, decoded):
        chk = d["check"]
        m = {"index": e.index, "name": e.name, "source_bytes": e.length, "xact_format": e.format.describe(),
             "xact_duration": e.duration, "xma_frames": d.get("xma_frames"), "frames": d["frames"],
             "rate": d["rate"], "channels": d["channels"], "codec": d["codec"], "bytes": d["size"],
             "loop": [e.loop_start, e.loop_length], "seek_table_last": e.seek_table[-1] if e.seek_table else None,
             "check": chk}
        if "ima_snr_db" in d:
            m["ima_snr_db"] = d["ima_snr_db"]
        why = []
        if d.get("xma_frames") is not None and d["xma_frames"] * xma.XMA_FRAME_SAMPLES != e.duration:
            why.append("xma frames x 512 != Duration")
        deficit = e.duration - d["frames"]
        if e.format.codec == "XMA" and not 0 <= deficit <= MAX_DURATION_DEFICIT:
            why.append(f"decoded {d['frames']} frames for Duration {e.duration}")
        if chk["rms_db"] < MIN_RMS_DB:
            why.append(f"silent ({chk['rms_db']} dBFS)")
        if chk["hf_ratio"] > MAX_HF_RATIO:
            # noise-like content (crowds, hiss, crackle) is legitimate; garbage from a wrong
            # wrapping would also be uncorrelated between channels and near full scale
            m["note"] = f"noise-like (hf ratio {chk['hf_ratio']})"
            if chk.get("lr_corr", 1.0) < 0.05 and chk["rms_db"] > -6.0:
                why.append("noise-like, uncorrelated and loud: likely a bad decode")
        if why:
            m["problems"] = why
            problems.append((e.index, why))
        manifest.append(m)
    with open(out_path + ".json", "w", encoding="utf-8") as f:
        json.dump({"bank": wb.name, "source": os.path.basename(xwb_path), "streamed": streamed,
                   "codec": CODEC_LABEL[codec], "entries": manifest}, f, indent=1)
    deficits = [e.duration - d["frames"] for e, d in zip(wb.entries, decoded)]
    snrs = sorted(d["ima_snr_db"] for d in decoded if "ima_snr_db" in d)
    rep = {"bank": bank, "file": os.path.basename(out_path), "entries": len(decoded), "streamed": streamed,
           "xact_streaming": wb.streaming, "codecs_in": sorted({e.format.codec for e in wb.entries}),
           "codec": CODEC_LABEL[codec],
           "source_bytes": sum(e.length for e in wb.entries), "out_bytes": os.path.getsize(out_path),
           "pcm16_bytes": sum(d["frames"] * d["channels"] * 2 for d in decoded),
           "seconds": round(sum(d["frames"] / d["rate"] for d in decoded), 1),
           "channels": {str(c): sum(d["channels"] == c for d in decoded) for c in (1, 2)},
           "xma_frames_x512_equal_duration": sum(1 for e, d in zip(wb.entries, decoded)
                                                 if d.get("xma_frames") is not None and d["xma_frames"] * 512 == e.duration),
           "duration_minus_decoded": {"min": min(deficits), "max": max(deficits), "values": sorted(set(deficits))[:12]},
           "rms_db_range": [min(d["check"]["rms_db"] for d in decoded), max(d["check"]["rms_db"] for d in decoded)],
           "hf_ratio_max": max(d["check"]["hf_ratio"] for d in decoded),
           "noise_like": sum(1 for d in decoded if d["check"]["hf_ratio"] > MAX_HF_RATIO),
           "clipped_samples": sum(d["check"]["clipped"] for d in decoded),
           "ima_snr_db": {"measured": len(snrs), "min": snrs[0], "median": snrs[len(snrs) // 2]} if snrs else None,
           "problems": problems, "loop_regions": sum(1 for e in wb.entries if e.loop_length),
           "cached": sum(1 for d in decoded if d.get("cached")), "build_seconds": round(time.time() - t0, 1)}
    log(json.dumps(rep))
    return rep
