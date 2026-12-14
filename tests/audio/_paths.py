"""Locations used by the audio tests.

Run with:  python -m unittest discover -s tests/audio -v

CM360_CONTENT: the extracted Xbox 360 package's Content folder (tests that need the game's
XACT banks are skipped without it). FFMPEG: an FFmpeg with the xma2 decoder (tests that
decode are skipped without it; PATH is tried too).
"""
import os
import shutil
import sys
import unittest

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
if REPO not in sys.path:
    sys.path.insert(0, REPO)

from content import xma  # noqa: E402

CONTENT = os.environ.get("CM360_CONTENT", r"C:\Users\gio\Documents\cm360-work\game\Content")
SFX = os.path.join(CONTENT, "sfx")
FFMPEG = os.environ.get("FFMPEG") or shutil.which("ffmpeg") or ""


def have_banks():
    return os.path.isfile(os.path.join(SFX, "fx.xwb"))


def have_ffmpeg():
    return bool(FFMPEG) and xma.ffmpeg_has_decoder(FFMPEG, "xma2")


needs_banks = unittest.skipUnless(have_banks(), "Xbox 360 XACT banks not found (CM360_CONTENT)")
needs_ffmpeg = unittest.skipUnless(have_ffmpeg(), "FFmpeg with the xma2 decoder not found (FFMPEG)")
needs_both = unittest.skipUnless(have_banks() and have_ffmpeg(), "needs the game's XACT banks and FFmpeg")
