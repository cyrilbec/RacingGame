"""Tests de place_birds : circuit synthétique (route droite, bande d'asphalte, obstacle, arbres) puis Sebring.
python -I tools/content/wildlife/test_place_birds.py
"""
import json
import os
import struct
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import place_birds as pb  # noqa: E402

ROOT = Path(HERE).parents[2]
SEBRING = ROOT / "content" / "stages" / "sebring"
RECIPE = {
    "seed": 7, "distanceM": [8, 30], "nearM": 20, "nearFraction": 0.75, "maxSlopeDeg": 20,
    "groundMaterials": ["grass"], "obstacleMarginM": 0.5, "minSpacingM": 0.3, "alternateM": [40, 120],
    "ground": [{"species": "white_ibis", "groups": 4, "min": 6, "max": 10, "spreadM": 3}],
    "perch": [{"species": "grackle", "groups": 2, "min": 5, "max": 8, "treeMaxDistM": 40, "minTreeHeightM": 6,
               "treeSpecies": ["laurel_oak"]}],
    "soar": [{"species": "turkey_vulture", "entries": 1, "count": 2, "radiusMeters": 100, "offsetM": [10, 24]}],
}


def write_terrain(path, quads):
    """quads : (x0, y0, x1, y1, matériau) à plat z = 0 ou (x0, y0, x1, y1, matériau, z1) pour un plan incliné en x."""
    verts, faces = [], []
    for q in quads:
        x0, y0, x1, y1, m = q[:5]
        z1 = q[5] if len(q) > 5 else 0.0
        b = len(verts)
        verts += [(x0, y0, 0.0), (x1, y0, z1), (x1, y1, z1), (x0, y1, 0.0)]
        faces += [(b, b + 1, b + 2, m), (b, b + 2, b + 3, m)]
    data = bytes([4]) + struct.pack("<I", 0x31545352) + struct.pack("<ii", len(verts), len(faces))
    data += b"".join(struct.pack("<6f", *v, 0, 0, 0) for v in verts)
    data += b"".join(struct.pack("<3iB", *f) for f in faces)
    path.write_bytes(data)


def make_stage(root):
    frames = [{"station": float(s), "center": {"x": float(s), "y": 0.0, "z": 0.0}, "forward": {"x": 1.0, "y": 0.0}}
              for s in range(0, 1001, 10)]
    (root / "route.json").write_text(json.dumps({"frames": frames}), encoding="utf-8")
    write_terrain(root / "terrain.bin", [(-50, -80, 1100, -6, 2), (-50, -6, 1100, 6, 0), (-50, 6, 1100, 80, 2)])
    box = {"center": {"x": 500.0, "y": 14.0, "z": 0.0}, "right": {"x": 1, "y": 0, "z": 0}, "up": {"x": 0, "y": 0, "z": 1},
           "front": {"x": 0, "y": 1, "z": 0}, "halfSize": {"x": 400.0, "y": 1.0, "z": 0.5}}
    (root / "obstacles.json").write_text(json.dumps([box]), encoding="utf-8")
    # repère Godot : (x, y, z) = (-y_phys, z_phys, x_phys) ; arbres à 15 m, 28,5 m et 60 m de l'axe
    trees = [{"species": "laurel_oak", "variant": 0, "x": -(15.0 if i % 2 else -15.0) * (1.0 if i % 4 < 2 else 1.9), "y": 0.0, "z": -(20.0 + 60.0 * i),
              "yawDeg": 0, "heightM": 10.0, "rMaxM": 4.0} for i in range(16)]
    trees += [{"species": "laurel_oak", "variant": 0, "x": -60.0, "y": 0.0, "z": -100.0, "yawDeg": 0, "heightM": 10.0, "rMaxM": 4.0}]
    (root / "vegetation.json").write_text(json.dumps({"schemaVersion": 1, "trees": trees}), encoding="utf-8")


