"""XACT sound bank / global settings parsing and the runtime files (content/xact.py)."""
import os
import struct
import unittest

import _paths
from _paths import needs_banks

from content import xact


class Volume(unittest.TestCase):
    def test_volbyte(self):
        self.assertAlmostEqual(xact.volbyte_to_cb(180), 0.0, delta=1.0)
        self.assertAlmostEqual(xact.volbyte_to_cb(90), -1194.0, delta=1.0)
        self.assertEqual(xact.volbyte_to_cb(0), -9600.0)
        self.assertLessEqual(xact.volbyte_to_cb(255), 600.0)


class Synthetic(unittest.TestCase):
    def _settings(self):
        return xact.GlobalSettings(True, 46, 43,
                                   [xact.Category(0, "Global", 255, 0, 0, 0, 0xFFFF, 0.0, 2),
                                    xact.Category(1, "Music", 1, 10, 20, (2 << 3) | 1, 0, -600.0, 3)],
                                   [xact.Variable(0, "Filter", 1, 0.0, 0.0, 100.0)],
                                   [xact.RpcCurve(0, 314, 0, 3, [(0.0, 20.0, 0), (100.0, 20000.0, 0)])], 0)

    def test_settings_layout(self):
        blob = xact.write_settings(self._settings())
        self.assertEqual(blob[:4], b"CMGS")
        ver, ncat, nvar, ncurve, npts, strsize, _r = struct.unpack_from(">7I", blob, 4)
        self.assertEqual((ver, ncat, nvar, ncurve, npts), (1, 2, 1, 1, 2))
        self.assertEqual(len(blob), 32 + 16 * ncat + 20 * nvar + 12 * ncurve + 12 * npts + strsize)
        name, parent, maxi, beh, fin, fout, vol, vis, xf = struct.unpack_from(">IHBBHHhBB", blob, 32 + 16)
        self.assertEqual((parent, maxi, beh, fin, fout, vol, vis, xf), (0, 1, 2, 10, 20, -600, 3, 1))

    def test_soundbank_flattening(self):
        gs = self._settings()
        w = xact.WaveRef(0, 3)
        s0 = xact.Sound(0, 100, 2, 1, -1194.0, 0, 0, 0, rpc=[314],
                        tracks=[xact.Track(0.0, 0, 0, 6, 1000, events=[xact.Event(1, 0, 0, waves=[w])])])
        cues = [xact.FullCue(0, "a", 0, 0, None),
                xact.FullCue(1, "b", 0, None, xact.VariationTable(0, 0, 3, -1, [
                    xact.VariationEntry(None, xact.WaveRef(0, 5), 0.0, 0.5),
                    xact.VariationEntry(None, xact.WaveRef(0, 6), 0.5, 1.0)]), 2, 0, 100, 4)]
        sb = xact.FullSoundBank(True, "bank", ["waves"], [s0], cues, {})
        blob, rep = xact.write_soundbank(sb, gs, {"waves": 7})
        self.assertEqual((rep["sounds"], rep["synthetic_sounds"], rep["variation_entries"]), (3, 2, 2))
        self.assertEqual((rep["missing_rpc_curves"], rep["wave_refs_out_of_range"]), (0, 0))
        back = xact.parse_runtime_soundbank(blob)
        self.assertEqual(back["cues"], ["a", "b"])
        self.assertEqual(back["name"], "bank")


@needs_banks
class GameProject(unittest.TestCase):
    def test_project(self):
        with open(os.path.join(_paths.SFX, "sfxproj4.xgs"), "rb") as f:
            gs = xact.read_global_settings(f.read())
        self.assertEqual([c.name for c in gs.categories][:3], ["Global", "Default", "Music"])
        self.assertIn("Filter", [v.name for v in gs.variables])
        self.assertEqual(len(gs.rpc_curves), 2)
        expect = {"fx": 170, "vox": 264, "music": 48, "track": 18}
        for bank, ncues in expect.items():
            with open(os.path.join(_paths.SFX, bank + ".xsb"), "rb") as f:
                sb = xact.read_soundbank_full(f.read())
            self.assertEqual(xact.check_soundbank_layout(sb), [], bank)
            self.assertEqual(len(sb.cues), ncues)
            blob, rep = xact.write_soundbank(sb, gs)
            self.assertEqual(rep["unsupported_events"], {}, bank)
            self.assertEqual(rep["missing_rpc_curves"], 0, bank)
            back = xact.parse_runtime_soundbank(blob)
            self.assertEqual(back["cues"], [c.name for c in sb.cues])
            # every cue resolves to a sound or a non-empty variation list
            for c in sb.cues:
                self.assertTrue(c.sound is not None or (c.variation and c.variation.entries), c.name)


if __name__ == "__main__":
    unittest.main()
