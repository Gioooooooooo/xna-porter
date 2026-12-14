"""XNB SoundEffect / Song readers of the audio build step (content/xma_xnb.py)."""
import os
import struct
import tempfile
import unittest

import _paths  # repository root on sys.path

from content import xma, xma_xnb


def s7(n):
    b = b""
    while True:
        c, n = n & 0x7F, n >> 7
        if not n:
            return b + bytes([c])
        b += bytes([c | 0x80])


def xstr(s):
    e = s.encode("utf-8")
    return s7(len(e)) + e


def xnb(readers, body):
    payload = s7(len(readers)) + b"".join(xstr(r) + struct.pack("<i", 0) for r in readers) + s7(0) + s7(1) + body
    return b"XNBw" + bytes([5, 0]) + struct.pack("<I", 10 + len(payload)) + payload


class Song(unittest.TestCase):
    def read(self, readers, body):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "song.xnb")
            with open(p, "wb") as f:
                f.write(xnb(readers, body))
            return xma_xnb.read_song(p)

    def test_duration_written_as_object(self):
        # XNA 4.0 SongWriter: WriteObject<int>(duration), a type id of Int32Reader before the value
        song = self.read(["Microsoft.Xna.Framework.Content.SongReader", "Microsoft.Xna.Framework.Content.Int32Reader"],
                         xstr("song.wma") + s7(2) + struct.pack("<i", 123456))
        self.assertEqual(song, {"stream": "song.wma", "duration_ms": 123456})

    def test_bare_duration(self):
        song = self.read(["Microsoft.Xna.Framework.Content.SongReader"], xstr("a.wma") + struct.pack("<i", 4000))
        self.assertEqual(song, {"stream": "a.wma", "duration_ms": 4000})


class Vorbis(unittest.TestCase):
    @_paths.needs_ffmpeg
    def test_streamed_entry(self):
        """A streamed Vorbis entry: one Ogg file, 1024-frame blocks of 16-bit PCM for the runtime,
        far smaller than IMA ADPCM; in-memory banks refuse it."""
        import array
        import math
        from content import xma_banks
        if not xma.ffmpeg_has_encoder(_paths.FFMPEG, "libvorbis"):
            self.skipTest("FFmpeg without libvorbis")
        rate, n = 44100, 44100 * 3
        pcm = array.array("h", (int(8000 * math.sin(2 * math.pi * f * i / rate)) for i in range(n) for f in (440, 660)))
        d = xma_banks.encode(_paths.FFMPEG, pcm, 2, rate, xma_banks.CODEC_VORBIS, 0)
        self.assertEqual(d["data"][:4], b"OggS")
        self.assertEqual((d["frames"], d["frames_per_block"], d["block_align"]), (n, 1024, 4096))
        ima = xma_banks.encode(_paths.FFMPEG, pcm, 2, rate, xma_banks.CODEC_IMA, xma_banks.IMA_BLOCK_STREAM)
        self.assertLess(len(d["data"]) * 3, len(ima["data"]))
        with tempfile.TemporaryDirectory() as t:
            p = os.path.join(t, "b.cmwb")
            xma_banks.write_cmwb(p, "b", [d], [(0, 0)], True)
            e = xma_banks.read_cmwb(p, with_data=True)["entries"][0]
            self.assertEqual((e["codec"], e["size"], e["data"]), (4, len(d["data"]), d["data"]))


if __name__ == "__main__":
    unittest.main()
