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


if __name__ == "__main__":
    unittest.main()
