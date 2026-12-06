"""Tests du mode campagne de place_undergrowth.py (clé `rural` de dressing/road_atlanta_horizon.json). python -I tools/content/trackside/test_undergrowth_rural.py"""
import json
import math
import os
import random
import re
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
sys.path.insert(0, os.path.join(HERE, ".."))
import place_dressing as pd  # noqa: E402
import place_undergrowth as pu  # noqa: E402
from test_place_dressing import frames  # noqa: E402

with open(os.path.join(HERE, "dressing", "road_atlanta_horizon.json"), encoding="utf-8") as handle:
    CONFIG = json.load(handle)
PALMS = {"saw_palmetto", "sabal", "washingtonia"}


class RuralTest(unittest.TestCase):
    def test_defaults_are_sebring(self):
        p = pu.settings(None)
        self.assertEqual(p["under"], pu.UNDER)
        self.assertEqual(p["ring"], pu.RING)
        self.assertEqual(p["ringRange"], pu.RING_RANGE)
        self.assertIsNone(p["maxRing"])

    def test_config(self):
        self.assertNotIn("undergrowth", CONFIG)
        p = pu.settings(CONFIG["rural"])
        self.assertLessEqual(p["maxBushes"], 1200)
        self.assertLessEqual(p["maxRing"], 2500)
        species = {row[0] for key in ("under", "pines", "ring") for row in p[key]}
        self.assertEqual(species, {"scrub", "slash_pine", "laurel_oak", "slender_oak"})
        self.assertFalse(species & PALMS)

    def test_unknown_key(self):
        with self.assertRaises(SystemExit):
            pu.settings({"nope": 1})

    def trees(self):
        rng = random.Random(3)
        return [{"species": "laurel_oak", "variant": 0, "x": rng.uniform(-300, 300), "z": rng.uniform(-300, 300), "y": 2.0 + 0.01 * i,
                 "yawDeg": 0, "heightM": 20, "rMaxM": 10} for i in range(400) for _ in [0]]

    def test_ring_cap_start_and_relief(self):
        axis, trees = pd.Axis(frames()), self.trees()
        for tree in trees:
            tree["y"] = round(0.02 * tree["x"], 2)                       # pente suivie par l'anneau
        p = pu.settings(dict(CONFIG["rural"], maxRing=300, ringRange=[100, 700], ringSpacing=40))
        one = pu.ring(axis, trees, random.Random(1), [], p)
        two = pu.ring(axis, trees, random.Random(1), [], p)
        self.assertEqual(one, two)
        self.assertEqual(len(one), 300)
        distances = sorted(pu.godot_dist_to_axis(axis, t["x"], t["z"])[0] for t in trees)
        start = max(100, distances[int(len(distances) * p["ringStartPercentile"])])
        for tree in one:
            self.assertGreaterEqual(pu.godot_dist_to_axis(axis, tree["x"], tree["z"])[0], start - 1e-6)
            self.assertNotIn(tree["species"], PALMS)
        east, west = [t["y"] for t in one if t["x"] > 400], [t["y"] for t in one if t["x"] < -400]
        self.assertTrue(east and west and sum(east) / len(east) - sum(west) / len(west) > 4.0)   # altitude suit le relief


with open(os.path.join(HERE, "dressing", "daytona_horizon.json"), encoding="utf-8") as handle:
    DAYTONA = json.load(handle)


class DaytonaTest(unittest.TestCase):
    def test_config(self):
        self.assertNotIn("undergrowth", DAYTONA)
        p = pu.settings(DAYTONA["rural"])
        self.assertLessEqual(p["maxBushes"], 1200)
        self.assertLessEqual(p["maxRing"], 2500)
        self.assertEqual({r[0] for r in p["under"]}, {"scrub", "saw_palmetto"})
        self.assertEqual({r[0] for key in ("pines", "ring") for r in p[key]}, {"slash_pine", "washingtonia", "sabal"})
        self.assertTrue(p["ringRelief"])
        re_blocked = re.compile(p["blockedGround"])
        self.assertTrue(re_blocked.search("road_dayt_asphalt_002_diff"))
        self.assertFalse(re_blocked.search("GRASS_FIELD_01"))

    def test_defaults_unchanged(self):
        p = pu.settings(None)
        self.assertIsNone(p["blockedGround"])
        self.assertIsNone(p["ringKeepOutM"])

    def test_ring_keep_out(self):
        axis = pd.Axis(frames())
        rng = random.Random(3)
        trees = [{"species": "live_oak", "variant": 0, "x": rng.uniform(-300, 300), "z": rng.uniform(-300, 300), "y": 1.0,
                  "yawDeg": 0, "heightM": 20, "rMaxM": 10} for _ in range(300)]
        base = dict(DAYTONA["rural"], ringRange=[100, 700], ringSpacing=40, maxRing=None, ringKeepOutM=None)
        free = pu.ring(axis, trees, random.Random(1), [], pu.settings(base))
        self.assertTrue(free)
        spot = (free[0]["x"], free[0]["z"])
        kept = pu.ring(axis, trees, random.Random(1), [spot], pu.settings(dict(base, ringKeepOutM=20)))
        for tree in kept:
            self.assertGreaterEqual(math.hypot(tree["x"] - spot[0], tree["z"] - spot[1]), 20.0)
        self.assertTrue(kept)
        self.assertEqual(kept, pu.ring(axis, trees, random.Random(1), [spot], pu.settings(dict(base, ringKeepOutM=20))))


if __name__ == "__main__":
    unittest.main()
