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


with open(os.path.join(HERE, "dressing", "imola_2024_horizon.json"), encoding="utf-8") as handle:
    IMOLA = json.load(handle)
NEW_SPECIES = {"plane_tree", "lombardy_poplar", "italian_cypress"}


class ImolaTest(unittest.TestCase):
    def tearDown(self):
        pu.VARIANTS.clear()

    def test_config(self):
        self.assertNotIn("undergrowth", IMOLA)
        p = pu.settings(IMOLA["rural"])
        self.assertLessEqual(p["maxBushes"], 1200)
        self.assertLessEqual(p["maxRing"], 2500)
        self.assertTrue(p["ringTerrain"])
        species = {row[0] for key in ("under", "pines", "ring") for row in p[key]}
        self.assertEqual(species, NEW_SPECIES | {"slender_oak", "scrub"})
        self.assertEqual({r[0] for r in p["ring"]}, NEW_SPECIES | {"slender_oak"})
        re.compile(p["blockedGround"])

    def test_variants_default_same_draws(self):
        """Sans `variants`, `variant_of` tire comme `randrange(3)` : même suite du générateur."""
        one, two = random.Random(9), random.Random(9)
        self.assertEqual([pu.variant_of(one, "live_oak") for _ in range(50)], [two.randrange(3) for _ in range(50)])
        self.assertEqual(one.random(), two.random())

    def test_variants_from_registry(self):
        path = os.path.join(HERE, "..", "..", "..", "content", "vegetation", "species.json")
        self.assertEqual(pu.load_variants(path).get("live_oak", 3), 3)
        pu.VARIANTS["plane_tree"] = 5
        rng = random.Random(2)
        self.assertEqual({pu.variant_of(rng, "plane_tree") for _ in range(200)}, {0, 1, 2, 3, 4})
        self.assertLess(max(pu.variant_of(rng, "live_oak") for _ in range(200)), 3)

    def test_decorrelate(self):
        for species in NEW_SPECIES:
            pu.VARIANTS[species] = 5
        rng = random.Random(4)

        def tree(species, spread):
            return {"species": species, "variant": rng.randrange(5), "x": rng.uniform(0, spread), "z": rng.uniform(0, spread),
                    "y": 0.0, "yawDeg": rng.choice([0.0, 10.0, 20.0, 190.0]), "heightM": 20, "rMaxM": 5}

        fixed = [tree("plane_tree", 12) for _ in range(6)]
        added = [tree(s, 12) for s in sorted(NEW_SPECIES) for _ in range(12)]
        state = rng.getstate()
        pu.decorrelate(fixed, added)
        self.assertEqual(rng.getstate(), state)                  # aucun tirage
        every = fixed + added
        for a in every:
            for b in every:
                if a is b or a["species"] != b["species"] or a["variant"] != b["variant"]:
                    continue
                if math.hypot(a["x"] - b["x"], a["z"] - b["z"]) < 6.0:
                    gap = abs(a["yawDeg"] - b["yawDeg"]) % 360.0
                    self.assertGreaterEqual(min(gap, 360.0 - gap), 30.0)

    def test_decorrelate_skips_three_variants(self):
        a = {"species": "live_oak", "variant": 1, "x": 0.0, "z": 0.0, "y": 0, "yawDeg": 5.0, "heightM": 20, "rMaxM": 5}
        b = dict(a, x=1.0)
        pu.decorrelate([], [a, b])
        self.assertEqual((a["variant"], b["variant"], b["yawDeg"]), (1, 1, 5.0))

    def test_terrain_relief(self):
        import struct
        import tempfile
        with tempfile.TemporaryDirectory() as folder:
            vertices = [(0, 0, 3), (-200, 0, 3), (0, -200, 3), (-200, -200, 3)]       # ISO : x -> -z Godot, y -> -x Godot
            blob = bytes([4]) + struct.pack("<I", 0x31545352) + struct.pack("<ii", 4, 2)
            blob += b"".join(struct.pack("<6f", x, y, z, 0, 0, 0) for x, y, z in vertices)
            blob += struct.pack("<3ib", 0, 1, 2, 2) + struct.pack("<3ib", 1, 2, 3, 2)
            with open(os.path.join(folder, "terrain.bin"), "wb") as handle:
                handle.write(blob)
            relief = pu.TerrainRelief(folder, 0.0)
            self.assertIsNone(relief.height(0.0, 0.0))                                # sans far_height.bin
            self.assertTrue(relief.is_covered(100.0, 100.0))
            self.assertFalse(relief.is_covered(900.0, 900.0))

    def test_ring_outside_terrain(self):
        class Fake:
            def is_covered(self, x, z):
                return abs(x) < 300 and abs(z) < 300

            def height(self, x, z):
                return 0.01 * x
        axis = pd.Axis(frames())
        p = pu.settings(dict(IMOLA["rural"], maxRing=400, ringRange=[0, 700], ringSpacing=40))
        p["_relief"] = Fake()
        one = pu.ring(axis, [], random.Random(1), [], p)
        self.assertEqual(one, pu.ring(axis, [], random.Random(1), [], p))
        self.assertTrue(one)
        self.assertLessEqual(len(one), 400)
        for tree in one:
            self.assertFalse(abs(tree["x"]) < 300 and abs(tree["z"]) < 300)
            self.assertAlmostEqual(tree["y"], 0.01 * tree["x"], delta=0.02)


if __name__ == "__main__":
    unittest.main()
