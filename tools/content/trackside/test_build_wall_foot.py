"""Tests de build_wall_foot sur géométrie synthétique (cas de référence de contrat-geometrie.md). python -I tools/content/trackside/test_build_wall_foot.py"""
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import build_wall_foot as bw  # noqa: E402
from glb_geometry import SurfaceIndex  # noqa: E402

CONFIG = {"widthMeters": [0.5, 0.5], "reachMeters": 25.0, "opacity": 0.6, "tone": 0.2, "seed": 7}
AXIS = [[-10.0, 0.0, 0.0], [60.0, 0.0, 0.0]]


def quad(a, b, c, d):
    return [[a, b, c], [a, c, d]]


def wall(y, z0=0.0, z1=1.0, y1=None):
    """Mur sur X de -10 à 60, de (y, z0) à (y1, z1)."""
    y1 = y if y1 is None else y1
    return quad([-10, y, z0], [60, y, z0], [60, y1, z1], [-10, y1, z1])


def floor():
    return SurfaceIndex(np.array(quad([-20, -40, 0], [70, -40, 0], [70, 40, 0], [-20, 40, 0]), dtype=np.float64))


def run(*walls, config=CONFIG):
    tris = np.array([t for w in walls for t in w], dtype=np.float64)
    return bw.compute(tris, floor(), AXIS, config)


def iso(ribbon):
    """Lignes d'un ruban (repère Godot issu de to_godot) vues en ISO : (x, y, z)."""
    return [[(-bw.to_godot(p)[2], -bw.to_godot(p)[0], bw.to_godot(p)[1]) for p in row] for row in ribbon["rows"]]


def of_kind(ribbons, kind):
    return [r for r in ribbons if r["kind"] == kind]


class WallFootTest(unittest.TestCase):
    def test_mur_vertical_gauche(self):
        ribbons, stats = run(wall(6.0))
        foot, base = of_kind(ribbons, "wallfoot"), of_kind(ribbons, "wallbase")
        self.assertGreaterEqual(len(foot), 2)
        self.assertEqual(len(foot), len(base))
        for r in foot:
            rows = iso(r)
            self.assertEqual(len(rows), 3)
            for row, y in zip(rows, (5.994, 5.744, 5.494)):
                for x, py, z in row:
                    self.assertAlmostEqual(py, y, places=3)
                    self.assertAlmostEqual(z, 0.004, places=3)
            xs = [p[0] for p in rows[0]]
            self.assertTrue(all(b < a for a, b in zip(xs, xs[1:])), "points parcourus vers -X")
        for r in base:
            rows = iso(r)
            self.assertEqual(len(rows), 4)
            for row, z in zip(rows, (0.02, 0.10, 0.20, 0.35)):
                for _, py, pz in row:
                    self.assertAlmostEqual(py, 5.994, places=3)
                    self.assertAlmostEqual(pz, z, places=3)
        self.assertGreater(stats["metres"], 60.0)
        self.assertGreater(stats["covered"] / stats["near"], 0.95)

    def test_mur_vertical_droite(self):
        ribbons, _ = run(wall(-6.0))
        foot = of_kind(ribbons, "wallfoot")
        self.assertTrue(foot)
        for r in foot:
            rows = iso(r)
            for row, y in zip(rows, (-5.994, -5.744, -5.494)):
                for _, py, _ in row:
                    self.assertAlmostEqual(py, y, places=3)
            xs = [p[0] for p in rows[0]]
            self.assertTrue(all(b > a for a, b in zip(xs, xs[1:])), "points parcourus vers +X")

    def test_face_inclinee(self):
        # (y = 6, z = 0) à (6,35 ; 0,35) puis vertical jusqu'à 1 m.
        ribbons, _ = run(wall(6.0, 0.0, 0.35, 6.35), wall(6.35, 0.35, 1.0))
        base = of_kind(ribbons, "wallbase")
        self.assertTrue(base)
        for r in base:
            rows = iso(r)
            self.assertEqual(len(rows), 4)
            for _, py, pz in rows[2]:
                self.assertAlmostEqual(pz, 0.20, places=3)
                self.assertAlmostEqual(py, 6.194, delta=0.005)

    def test_lisse_de_glissiere(self):
        ribbons, stats = run(wall(6.0, 0.4, 0.7))
        self.assertEqual(ribbons, [])
        self.assertEqual(stats["covered"], 0)

    def test_deux_murs_et_mur_lointain(self):
        ribbons, _ = run(wall(6.0), wall(12.0))
        ys = sorted({round(iso(r)[0][0][1]) for r in of_kind(ribbons, "wallfoot")})
        self.assertEqual(ys, [6, 12])
        far, _ = run(wall(30.0))
        self.assertEqual(far, [])

    def test_mur_bas(self):
        ribbons, _ = run(wall(6.0, 0.0, 0.15))
        base = of_kind(ribbons, "wallbase")
        self.assertTrue(base)
        for r in base:
            rows = iso(r)
            self.assertEqual(len(rows), 2)
            self.assertAlmostEqual(rows[0][0][2], 0.02, places=3)
            self.assertAlmostEqual(rows[1][0][2], 0.10, places=3)

    def test_decoupe_et_determinisme(self):
        ribbons, _ = run(wall(6.0))
        again, _ = run(wall(6.0))
        self.assertEqual(ribbons, again)
        for r in of_kind(ribbons, "wallfoot"):
            length = np.linalg.norm(np.diff(np.array(iso(r)[0]), axis=0), axis=1)
            self.assertLessEqual(length.sum(), 31.0)
            self.assertLessEqual(length.max(), bw.MAX_SEGMENT + 1e-6)

    def test_largeur_variable(self):
        config = dict(CONFIG, widthMeters=[0.3, 0.9])
        ribbons, _ = run(wall(6.0), config=config)
        for r in of_kind(ribbons, "wallfoot"):
            self.assertTrue(0.3 <= r["widthMeters"] <= 0.9)

    def test_objets(self):
        ribbons, _ = run(wall(6.0))
        objects = {"spacingMeters": 0.7, "mix": {"wf_gravel": 0.6, "wf_rubber": 0.4}}
        items = bw.sow(ribbons, objects, 7)
        self.assertTrue(items)
        self.assertEqual(items, bw.sow(ribbons, objects, 7))
        self.assertLessEqual(len(items), bw.MAX_INSTANCES)
        for i in items:
            self.assertIn(i["asset"], objects["mix"])
            gap = 5.994 - (-i["x"])  # x Godot = -y ISO : écart au mur côté route (y < 6)
            self.assertTrue(0.07 <= gap + 0.006 <= 0.21, gap)
            self.assertAlmostEqual(i["y"], 0.0, places=3)
            self.assertTrue(0.7 <= i["scale"][0] <= 1.3)
        dense = bw.sow(ribbons, {"spacingMeters": 0.001, "mix": objects["mix"]}, 7)
        self.assertLessEqual(len(dense), bw.MAX_INSTANCES)


if __name__ == "__main__":
    unittest.main()
