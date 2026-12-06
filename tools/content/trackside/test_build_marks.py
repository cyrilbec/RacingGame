"""Tests de build_marks sur route synthétique : droite de 300 m puis virage à gauche ; chaussée de ville sur sol plat. python -I tools/content/trackside/test_build_marks.py"""
import json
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


CONFIG = json.load(open(os.path.join(HERE, "dressing", "long_beach_road.json"), encoding="utf-8"))
KINDS = {"skid", "patch", "manhole", "crosswalk"}


def square(x0, x1, y0, y1):
    return np.array([[[x0, y0, 0], [x1, y0, 0], [x1, y1, 0]], [[x0, y0, 0], [x1, y1, 0], [x0, y1, 0]]], dtype=float)


def city(avoid=np.empty((0, 3, 3))):
    frames = synthetic()
    road = np.concatenate([square(x, x + 50, y, y + 50) for x in range(-100, 400, 50) for y in range(-50, 400, 50)])
    ground = bm.Ground(frames, road, np.ones(len(road), dtype=bool), avoid, np.empty((0, 3, 3)))
    walls = bm.Walls(frames, np.empty((0, 2)), frames.half_width)
    config = dict(CONFIG, crosswalks=dict(CONFIG["crosswalks"], stations=[100, 200]))
    return bm.City(frames, ground, walls, config)


class CityRoadTest(unittest.TestCase):
    def test_types_pas_et_determinisme(self):
        out, _ = city().generate()
        self.assertEqual({r["kind"] for r in out}, KINDS)
        self.assertEqual(out, city().generate()[0])
        for r in out:
            for a, b in zip(r["points"], r["points"][1:]):
                self.assertLessEqual(np.linalg.norm(np.subtract(a, b)), 1.0)
        # Aucune gomme de trajectoire : le circuit la peint déjà.
        self.assertTrue(all(r["widthMeters"] <= 0.3 for r in out if r["kind"] == "skid"))

    def test_pas_de_doublon_des_marquages(self):
        painted = square(90, 110, -20, 20)                      # marquage d'origine sur la droite, x = station
        out, _ = city(painted).generate()
        for r in out:
            if r["kind"] != "skid":
                points, _ = bm.footprint(r, 0.0)
                self.assertFalse(((points[:, 0] > 90) & (points[:, 0] < 110)).any(), r["kind"])

    def test_murs(self):
        frames = synthetic()
        walls = bm.Walls(frames, np.array([[100.0, 4.0], [100.0, -5.0]]), 12.0)
        self.assertEqual(walls.bounds(100.0, 0.5), (-4.5, 3.5))


if __name__ == "__main__":
    unittest.main()
