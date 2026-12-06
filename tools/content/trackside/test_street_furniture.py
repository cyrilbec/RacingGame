"""Mobilier urbain : reconnaissance sur maillages synthétiques et budgets de la bibliothèque. python -I tools/content/trackside/test_street_furniture.py"""
import json
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import place_objects as po  # noqa: E402
import street_furniture as sf  # noqa: E402
from test_ambiance import LIB, triangles  # noqa: E402

BOXES = {"street_lamp": (np.array([-0.19, 0.0, -0.19]), np.array([3.0, 10.0, 0.19])),
         "pole": (np.array([-0.045, 0.0, -0.045]), np.array([0.045, 3.07, 0.615])),
         "traffic_light": (np.array([-0.165, 0.0, -0.18]), np.array([0.165, 1.25, 0.27])),
         "hydrant": (np.array([-0.24, 0.0, -0.15]), np.array([0.24, 0.95, 0.24]))}
NAMES = ("street_lamp", "pole", "traffic_light", "hydrant")


def road(point):
    return np.array([1.0, 0.0]), np.array([0.0, 1.0])


def box(lo, hi):
    """Pavé (sommets, 12 triangles)."""
    v = np.array([[x, y, z] for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])], dtype=float)
    quads = ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3))
    return v, np.array([t for a, b, c, d in quads for t in ((a, b, c), (a, c, d))])


def parts(family, *boxes):
    out = []
    for lo, hi in boxes:
        out.extend(sf.split(*box(lo, hi), family))
    return out


def beam(a, b, half=0.04):
    """Barre entre deux points (sommets en carré aux deux bouts)."""
    v = np.array([[p[0] + sx, p[1] + sy, p[2] + sz] for p in (a, b) for sx, sy, sz in
                  ((-half, 0, -half), (half, 0, -half), (half, 0, half), (-half, 0, half))], dtype=float)
    faces = [t for k in range(4) for t in ((k, (k + 1) % 4, (k + 1) % 4 + 4), (k, (k + 1) % 4 + 4, k + 4))]
    return v, np.array(faces)


def curved_post(x, family="pole"):
    """Poteau de grillage : fût jusqu'à 2,48 m puis retour de 0,58 m vers +Z, d'un seul tenant."""
    low, f0 = beam((x, 0.0, 0.0), (x, 2.48, 0.0))
    high, f1 = beam((x, 2.48, 0.0), (x, 3.04, 0.58))
    return sf.split(np.concatenate([low, high]), np.concatenate([f0, f1 + len(low)]), family)


class StreetFurnitureTest(unittest.TestCase):
    def test_pole_with_clamps(self):
        found = sf.find_poles(curved_post(5.0) + parts("pole", ((4.95, 0.8, -0.05), (5.05, 0.82, 0.05)), ((8.0, 0.8, 0.0), (8.1, 0.82, 0.1))), BOXES)
        self.assertEqual(len(found), 1)
        item, group = found[0]
        self.assertEqual(len(group), 2)  # fût et un collier ; le collier isolé reste d'origine
        self.assertAlmostEqual(item["yawDeg"], 0.0, delta=1.0)
        self.assertLess(po.footprint_gap(sf.stack_verts(group)[:, [0, 2]], [item]), 0.15)

    def test_fence_panel_is_not_a_pole(self):
        self.assertEqual(sf.find_poles(parts("pole", ((0.0, 0.0, 0.0), (3.0, 3.0, 0.02))), BOXES), [])

    def lamp(self, arm_y=9.9, back=False):
        boxes = [((-0.05, 0.0, -0.05), (0.05, 10.0, 0.05)), ((0.0, arm_y - 0.05, -0.03), (2.6, arm_y + 0.05, 0.03)),
                 ((2.5, arm_y - 0.1, -0.15), (3.0, arm_y + 0.1, 0.15))]
        if back:
            boxes.append(((-3.0, 9.8, -0.1), (0.0, 9.9, 0.1)))
        return parts("street_lamp", *boxes)

    def test_single_arm_lamp(self):
        found = sf.find_lamps(self.lamp(), BOXES)
        self.assertEqual(len(found), 1)
        item, group = found[0]
        self.assertAlmostEqual(item["yawDeg"], 0.0, delta=1.0)
        self.assertAlmostEqual(item["scale"][0], 1.0, delta=0.03)
        self.assertLess(po.footprint_gap(sf.stack_verts(group)[:, [0, 2]], [item]), 0.15)

    def test_other_lamps_stay(self):
        self.assertEqual(sf.find_lamps(self.lamp(arm_y=5.5), BOXES), [])   # potence basse (feux)
        self.assertEqual(sf.find_lamps(self.lamp(back=True), BOXES), [])   # double crosse
        decorated = self.lamp() + parts("traffic_light", ((-0.1, 3.0, -0.1), (0.1, 4.0, 0.1)))
        self.assertEqual(sf.find_lamps(decorated, BOXES), [])              # autre image dans l'amas

    def test_signal_head(self):
        modules = []
        for k in range(3):
            y = 3.0 + 0.42 * k
            modules += parts("traffic_light", ((-0.17, y, -0.05), (0.17, y + 0.33, 0.05)))
            front = parts("traffic_light", ((-0.19, y, 0.07), (0.19, y + 0.33, 0.35)))
            front[0]["rows"] = np.arange(40)  # module le plus détaillé : la face
            modules += front
        found = sf.find_lights(modules, BOXES)
        self.assertEqual(len(found), 1)
        item, group = found[0]
        self.assertEqual(len(group), 6)
        self.assertAlmostEqual(item["yawDeg"], 0.0, delta=1.0)
        self.assertLess(po.footprint_gap(sf.stack_verts(group)[:, [0, 2]], [item]), 0.01)
        self.assertEqual(sf.find_lights(modules[:4], BOXES), [])

    def test_hydrant(self):
        found = sf.find_hydrants(parts("hydrant", ((0.0, 0.0, 0.0), (0.26, 0.95, 0.26)), ((0.25, 0.6, 0.05), (0.42, 0.72, 0.2))), BOXES, road)
        self.assertEqual(len(found), 1)
        item, group = found[0]
        self.assertEqual(len(group), 2)
        self.assertLess(po.footprint_gap(sf.stack_verts(group)[:, [0, 2]], [item]), 0.01)


class LibraryTest(unittest.TestCase):
    def test_budgets_de_triangles(self):
        for asset in NAMES:
            path = os.path.join(LIB, asset, asset + ".glb")
            if not os.path.exists(path):
                self.skipTest(f"{asset}.glb non généré")
            counts = triangles(path)
            for lod, budget in enumerate((800, 200, 24)):
                self.assertGreater(counts.get(f"LOD{lod}", 0), 0, f"{asset} LOD{lod} absent")
                self.assertLessEqual(counts[f"LOD{lod}"], budget, f"{asset} LOD{lod}")

    def test_assets_declares(self):
        with open(os.path.join(LIB, "assets.json"), encoding="utf-8") as f:
            self.assertTrue(set(NAMES) <= {a["id"] for a in json.load(f)["assets"]})


if __name__ == "__main__":
    unittest.main()
