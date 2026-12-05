"""Tests de l'horizon et des massifs (place_horizon.py, clé `undergrowth` de place_undergrowth.py) sur un monde synthétique
(route droite le long de +X ISO, mer côté -y, un bâtiment côté +y) et budgets des tours. python -I tools/content/trackside/test_horizon.py"""
import json
import os
import random
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
sys.path.insert(0, os.path.join(HERE, ".."))
import place_dressing as pd  # noqa: E402
import place_horizon as ph  # noqa: E402
import place_undergrowth as pu  # noqa: E402
from test_ambiance import LIB, triangles  # noqa: E402
from test_place_dressing import frames, quad  # noqa: E402

CONFIG = pd.read_json(ph.config_path("long_beach"))
TOWERS = ["tower_far_a", "tower_far_b", "tower_far_c", "tower_far_d"]
BUILDING = (150.0, 250.0, 380.0, 420.0)      # x0, x1, y0, y1 ISO, toit à 30 m


def world():
    parts = [("Default", np.array(quad(-2000, 2400, -100, 2000, 0.0), dtype=float)),
             ("water_ocean", np.array(quad(-2000, 2400, -2000, -100, -1.0), dtype=float)),
             ("Default", np.array(quad(-2000, 2400, -2000, -900, -2.0), dtype=float)),      # fond sous la mer
             ("wall", np.array(quad(*BUILDING, 30.0), dtype=float)),
             ("Material_003", np.array(quad(-900, -700, 900, 1100, 220.0), dtype=float))]   # ignoré
    return ph.World(parts, CONFIG["world"])


def tower_spec(**kw):
    return dict(CONFIG["towers"], clusterMin=0.0, count=40, **kw)


class HorizonTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world, cls.axis = world(), pd.Axis(frames())
        cls.towers = ph.towers(cls.axis, cls.world, tower_spec(), log=lambda *_: None)

    def test_world(self):
        self.assertTrue(self.world.ground((0.0, -500.0))[0])
        self.assertFalse(self.world.ground((0.0, 500.0))[0])
        self.assertIsNone(self.world.ground((9000.0, 0.0)))
        self.assertFalse(self.world.clear((200.0, 400.0), 5.0))
        self.assertTrue(self.world.clear((-800.0, 1000.0), 5.0))
        self.assertTrue(((self.world.tall[:, 1] > 370) & (self.world.tall[:, 1] < 430)).all())

    def test_towers_on_land_behind_nothing(self):
        self.assertGreater(len(self.towers), 20)
        radii = {v["asset"]: v["radius"] for v in CONFIG["towers"]["variants"]}
        views = ph.viewpoints(self.axis)
        for item in self.towers:
            iso = np.array([-item["z"], -item["x"]])
            self.assertGreater(iso[1], -100.0)                                    # jamais en mer ni sur l'autre rive
            _, _, dist = self.axis.nearest(iso)
            self.assertTrue(CONFIG["towers"]["range"][0] <= dist <= CONFIG["towers"]["range"][1])
            self.assertFalse(ph.in_front_of_building(views, iso, radii[item["asset"]] * item["scale"][0], self.world.tall))

    def test_in_front_of_building(self):
        views = np.array([[200.0, 0.0]])
        self.assertTrue(ph.in_front_of_building(views, np.array([200.0, 300.0]), 20.0, self.world.tall))     # devant
        self.assertFalse(ph.in_front_of_building(views, np.array([200.0, 700.0]), 20.0, self.world.tall))    # derrière
        self.assertFalse(ph.in_front_of_building(views, np.array([700.0, 300.0]), 20.0, self.world.tall))    # à côté

    def test_same_instances(self):
        self.assertEqual(self.towers, ph.towers(self.axis, self.world, tower_spec(), log=lambda *_: None))

    def test_far_trees_dry_and_clear(self):
        spec = dict(CONFIG["undergrowth"]["farTrees"], maxCount=200)
        found = pu.far_trees(self.axis, self.world, random.Random(1), spec, [], [(0.0, -200.0, 600.0)])
        self.assertTrue(0 < len(found) <= 200)
        for tree in found:
            iso = np.array([-tree["z"], -tree["x"]])
            self.assertFalse(self.world.ground(iso)[0])
            self.assertTrue(self.world.clear(iso, spec["marginM"]))
            self.assertGreater(np.hypot(tree["x"], tree["z"] + 200.0), 600.0)     # à l'écart d'une tour

    def test_massifs_on_grass_only(self):
        lawn = np.array(quad(50, 350, 25, 80, 0.0), dtype=float)
        base = np.array(quad(-50, 450, -200, 200, -0.01), dtype=float)
        ground = pd.Ground(np.concatenate([base, lawn]), [0, 0, 1, 1], ["paving", "ac_ml_5"], set())
        box = {"center": {"x": 200.0, "y": 14.0, "z": 1.0}, "right": {"x": 1.0, "y": 0.0, "z": 0.0}, "up": {"x": 0.0, "y": 0.0, "z": 1.0},
               "front": {"x": 0.0, "y": 1.0, "z": 0.0}, "halfSize": {"x": 200.0, "y": 0.2, "z": 1.0}}
        planner = pu.Planner(self.axis, ground, pd.Obstacles([box]), [], [], 2.0)
        spec = dict(CONFIG["undergrowth"]["massifs"], clumps=8)
        placed, clumps = pu.massifs(planner, random.Random(3), spec, lawn)
        self.assertEqual(placed, len(planner.out))
        self.assertEqual(clumps, 8)
        for plant in planner.out:
            self.assertIn(plant["species"], ("scrub", "saw_palmetto"))
            iso = (-plant["z"], -plant["x"])
            self.assertTrue(49.9 <= iso[0] <= 350.1 and 24.9 <= iso[1] <= 80.1)


class LibraryTest(unittest.TestCase):
    def test_towers_within_sixty_triangles(self):
        with open(os.path.join(LIB, "assets.json"), encoding="utf-8") as handle:
            ids = {a["id"] for a in json.load(handle)["assets"]}
        self.assertTrue(set(TOWERS) <= ids)
        for asset in TOWERS:
            path = os.path.join(LIB, asset, asset + ".glb")
            if not os.path.exists(path):
                self.skipTest("%s.glb non généré" % asset)      # GLB hors git : build-trackside-library.ps1
            counts = triangles(path)
            for lod in range(3):
                self.assertTrue(0 < counts.get("LOD%d" % lod, 0) <= 60, "%s LOD%d" % (asset, lod))


if __name__ == "__main__":
    unittest.main()
