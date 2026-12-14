"""XMA wrapping/decoding and the decoded wave bank format (content/xma.py, content/xma_banks.py)."""
import array
import math
import os
import struct
import sys
import tempfile
import unittest

import _paths
from _paths import needs_banks, needs_both, needs_ffmpeg

from content import xact, xma, xma_banks


class Riff(unittest.TestCase):
    def test_xma2_header(self):
        data = bytes(4096)
        riff = xma.riff_xma2(data, 2, 44100, 10240, 512, 4096)
        self.assertEqual(riff[:4], b"RIFF")
        self.assertEqual(struct.unpack_from("<I", riff, 4)[0], len(riff) - 8)
        self.assertEqual(riff[8:16], b"WAVEfmt ")
        self.assertEqual(struct.unpack_from("<I", riff, 16)[0], 52)
        tag, ch, rate, _abps, _align, bits, cb = struct.unpack_from("<HHIIHHH", riff, 20)
        self.assertEqual((tag, ch, rate, bits, cb), (0x166, 2, 44100, 16, 34))
        streams, mask, samples, bpb, pb, pl, lb, ll, lc, ev, blocks = struct.unpack_from("<HIIIIIIIBBH", riff, 38)
        self.assertEqual((streams, mask, samples, bpb), (1, 3, 10240, 0x10000))
        self.assertEqual((lb, ll, lc, ev, blocks), (512, 4096, 255, 4, 1))
        self.assertEqual(riff[72:76], b"data")
        self.assertEqual(struct.unpack_from("<I", riff, 76)[0], 4096)
        mono = xma.riff_xma2(data, 1, 22050, 512)
        self.assertEqual(struct.unpack_from("<HI", mono, 38)[1], 4)
        with self.assertRaises(xma.XmaError):
            xma.riff_xma2(data, 6, 44100, 512)

    def test_packet_headers(self):
        h = (12 << 26) | (33 << 11) | (0 << 8) | 0
        data = struct.pack(">I", h) + bytes(2044) + struct.pack(">I", (7 << 26) | (5 << 11)) + bytes(2044)
        self.assertEqual(xma.packets(data), [(12, 33, 0, 0), (7, 5, 0, 0)])
        self.assertEqual(xma.frame_count(data), 19)

    def test_parse_wav_streamed(self):
        fmt = struct.pack("<HHIIHH", 1, 2, 48000, 192000, 4, 16)
        body = b"WAVEfmt " + struct.pack("<I", 16) + fmt + b"data" + struct.pack("<I", 0xFFFFFFFF) + bytes(16)
        w = xma.parse_wav(b"RIFF" + struct.pack("<I", 0xFFFFFFFF) + body)
        self.assertEqual((w["tag"], w["channels"], w["rate"], len(w["data"])), (1, 2, 48000, 16))


class Analysis(unittest.TestCase):
    def test_sine_vs_noise(self):
        sine = array.array("h", (int(8000 * math.sin(2 * math.pi * 440 * i / 44100)) for i in range(44100)))
        a = xma.analyze(sine, 1)
        self.assertLess(a["hf_ratio"], 0.01)
        self.assertAlmostEqual(a["rms_db"], 20 * math.log10(8000 / 32768 / math.sqrt(2)), delta=0.2)
        x = 12345
        noise = array.array("h")
        for _ in range(20000):
            x = (x * 1103515245 + 12345) & 0x7FFFFFFF
            noise.append((x >> 15) - 32768)
        self.assertGreater(xma.analyze(noise, 1)["hf_ratio"], 1.5)
        st = array.array("h")
        for v in sine:
            st.extend((v, v))
        self.assertEqual(xma.analyze(st, 2)["lr_corr"], 1.0)


