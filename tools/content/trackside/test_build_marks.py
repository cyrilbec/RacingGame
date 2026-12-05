"""Tests de build_marks sur route synthétique : droite de 300 m puis virage à gauche. python -I tools/content/trackside/test_build_marks.py"""
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import build_marks as bm  # noqa: E402
import road_projection as rp  # noqa: E402


class FlatSurface:
    def hits(self, p):
        return None, np.array([0.0])


def synthetic():
    pts, s = [], 0.0
    x, y, h = 0.0, 0.0, 0.0
    for i in range(400):               # 300 m de droite puis arc de rayon 60 m
        pts.append([s, x, y, 0.0])
        if i >= 150:
            h += 2.0 / 60.0
        x, y, s = x + 2.0 * np.cos(h), y + 2.0 * np.sin(h), s + 2.0
    return rp.RoadFrames({"stage": "t", "roadLengthMeters": s, "closed": False, "halfWidthMeters": 6.0,
                          "glbToIso": list(np.eye(4).ravel()), "frames": pts, "checks": []})


class BuildMarksTest(unittest.TestCase):
    def test_virage_et_traces(self):
        frames = synthetic()
        found, _, _ = bm.corners(frames)
        self.assertEqual(len(found), 1)
        self.assertEqual(found[0][2], 1.0)
        out, _ = bm.generate(frames, FlatSurface(), np.random.default_rng(bm.SEED))
        self.assertGreaterEqual(len(out), 3)
        for r in out:
            self.assertEqual(r["kind"], "skid")
            self.assertLessEqual(r["opacity"], 0.4)
            self.assertGreaterEqual(len(r["points"]), 2)
            # Godot (x, y, z) = (-iso_y, z, -iso_x) : l'axe iso y vaut -x Godot ; décalage latéral borné à la piste.
            iso = np.array([[-p[2], -p[0]] for p in r["points"]])
            _, off, _ = rp.project(iso, frames)
            self.assertLessEqual(np.abs(off).max(), frames.half_width)

    def test_deterministe(self):
        frames = synthetic()
        a, _ = bm.generate(frames, FlatSurface(), np.random.default_rng(bm.SEED))
        b, _ = bm.generate(frames, FlatSurface(), np.random.default_rng(bm.SEED))
        self.assertEqual(a, b)


if __name__ == "__main__":
    unittest.main()
