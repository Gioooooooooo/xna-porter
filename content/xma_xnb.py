"""XNB audio assets (XNA 4.0 SoundEffect and Song) -> runtime one-wave banks (docs/AUDIO.md).

SoundEffectReader data (after the 7-bit type id, little-endian framing):

    u32 format size, byte[] format     WAVEFORMATEX(+extension): PCM (0x0001), MS ADPCM
                                       (0x0002) or, for the Xbox 360, XMA2 (0x0166); the
                                       structure itself is little-endian on Windows and
                                       big-endian on the Xbox 360 (detected from wFormatTag)
    u32 data size, byte[] data         the samples / packets
    i32 loop start, i32 loop length    in samples
    i32 duration                       milliseconds

SongReader data: string stream file name (relative to the .xnb), then the duration (ms) as an
object (7-bit type id of Int32Reader, i32); the
stream file (WMA on Windows) is decoded with FFmpeg.

Outputs, next to the asset (same layout as a .cmwb, content/xma_banks.py):

    <asset>.cmsnd    one in-memory entry (SoundEffect)
    <asset>.cmsong   one streamed entry (Song)
"""
from __future__ import annotations

import array
import os
import struct
import sys
from concurrent.futures import ThreadPoolExecutor

from . import lzx, xma, xma_banks, xnb


def peek_primary_reader(path: str):
    """Reader base name of an XNB's primary object, decompressing only the first LZX frame."""
    with open(path, "rb") as f:
        data = f.read()
    platform, version, flags, file_size, dsize, start = xnb.parse_header(data)
    if version != 5 or flags & xnb.FLAG_LZ4:
        return None, None
    if flags & xnb.FLAG_LZX:
        head = lzx.decompress_xnb(data[start:], min(dsize, 0x8000))
    else:
        head = data[start:]
    r = xnb.BinReader(head)
    readers = [xnb.TypeReaderInfo(r.string(), r.i32()) for _ in range(r.int7())]
    r.int7()
    tid = r.int7()
    return (readers[tid - 1].base if 0 < tid <= len(readers) else None), platform


def _fmt_fields(fmt: bytes):
    tag_le, = struct.unpack_from("<H", fmt, 0)
    big = tag_le not in (0x0001, 0x0002, 0x0011, 0x0165, 0x0166, 0xFFFE)
    e = ">" if big else "<"
    tag, ch, rate, abps, align, bits = struct.unpack_from(e + "HHIIHH", fmt, 0)
    return big, e, tag, ch, rate, align, bits


def _le_waveformat(fmt: bytes) -> bytes:
    """The same WAVEFORMATEX(+extension) in little-endian, as a RIFF 'fmt ' chunk wants it."""
    big, e, tag, ch, rate, align, bits = _fmt_fields(fmt)
    if not big:
        return fmt
    out = bytearray(struct.pack("<HHIIHH", *struct.unpack_from(">HHIIHH", fmt, 0)))
    if len(fmt) >= 18:
        cb, = struct.unpack_from(">H", fmt, 16)
        out += struct.pack("<H", cb)
        ext = fmt[18:18 + cb]
        if tag == 0x0166 and len(ext) >= 34:
            out += struct.pack("<HIIIIIIIBBH", *struct.unpack_from(">HIIIIIIIBBH", ext, 0)) + ext[34:]
        elif tag == 0x0002 and len(ext) >= 4:
            spb, nc = struct.unpack_from(">HH", ext, 0)
            out += struct.pack("<HH", spb, nc)
            out += b"".join(struct.pack("<hh", *struct.unpack_from(">hh", ext, 4 + 4 * i)) for i in range(nc))
        else:
            out += ext
    return bytes(out)


def read_soundeffect(path: str) -> dict:
    x = xnb.read_xnb(path)
    r = x.reader()
    tid = r.int7()
    if tid == 0 or x.readers[tid - 1].base != "SoundEffectReader":
        raise xma_banks.AudioBuildError(f"{path}: not a SoundEffect")
    fmt = r.bytes(r.u32())
    data = r.bytes(r.u32())
    loop_start, loop_length, duration_ms = r.i32(), r.i32(), r.i32()
    big, e, tag, ch, rate, align, bits = _fmt_fields(fmt)
    return {"format": fmt, "big_endian": big, "tag": tag, "channels": ch, "rate": rate, "block_align": align,
            "bits": bits, "data": data, "loop_start": loop_start, "loop_length": loop_length,
            "duration_ms": duration_ms, "platform": x.platform}


