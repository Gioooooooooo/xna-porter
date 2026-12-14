"""XMA (Xbox 360) audio: container wrapping for FFmpeg, packet parsing, decoding and checks.

XACT wave banks store XMA2 as bare packets: 2048-byte packets grouped in 64 KB blocks, no
container. FFmpeg's xma2 decoder (libavcodec/wmaprodec.c) reads them from a RIFF WAVE whose
'fmt ' chunk is an XMA2WAVEFORMATEX (xma2defs.h), which riff_xma2() builds:

    WAVEFORMATEX  wFormatTag 0x0166, nChannels, nSamplesPerSec, nAvgBytesPerSec,
                  nBlockAlign, wBitsPerSample 16, cbSize 34
    u16 NumStreams      1 (XACT entries are one mono or one stereo stream)
    u32 ChannelMask     0x4 (front center) for mono, 0x3 (front left/right) for stereo
    u32 SamplesEncoded  the entry's Duration (frames x 512)
    u32 BytesPerBlock   65536
    u32 PlayBegin, PlayLength, LoopBegin, LoopLength   0, 0 and the entry's loop region
    u8  LoopCount, u8 EncoderVersion   0 (255 when the entry loops), 4
    u16 BlockCount      ceil(data bytes / BytesPerBlock)

XMA2 packet header (big-endian u32 at the start of every 2048-byte packet):

    bits 31-26  frame count (frames that start in this packet)
    bits 25-11  bit offset of the first frame header after this header
    bits 10-8   metadata (1 in XACT banks; 0 in some final packets)
    bits  7-0   packet skip count (packets of other streams that follow; 0 here)

Every XMA frame decodes to 512 samples per channel; XACT's Duration is the sum of the frame
counts times 512 (checked on all 655 waves of Charlie Murder, see docs/AUDIO.md). FFmpeg
returns 384 to 768 fewer samples: it applies the start/end skip that the encoder writes
into the first and last frames, i.e. it returns the encoder's input length. That is the
length the runtime plays.
"""
from __future__ import annotations

import array
import math
import os
import struct
import subprocess
import sys

XMA_PACKET = 2048
XMA_BLOCK = 0x10000
XMA_FRAME_SAMPLES = 512


class XmaError(Exception):
    pass


