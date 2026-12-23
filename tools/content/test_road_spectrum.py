"""Tests de road_spectrum sur profil synthétique. python -I tools/content/test_road_spectrum.py"""
import os
import sys
import unittest

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import road_spectrum as rs  # noqa: E402


class RoadSpectrumTest(unittest.TestCase):
    def test_sinus_connu_dans_la_bonne_bande(self):
        step = rs.STEP_M
        x = np.arange(0.0, 600.0, step)
        z = 0.002 * np.sin(2 * np.pi * x / 5.0) + 0.05 * x / 600.0  # 2 mm à 5 m sur une pente lente
        windows = rs.psd_windows(x, z)
        freq = windows[0][1]
        g = np.mean([w[2] for w in windows], axis=0)
        rms = rs.band_rms(freq, g)
        self.assertAlmostEqual(rms[2], 0.002 / np.sqrt(2), delta=0.0002)  # bande 3-10 m
        self.assertLess(rms[0], 1e-4)
        self.assertLess(rms[1], 1e-4)

    def test_cible_iso(self):
        rms = rs.target_rms(32e-6)
        self.assertEqual(len(rms), 4)
        self.assertAlmostEqual(rms[3] ** 2, 32e-6 * 0.1 ** 2 * 20.0, places=12)
        self.assertEqual(rs.iso_class(20e-6), "A")
        self.assertEqual(rs.iso_class(100e-6), "B")

    def test_couverture_par_la_maille(self):
        self.assertEqual(rs.coverage(1.0), ["absente", "partielle", "partielle", "contenue"])
        self.assertEqual(rs.coverage(2.66), ["absente", "absente", "partielle", "partielle"])

    def test_plaques_depuis_les_rubans_sans_les_joints(self):
        import json
        import tempfile
        from pathlib import Path
        lateral = {"stationsMeters": [0.0, 1000.0], "minOffsetMeters": [-6.0, -6.0], "maxOffsetMeters": [6.0, 6.0]}
        ribbons = {"schemaVersion": 1, "ribbons": [
            {"kind": "patch", "widthMeters": 1.6, "road": [[100.0, 1.0], [102.0, 1.0], [104.0, 1.0]]},
            {"kind": "joint", "widthMeters": 0.025, "road": [[200.0, -3.0], [200.0, 3.0]]},
            {"kind": "manhole", "widthMeters": 0.7, "road": [[300.0, 0.0], [300.8, 0.0]]},
            {"kind": "patch", "widthMeters": 1.6, "road": [[999.8, 1.0], [1000.4, 1.0]]},  # franchit la fin : écarté
        ]}
        with tempfile.TemporaryDirectory() as tmp:
            (Path(tmp) / "ribbons.json").write_text(json.dumps(ribbons), encoding="utf-8")
            first = rs.ribbon_patches(tmp, 1000.0, lateral, 7, (1.0, 4.0))
            second = rs.ribbon_patches(tmp, 1000.0, lateral, 7, (1.0, 4.0))
        self.assertEqual(first, second)  # déterministe
        self.assertEqual([p["stationMeters"] for p in first], [100.0, 300.0])  # ni joint ni ruban hors piste
        self.assertTrue(all(p["placement"] == "ribbons" and 1.0 <= abs(p["heightMillimeters"]) <= 4.0 for p in first))
        self.assertTrue(all(p["lengthMeters"] >= 2 * p["rampMeters"] and p["maxOffsetMeters"] - p["minOffsetMeters"] >= 2 * p["rampMeters"] for p in first))

    def test_plaques_tirees_par_graine_sans_rubans(self):
        lateral = {"stationsMeters": [0.0, 2000.0], "minOffsetMeters": [-5.0, -5.0], "maxOffsetMeters": [5.0, 5.0]}
        patches = rs.seeded_patches(2000.0, lateral, 11, (1.0, 4.0))
        self.assertGreater(len(patches), 5)
        self.assertTrue(all(p["placement"] == "estimation" for p in patches))
        self.assertEqual(patches, rs.seeded_patches(2000.0, lateral, 11, (1.0, 4.0)))


if __name__ == "__main__":
    unittest.main()