class Synthetic(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        cls.stage = Path(cls.tmp.name)
        make_stage(cls.stage)
        cls.data = pb.generate(cls.stage, RECIPE)
        cls.doc = json.loads(cls.data)

    @classmethod
    def tearDownClass(cls):
        cls.tmp.cleanup()

    def spots(self, group):
        return [s for part in ("home", "alternate") for s in group.get(part, {}).get("spots", [])]

    def test_same_bytes_twice(self):
        self.assertEqual(self.data, pb.generate(self.stage, RECIPE))

    def test_checks_pass(self):
        self.assertEqual(pb.check(self.stage, RECIPE, self.doc), [])

    def test_counts_and_alternate_half(self):
        ground = [g for g in self.doc["groups"] if g["species"] == "white_ibis"]
        self.assertEqual(len(ground), 4)
        self.assertEqual(sum("alternate" in g for g in ground), 2)
        for g in ground:
            self.assertIn(len(g["home"]["spots"]), range(6, 11))
            if "alternate" in g:
                self.assertEqual(len(g["alternate"]["spots"]), len(g["home"]["spots"]))
        self.assertEqual(len(self.doc["soar"]), 1)

    def test_distance_never_on_road_or_obstacle(self):
        for g in self.doc["groups"]:
            if g["species"] != "white_ibis":
                continue
            for s in self.spots(g):
                self.assertTrue(8.0 <= abs(s["y"]) <= 30.0, s)
                self.assertEqual(s["z"], 0.0)
                self.assertFalse(13.0 <= s["y"] <= 15.0 and s["x"] < 900.0, f"dans l'obstacle {s}")

    def test_perch_on_near_trees_only(self):
        perch = [g for g in self.doc["groups"] if g["species"] == "grackle"]
        self.assertEqual(len(perch), 2)
        for g in perch:
            for s in g["home"]["spots"]:
                self.assertTrue(13.5 <= abs(s["y"]) <= 30.0, s)  # arbres à 15 et 28,5 m ; celui à 60 m est exclu
                self.assertTrue(8.0 <= s["z"] <= 10.0, s)

    def test_spacing(self):
        pts = np.array([[s["x"], s["y"], s["z"]] for g in self.doc["groups"] for s in self.spots(g)])
        for i in range(len(pts)):
            d = np.linalg.norm(pts[i + 1:] - pts[i], axis=1)
            self.assertTrue(len(d) == 0 or d.min() >= 0.3 - 1e-9)

    def test_steep_ground_refused(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            make_stage(root)
            write_terrain(root / "terrain.bin", [(-50, -80, 1100, -6, 2, 600.0), (-50, -6, 1100, 6, 0), (-50, 6, 1100, 80, 2, 600.0)])
            with self.assertRaises(SystemExit):
                pb.generate(root, {**RECIPE, "perch": [], "soar": []})


@unittest.skipUnless((SEBRING / "terrain.bin").exists(), "Sebring absent")
class Sebring(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        recipe = json.loads((Path(HERE) / "recipes" / "sebring.json").read_text(encoding="utf-8"))
        cls.recipe = recipe
        cls.data = pb.generate(SEBRING, recipe)
        cls.doc = json.loads(cls.data)

    def test_counts(self):
        groups = self.doc["groups"]
        birds = sum(len(g["home"]["spots"]) for g in groups) + sum(s["count"] for s in self.doc["soar"])
        self.assertIn(len(groups), range(16, 21))
        self.assertIn(birds, range(200, 301))
        self.assertEqual(sum(s["count"] for s in self.doc["soar"]), 4)
        axis = pb.Axis(*pb.load_route(SEBRING))
        near = 0
        for g in groups:
            pts = np.array([[s["x"], s["y"]] for s in g["home"]["spots"]]).mean(axis=0)
            near += axis.distance(pts) < 20.0
        self.assertGreaterEqual(near, 12)
        species = {g["species"] for g in groups}
        self.assertEqual(species, {"white_ibis", "cattle_egret", "grackle"})

    def test_checks_and_reproducible(self):
        self.assertEqual(pb.check(SEBRING, self.recipe, self.doc), [])
        self.assertEqual(self.data, pb.generate(SEBRING, self.recipe))

    def test_committed_file_matches(self):
        committed = SEBRING / "wildlife.json"
        if committed.exists():
            self.assertEqual(committed.read_bytes().replace(b"\r\n", b"\n"), self.data)  # autocrlf


if __name__ == "__main__":
    unittest.main()
