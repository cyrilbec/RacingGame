"""Tests de build_kerbs sur maillage synthétique (bande droite et courbe). python -I tools/content/trackside/test_build_kerbs.py"""
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import build_kerbs as bk  # noqa: E402
import road_projection as rp  # noqa: E402


def frames_from(points):
    pts = np.array(points)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])
    return rp.RoadFrames({"stage": "test", "roadLengthMeters": float(s[-1]), "closed": False, "halfWidthMeters": 10.0,
                          "glbToIso": list(np.eye(4).ravel()),
                          "frames": [[a, x, y, 0.0] for a, (x, y) in zip(s, pts)], "checks": []})


def ribbon(center, normal, offset, half, step=0.25):
    """Triangles (n, 3, 3) d'un ruban de demi-largeur `half` autour de centre + offset·normale."""
    tris = []
    for i in range(len(center) - 1):
        q = [center[j] + normal[j] * (offset + o) for j in (i, i + 1) for o in (-half, half)]
        a, b, c, d = [np.array([p[0], p[1], 0.0]) for p in q]
        tris += [[a, b, c], [b, d, c]]
    return np.array(tris)


class BuildKerbsTest(unittest.TestCase):
    def test_tooth_mask_u_bands_and_material_list(self):
        frames = frames_from([(0, 0), (10, 0)])
        tris = np.array([[[1, 0, 0], [2, 0, 0], [1, 1, 0]], [[3, 0, 0], [4, 0, 0], [3, 1, 0]], [[5, 0, 0], [6, 0, 0], [5, 1, 0]]], float)
        uv = np.zeros((3, 3, 2))
        uv[0, :, 0], uv[1, :, 0], uv[2, :, 0] = 0.03, 0.10, -0.04  # dents, lisse, dents (u mod 1 = 0.96)
        lot = {"stationStart": 0, "stationEnd": 10, "kerbs": {"teethV": None, "teethU": [[0.0, 0.078], [0.9, 1.0]]}}
        self.assertEqual(bk.tooth_mask(tris, uv, frames, lot).tolist(), [True, False, True])
        lot["kerbs"] = {"teethV": [0.0, 0.5]}  # forme historique : une paire
        uv[:, :, 1] = [[0.1], [0.9], [0.2]]
        self.assertEqual(bk.tooth_mask(tris, uv, frames, lot).tolist(), [True, False, True])

    def test_tooth_mask_v_bands_per_material(self):
        frames = frames_from([(0, 0), (10, 0)])
        tris = np.array([[[1, 0, 0], [2, 0, 0], [1, 1, 0]], [[3, 0, 0], [4, 0, 0], [3, 1, 0]]], float)
        uv = np.zeros((2, 3, 2))
        uv[:, :, 1] = [[0.3], [0.8]]
        lot = {"stationStart": 0, "stationEnd": 10, "kerbs": {"teethV": {"a": [[0.2, 0.4]], "b": [[0.7, 0.9]], "vide": []}}}
        self.assertEqual(bk.tooth_mask(tris, uv, frames, lot, "a").tolist(), [True, False])
        self.assertEqual(bk.tooth_mask(tris, uv, frames, lot, "b").tolist(), [False, True])
        self.assertEqual(bk.tooth_mask(tris, uv, frames, lot, "vide").tolist(), [False, False])
        self.assertEqual(bk.tooth_mask(tris, uv, frames, lot, "autre").tolist(), [True, True])  # matériau sans entrée : pas de filtre

    def test_straight_strip(self):
        xs = np.arange(0, 41, 0.25)
        center = np.stack([xs, np.zeros_like(xs)], axis=1)
        normal = np.tile([0.0, 1.0], (len(xs), 1))
        tris = ribbon(center, normal, 1.5, 0.3)
        frames = frames_from([[0, 0], [20, 0], [40, 0]])
        strips = bk.strips_from_component(tris, frames, 0)
        self.assertEqual(len(strips), 1)
        pts, half, length = strips[0]
        self.assertAlmostEqual(half, 0.3, delta=0.02)
        self.assertAlmostEqual(length, 40.0, delta=0.6)
        np.testing.assert_allclose(pts[:-1, 1], 1.5, atol=0.02)  # dernier point : tranche d bout
        self.assertLessEqual(np.linalg.norm(np.diff(pts, axis=0), axis=1).max(), bk.MAX_SPACING + 1e-9)

    def test_curved_strip(self):
        radius = 40.0
        ang = np.linspace(0, 0.8, 161)
        road = np.stack([radius * np.sin(ang), radius * (1 - np.cos(ang))], axis=1)
        normal = np.stack([-np.sin(ang), np.cos(ang)], axis=1)  # gauche
        tris = ribbon(road, normal, -1.2, 0.25)
        frames = frames_from(road[::4])
        strips = bk.strips_from_component(tris, frames, 0)
        self.assertEqual(len(strips), 1)
        pts, half, length = strips[0]
        self.assertAlmostEqual(half, 0.25, delta=0.03)
        self.assertAlmostEqual(length, (radius + 1.2) * 0.8, delta=1.0)
        r = np.hypot(pts[:, 0], pts[:, 1] - radius)
        np.testing.assert_allclose(r, radius + 1.2, atol=0.05)

    def test_short_component_ignored(self):
        xs = np.arange(0, 1.01, 0.25)
        center = np.stack([xs, np.zeros_like(xs)], axis=1)
        tris = ribbon(center, np.tile([0.0, 1.0], (len(xs), 1)), 0.0, 0.3)
        self.assertEqual(bk.strips_from_component(tris, frames_from([[0, 0], [10, 0]]), 0), [])

    def test_own_axis_single_point_component(self):
        # composante réduite à un point (Imola) : aucune bande, pas de NaN
        tri = np.array([[[5.0, 1.0, 0.0], [5.06, 1.0, 0.0], [5.0, 1.06, 0.0]]])
        self.assertEqual(bk.own_axis_strips(tri, frames_from([[0, 0], [10, 0]])), [])

    def test_components_split(self):
        a = ribbon(np.array([[0, 0], [1, 0], [2, 0.0]]), np.tile([0.0, 1.0], (3, 1)), 0, 0.3)
        b = a + [10.0, 0, 0]
        labels = bk.find_components(np.concatenate([a, b]))
        self.assertEqual(len(np.unique(labels)), 2)


if __name__ == "__main__":
    unittest.main()
