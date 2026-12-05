"""Tests de build_slabs sur maillage synthétique à joint connu. python -I tools/content/trackside/test_build_slabs.py"""
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import build_slabs as bs  # noqa: E402
import road_projection as rp  # noqa: E402


def frames_straight():
    pts = [[0.0, 0.0], [10.0, 0.0], [20.0, 0.0]]
    return rp.RoadFrames({"stage": "test", "roadLengthMeters": 20.0, "closed": False, "halfWidthMeters": 10.0,
                          "glbToIso": list(np.eye(4).ravel()),
                          "frames": [[s, x, y, 0.0] for s, (x, y) in zip((0.0, 10.0, 20.0), pts)], "checks": []})


def quad(x0, x1, y0, y1, uv_scale):
    """Quad plat ISO découpé en bandes de 1 m (comme un maillage de route) ; UV = (x, y) * uv_scale."""
    tris = []
    for a in np.arange(y0, y1, 1.0):
        c = [(x0, a), (x1, a), (x1, a + 1.0), (x0, a + 1.0)]
        tris += [[[*c[i], 0.0] for i in t] for t in ((0, 1, 2), (0, 2, 3))]
    tris = np.array(tris)
    return tris, tris[:, :, :2] * uv_scale


class BuildSlabsTest(unittest.TestCase):
    def test_joint_connu(self):
        tris, uv = quad(0.0, 10.0, -4.0, 4.0, 0.1)  # u = 0,1 x : joint u = 0,5 en x = 5
        joints = bs.build_joints(tris, uv, frames_straight(), {0: [0.5]})
        self.assertEqual(len(joints), 1)
        points = joints[0]["points"]
        self.assertTrue(np.allclose(points[:, 0], 5.0, atol=1e-6))
        self.assertAlmostEqual(abs(points[-1, 1] - points[0, 1]), 8.0, places=6)
        self.assertLessEqual(np.linalg.norm(np.diff(points, axis=0), axis=1).max(), 1.0)
        d = points[-1] - points[0]
        self.assertGreater(np.array([-d[1], d[0]]) @ np.array([1.0, 0.0]), 0)  # normale dans le sens de roulage

    def test_joint_longitudinal_ignore(self):
        tris, uv = quad(0.0, 10.0, -4.0, 4.0, 0.1)
        self.assertEqual(bs.build_joints(tris, uv, frames_straight(), {1: [0.0]}), [])  # v = 0 : le long de la route

    def test_detect_lines(self):
        gray = np.full((64, 200), 100.0)
        gray[:, 50] = 40.0
        gray[:, 150] = 40.0
        gray[10, :] = 99.0
        lines = bs.detect_lines(gray, 0)
        self.assertEqual(len(lines), 2)
        self.assertAlmostEqual(lines[0], 50.5 / 200, places=3)
        self.assertEqual(bs.detect_lines(gray, 1), [])


if __name__ == "__main__":
    unittest.main()