class Ima(unittest.TestCase):
    def test_block_layout(self):
        self.assertEqual(xma_banks.ima_frames_per_block(1024, 1), 2041)
        self.assertEqual(xma_banks.ima_frames_per_block(1024, 2), 1017)
        self.assertEqual(xma_banks.ima_frames_per_block(2048, 2), 2041)
        # header sample only, then 8 nibbles of 0 (+step/8 each) at step index 0 (step 7)
        blk = struct.pack("<hBB", 100, 0, 0) + bytes(4)
        out = xma_banks.decode_ima_block(blk, 1)
        self.assertEqual(out[0], 100)
        self.assertEqual(len(out), 9)
        self.assertEqual(out[1], 100 + (7 >> 3))

    @needs_ffmpeg
    def test_ffmpeg_encoder_roundtrip(self):
        """FFmpeg's IMA encoder tracks the ((2n+1)*step)>>3 reconstruction that the runtime
        decodes: a 1 kHz tone comes back with a high SNR and the exact frame count."""
        rate = 32000
        pcm = array.array("h")
        for i in range(10000):
            v = int(12000 * math.sin(2 * math.pi * 1000 * i / rate))
            pcm.extend((v, v // 2))
        for codec, block in ((xma_banks.CODEC_IMA, 1024), (xma_banks.CODEC_IMA, 2048), (xma_banks.CODEC_PCM16BE, 0)):
            d = xma_banks.encode(_paths.FFMPEG, pcm, 2, rate, codec, block)
            self.assertEqual(d["frames"], 10000)
            self.assertEqual(len(d["data"]) % d["block_align"], 0)
            back = xma_banks.decode_entry_blocks(d)
            self.assertEqual(len(back), len(pcm))
            snr = xma_banks.snr_db(pcm, back)
            if codec == xma_banks.CODEC_PCM16BE:
                self.assertEqual(snr, 999.0)
            else:
                self.assertGreater(snr, 30.0)


class Cmwb(unittest.TestCase):
    def test_roundtrip(self):
        ents = [{"codec": 2, "channels": 1, "block_align": 1024, "rate": 22050, "frames": 3000,
                 "frames_per_block": 2041, "data": bytes(range(256)) * 8},
                {"codec": 1, "channels": 2, "block_align": 4096, "rate": 44100, "frames": 100,
                 "frames_per_block": 1024, "data": b"\x01\x02" * 2048}]
        with tempfile.TemporaryDirectory() as td:
            for streamed in (False, True):
                p = os.path.join(td, "t.cmwb")
                xma_banks.write_cmwb(p, "bankname", ents, [(0, 0), (10, 50)], streamed)
                r = xma_banks.read_cmwb(p, with_data=True)
                self.assertEqual((r["name"], r["streamed"], len(r["entries"])), ("bankname", streamed, 2))
                self.assertEqual(r["data_offset"] % (2048 if streamed else 16), 0)
                for a, b in zip(ents, r["entries"]):
                    for k in ("codec", "channels", "block_align", "rate", "frames", "frames_per_block", "data"):
                        self.assertEqual(a[k], b[k], k)
                self.assertEqual((r["entries"][1]["loop_start"], r["entries"][1]["loop_length"]), (10, 50))
                if streamed:
                    self.assertTrue(all(e["offset"] % 2048 == 0 for e in r["entries"]))


@needs_banks
class GameBanks(unittest.TestCase):
    def test_duration_is_frames_x512(self):
        """XACT's Duration equals the XMA frame count x 512 and the seek table's last value,
        for every entry of the four banks."""
        n = 0
        for bank in ("fx", "vox", "track", "music"):
            p = os.path.join(_paths.SFX, bank + ".xwb")
            wb = xact.read_wavebank_header(p)
            with open(p, "rb") as f:
                for e in wb.entries:
                    if bank == "music" and e.index % 8:
                        continue        # 208 MB: every 8th entry
                    f.seek(e.offset)
                    raw = f.read(e.length)
                    self.assertEqual(xma.frame_count(raw) * 512, e.duration, f"{bank}[{e.index}]")
                    self.assertEqual(e.seek_table[-1], e.duration, f"{bank}[{e.index}]")
                    self.assertTrue(all(h[3] == 0 and h[2] in (0, 1) for h in xma.packets(raw)))
                    n += 1
        self.assertGreater(n, 600)

    @needs_both
    def test_decode_lengths(self):
        """FFmpeg returns Duration - (384..768) samples (the encoder's start/end skip)."""
        for bank, idx in (("fx", (0, 1, 3, 186)), ("vox", (0, 401)), ("track", (6,))):
            p = os.path.join(_paths.SFX, bank + ".xwb")
            wb = xact.read_wavebank_header(p)
            for i in idx:
                e = wb.entries[i]
                with open(p, "rb") as f:
                    f.seek(e.offset)
                    raw = f.read(e.length)
                pcm = xma.decode_xma(_paths.FFMPEG, raw, e.format.channels, e.format.rate, e.duration)
                deficit = e.duration - len(pcm) // e.format.channels
                self.assertIn(deficit, (384, 512, 640, 768), f"{bank}[{i}]")
                a = xma.analyze(pcm, e.format.channels)
                self.assertGreater(a["rms_db"], -50, f"{bank}[{i}]")
                self.assertLess(a["hf_ratio"], 1.2, f"{bank}[{i}]")


if __name__ == "__main__":
    unittest.main()