def riff_xma2(data: bytes, channels: int, rate: int, samples: int, loop_start: int = 0,
              loop_length: int = 0, block: int = XMA_BLOCK) -> bytes:
    """A RIFF WAVE holding the XMA2 packets of one wave bank entry (52-byte XMA2WAVEFORMATEX)."""
    if channels not in (1, 2):
        raise XmaError(f"{channels} channels: XACT XMA entries are mono or stereo")
    blocks = max(1, (len(data) + block - 1) // block)
    fmt = struct.pack("<HHIIHHH", 0x166, channels, rate, rate * channels * 2, channels * 2, 16, 34)
    fmt += struct.pack("<HIIIIIIIBBH", 1, 0x4 if channels == 1 else 0x3, samples, block, 0, 0,
                       loop_start, loop_length, 255 if loop_length else 0, 4, blocks)
    body = b"WAVE" + b"fmt " + struct.pack("<I", len(fmt)) + fmt + b"data" + struct.pack("<I", len(data)) + data
    if len(data) & 1:
        body += b"\0"
    return b"RIFF" + struct.pack("<I", len(body)) + body


def packets(data: bytes) -> list:
    """XMA2 packet headers: [(frame_count, first_frame_bit_offset, metadata, skip_count)]."""
    out = []
    for o in range(0, len(data) - 3, XMA_PACKET):
        h, = struct.unpack_from(">I", data, o)
        out.append((h >> 26, (h >> 11) & 0x7FFF, (h >> 8) & 7, h & 0xFF))
    return out


def frame_count(data: bytes) -> int:
    return sum(p[0] for p in packets(data))


# ----------------------------------------------------------------------------- FFmpeg

def find_ffmpeg(explicit: str | None = None) -> str:
    """FFmpeg with the xma2 decoder: --ffmpeg, $FFMPEG, then PATH."""
    for c in (explicit, os.environ.get("FFMPEG")):
        if c and os.path.isfile(c):
            return c
    return explicit or "ffmpeg"


def ffmpeg_run(ffmpeg: str, args: list, data: bytes | None) -> bytes:
    cp = subprocess.run([ffmpeg, "-hide_banner", "-nostdin", "-loglevel", "error"] + args,
                        input=data, capture_output=True)
    if cp.returncode != 0:
        raise XmaError(f"ffmpeg failed ({cp.returncode}): {cp.stderr.decode(errors='replace')[:400]}")
    return cp.stdout


def ffmpeg_has_encoder(ffmpeg: str, name: str) -> bool:
    try:
        out = subprocess.run([ffmpeg, "-hide_banner", "-encoders"], capture_output=True).stdout.decode(errors="replace")
    except OSError:
        return False
    return any(line.split()[1:2] == [name] for line in out.splitlines() if line.strip())


def ffmpeg_has_decoder(ffmpeg: str, name: str) -> bool:
    try:
        out = subprocess.run([ffmpeg, "-hide_banner", "-decoders"], capture_output=True).stdout.decode(errors="replace")
    except OSError:
        return False
    return any(line.split()[1:2] == [name] for line in out.splitlines() if len(line.split()) > 1)


def decode_xma(ffmpeg: str, data: bytes, channels: int, rate: int, samples: int,
               loop_start: int = 0, loop_length: int = 0) -> array.array:
    """XMA2 packets -> interleaved signed 16-bit samples (host order) at the stored rate."""
    riff = riff_xma2(data, channels, rate, samples, loop_start, loop_length)
    pcm = ffmpeg_run(ffmpeg, ["-f", "wav", "-i", "pipe:0", "-f", "s16le", "-acodec", "pcm_s16le", "pipe:1"], riff)
    a = array.array("h")
    a.frombytes(pcm[:len(pcm) // (2 * channels) * 2 * channels])
    if sys.byteorder == "big":
        a.byteswap()
    return a


def parse_wav(buf: bytes) -> dict:
    """Minimal RIFF WAVE reader: format tag, channels, rate, block align, IMA samples per
    block, 'fact' and the data chunk (a streamed WAV with an unknown data size takes the rest)."""
    if buf[:4] != b"RIFF" or buf[8:12] != b"WAVE":
        raise XmaError("not a RIFF WAVE")
    o = 12
    out = {}
    while o + 8 <= len(buf):
        cid = buf[o:o + 4]
        size, = struct.unpack_from("<I", buf, o + 4)
        if cid == b"data" and (size == 0 or size == 0xFFFFFFFF or o + 8 + size > len(buf)):
            size = len(buf) - o - 8
        body = buf[o + 8:o + 8 + size]
        if cid == b"fmt ":
            tag, ch, rate, _abps, align, bits = struct.unpack_from("<HHIIHH", body, 0)
            if tag == 0xFFFE and len(body) >= 26:
                tag, = struct.unpack_from("<H", body, 24)
            out.update(tag=tag, channels=ch, rate=rate, block_align=align, bits=bits)
            if tag == 0x11 and len(body) >= 20:
                out["samples_per_block"], = struct.unpack_from("<H", body, 18)
        elif cid == b"fact":
            out["fact"], = struct.unpack_from("<I", body, 0)
        elif cid == b"data":
            out["data"] = body
        o += 8 + size + (size & 1)
    if "data" not in out:
        raise XmaError("no data chunk")
    return out


def decode_file(ffmpeg: str, path: str, rate: int | None = None, channels: int | None = None):
    """Any file FFmpeg reads (WMA songs, WAV, ...) -> (samples, channels, rate) as 16-bit PCM."""
    args = ["-i", path, "-vn"]
    if rate:
        args += ["-ar", str(rate)]
    if channels:
        args += ["-ac", str(channels)]
    wav = parse_wav(ffmpeg_run(ffmpeg, args + ["-f", "wav", "-acodec", "pcm_s16le", "pipe:1"], None))
    a = array.array("h")
    d = wav["data"]
    a.frombytes(d[:len(d) // (2 * wav["channels"]) * 2 * wav["channels"]])
    if sys.byteorder == "big":
        a.byteswap()
    return a, wav["channels"], wav["rate"]


# ----------------------------------------------------------------------------- checks

def analyze(pcm: array.array, channels: int, limit: int = 1 << 18) -> dict:
    """Signal statistics used to reject a bad decode: level (RMS / peak in dBFS), the number of
    clipped samples, leading silence, the high-frequency ratio E[(x[n]-x[n-1])^2] / E[x^2]
    (2 for white noise, i.e. garbage; well below 1 for music and effects) and, for stereo,
    the correlation of the two channels. Waves longer than `limit` frames are measured on 16
    evenly spaced windows (leading silence always on the whole wave)."""
    n = len(pcm) // channels
    if n == 0:
        return {"frames": 0, "rms_db": -120.0, "peak_db": -120.0, "hf_ratio": 0.0, "clipped": 0, "lead_silence": 0}
    if n <= limit:
        windows = [(0, n)]
    else:
        w = limit // 16
        windows = [(k * (n - w) // 15, w) for k in range(16)]
    sq = dsq = 0.0
    sl = sr = slr = 0.0
    peak = clipped = count = 0
    for start, length in windows:
        seg = pcm[start * channels:(start + length) * channels]
        for c in range(channels):
            x = seg[c::channels]
            prev = x[0]
            for v in x:
                sq += v * v
                d = v - prev
                dsq += d * d
                prev = v
                av = v if v >= 0 else -v
                if av > peak:
                    peak = av
                if av >= 32767:
                    clipped += 1
            count += len(x)
        if channels == 2:
            left, right = seg[0::2], seg[1::2]
            sl += sum(v * v for v in left)
            sr += sum(v * v for v in right)
            slr += sum(a * b for a, b in zip(left, right))
    lead = n
    for i in range(0, n * channels):
        if pcm[i] > 32 or pcm[i] < -32:
            lead = i // channels
            break
    rms = math.sqrt(sq / count) / 32768.0
    out = {"frames": n, "rms_db": round(20 * math.log10(rms), 1) if rms > 0 else -120.0,
           "peak_db": round(20 * math.log10(peak / 32768.0), 1) if peak else -120.0,
           "hf_ratio": round(dsq / sq, 3) if sq else 0.0, "clipped": clipped, "lead_silence": lead}
    if channels == 2:
        out["lr_corr"] = round(slr / math.sqrt(sl * sr), 3) if sl and sr else 0.0
    return out