def decode_soundeffect(ffmpeg: str, se: dict) -> array.array:
    tag, ch = se["tag"], se["channels"]
    if tag == 0x0001 and se["bits"] == 16:
        a = array.array("h")
        a.frombytes(se["data"][:len(se["data"]) // 2 * 2])
        if se["big_endian"] != (sys.byteorder == "big"):
            a.byteswap()
        return a
    if tag == 0x0001 and se["bits"] == 8:
        return array.array("h", ((b - 128) << 8 for b in se["data"]))
    fmt = _le_waveformat(se["format"])
    body = b"WAVE" + b"fmt " + struct.pack("<I", len(fmt)) + fmt + b"data" + struct.pack("<I", len(se["data"])) + se["data"]
    if len(se["data"]) & 1:
        body += b"\0"
    pcm = xma.ffmpeg_run(ffmpeg, ["-f", "wav", "-i", "pipe:0", "-f", "s16le", "-ac", str(ch), "pipe:1"],
                         b"RIFF" + struct.pack("<I", len(body)) + body)
    a = array.array("h")
    a.frombytes(pcm[:len(pcm) // (2 * ch) * 2 * ch])
    if sys.byteorder == "big":
        a.byteswap()
    return a


def read_song(path: str) -> dict:
    x = xnb.read_xnb(path)
    r = x.reader()
    tid = r.int7()
    if tid == 0 or x.readers[tid - 1].base != "SongReader":
        raise xma_banks.AudioBuildError(f"{path}: not a Song")
    name = r.string()
    # XNA 4.0 writes the duration with WriteObject<int>: a 7-bit type id (Int32Reader) first
    duration = 0
    if r.remaining() >= 5:
        r.int7()
        duration = r.i32()
    elif r.remaining() >= 4:
        duration = r.i32()
    return {"stream": name, "duration_ms": duration}


def convert_one(game: str, out: str, rel: str, ffmpeg: str, codec: int, stream_codec: int | None = None) -> dict | None:
    src = os.path.join(game, rel)
    try:
        kind, platform = peek_primary_reader(src)
    except Exception:  # noqa: BLE001 - not an audio asset we can read
        return None
    if kind not in ("SoundEffectReader", "SongReader"):
        return None
    base = os.path.splitext(rel)[0]
    rep = {"file": rel, "kind": kind[:-6], "platform": platform}
    try:
        if kind == "SoundEffectReader":
            se = read_soundeffect(src)
            pcm = decode_soundeffect(ffmpeg, se)
            d = xma_banks.encode(ffmpeg, pcm, se["channels"], se["rate"], codec, xma_banks.IMA_BLOCK_MEMORY)
            p = os.path.join(out, base + ".cmsnd")
            os.makedirs(os.path.dirname(p), exist_ok=True)
            xma_banks.write_cmwb(p, os.path.basename(base), [d],
                                 [(max(0, se["loop_start"]), max(0, se["loop_length"]))], False)
            rep.update(format=hex(se["tag"]), channels=se["channels"], rate=se["rate"], frames=d["frames"],
                       duration_ms=se["duration_ms"], check=xma.analyze(pcm, se["channels"]))
        else:
            song = read_song(src)
            stream = os.path.join(os.path.dirname(src), song["stream"])
            pcm, ch, rate = xma.decode_file(ffmpeg, stream)
            d = xma_banks.encode(ffmpeg, pcm, ch, rate, stream_codec or codec, xma_banks.IMA_BLOCK_STREAM)
            p = os.path.join(out, base + ".cmsong")
            os.makedirs(os.path.dirname(p), exist_ok=True)
            xma_banks.write_cmwb(p, os.path.basename(base), [d], [(0, 0)], True)
            rep.update(stream=song["stream"], channels=ch, rate=rate, frames=d["frames"],
                       duration_ms=song["duration_ms"], check=xma.analyze(pcm, ch))
        rep["out"] = os.path.relpath(p, out)
    except Exception as ex:  # noqa: BLE001 - reported per asset
        rep["error"] = f"{type(ex).__name__}: {ex}"
    return rep


def convert_all(game: str, out: str, rels: list, ffmpeg: str, codec: int, jobs: int = 8,
                stream_codec: int | None = None) -> list:
    """SoundEffects in `codec` (in memory), Songs in `stream_codec` (streamed; default `codec`)."""
    with ThreadPoolExecutor(max(1, jobs)) as ex:
        res = list(ex.map(lambda rel: convert_one(game, out, rel, ffmpeg, codec, stream_codec), rels))
    res = [r for r in res if r]
    for r in res:
        print(r)
    return res
