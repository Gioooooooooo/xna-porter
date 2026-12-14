"""XNB SoundEffect / Song readers of the audio build step (content/xma_xnb.py)."""
import os
import struct
import tempfile
import unittest

import _paths  # noqa: F401  (repository root on sys.path)

from content import xma_xnb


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


if __name__ == "__main__":
    unittest.main()
