"""Tests de import_ac_track.py sur un mini-mod synthÃ©tique.

Lancer : python -I -m unittest discover -s tools/assetto_corsa -p "test_import_ac_track.py" -v
"""
import json
import math
import os
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ac_track_fixture as fixture  # noqa: E402
from kn5 import Kn5  # noqa: E402

TOOL = os.path.join(HERE, "import_ac_track.py")
REPORT_KEYS = ("schema", "id", "layout", "mode", "warnings", "unknownSurfaceKeys", "droppedMeshKeys",
               "contactFaces", "obstacles", "routeLengthMeters", "timing", "visual", "visualBytes",
               "terrainBytes", "seconds")


class ImportCase(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self._tmp.cleanup)
        self.tmp = Path(self._tmp.name)
        self.out = self.tmp / "out"
        self.report_path = self.tmp / "report.json"

    def run_tool(self, mod, *extra, report=True):
        command = [sys.executable, "-I", TOOL, str(mod), "--output", str(self.out)]
        if report:
            command += ["--report", str(self.report_path)]
        result = subprocess.run(command + list(extra), capture_output=True, text=True, encoding="utf-8",
                                errors="replace", cwd=HERE)
        return result.returncode, result.stdout + result.stderr

    def imported(self, report=True, **options):
        mod = fixture.build_mod(self.tmp, **options)
        code, output = self.run_tool(mod, report=report)
        self.assertEqual(code, 0, output)
        return output

    def report(self):
        return json.loads(self.report_path.read_text("utf-8"))

    def stage(self):
        return json.loads((self.out / "stage.json").read_text("utf-8"))


def glb_json(path):
    data = Path(path).read_bytes()
    length = struct.unpack("<I", data[12:16])[0]
    return json.loads(data[20:20 + length])


def node_matrix(node):
    if "matrix" in node:
        return np.array(node["matrix"]).reshape(4, 4).T
    matrix = np.eye(4)
    matrix[:3, 3] = node.get("translation", (0, 0, 0))
    return matrix


def world_nodes(document):
    """(nom du maillage, matrice monde) pour chaque nÅ“ud portant un maillage."""
    found = []
    nodes = document["nodes"]
    roots = [n for s in document.get("scenes", [{"nodes": range(len(nodes))}]) for n in s["nodes"]]
    stack = [(i, np.eye(4)) for i in roots]
    while stack:
        index, parent = stack.pop()
        node = nodes[index]
        world = parent @ node_matrix(node)
        if "mesh" in node:
            found.append((document["meshes"][node["mesh"]].get("name", ""), node["mesh"], world))
        stack.extend((c, world) for c in node.get("children", []))
    return found


class TestImport(ImportCase):
    def test_loop_timing(self):
        self.imported()
        timing = self.stage()["timing"]
        start, finish = timing["startStationMeters"], timing["finishStationMeters"]
        self.assertAlmostEqual(start, 35, delta=0.5)
        self.assertAlmostEqual(finish - start, 628.3, delta=2)
        passes = timing["checkpointsMeters"]
        self.assertEqual(len(passes), 1, passes)
        self.assertAlmostEqual(passes[0], start + 314.2, delta=3)
        self.assertEqual(self.report()["mode"], "loop")

    def test_point_to_point(self):
        self.imported(ai="arc")
        timing = self.stage()["timing"]
        self.assertEqual(self.report()["mode"], "point-to-point")
        self.assertAlmostEqual(timing["finishStationMeters"] - timing["startStationMeters"], 314.2, delta=3)
        self.assertEqual(timing["checkpointsMeters"], [])

    def test_contact_faces(self):
        self.imported()
        faces = self.report()["contactFaces"]
        self.assertGreaterEqual(faces["Asphalt"], 144)
        self.assertEqual(faces["Curb"], 144)
        self.assertGreaterEqual(faces["Grass"], 144)
        self.assertTrue((self.out / "terrain.bin").exists())

    def test_walls(self):
        self.imported(report=False)
        boxes = json.loads((self.out / "obstacles.json").read_text("utf-8"))
        self.assertGreaterEqual(len(boxes), 36)
        for box in boxes:
            self.assertTrue(129 <= math.hypot(box["center"]["x"], box["center"]["y"]) <= 133, box["center"])

    def test_unknown_keys(self):
        self.imported(unknown_keys=True)
        report = self.report()
        self.assertEqual(report["unknownSurfaceKeys"], {"FOO": 0.6})
        self.assertEqual(report["droppedMeshKeys"], ["BAR"])
        self.assertTrue(any("FOO" in w for w in report["warnings"]), report["warnings"])
        self.assertTrue(any("BAR" in w for w in report["warnings"]), report["warnings"])

    def test_instances(self):
        self.imported(report=False, instances=True)
        document = glb_json(self.out / "fixture_ring.glb")
        centers = []
        for name, mesh, world in world_nodes(document):
            if not name.startswith("tree"):
                continue
            accessor = document["accessors"][document["meshes"][mesh]["primitives"][0]["attributes"]["POSITION"]]
            middle = (np.array(accessor["min"]) + np.array(accessor["max"])) / 2
            centers.append((world @ np.append(middle, 1))[:3])
        self.assertEqual(len(centers), 2, centers)
        self.assertAlmostEqual(float(np.linalg.norm(centers[0] - centers[1])), 500, delta=0.01)

    def test_rotation_warning(self):
        self.imported(instances=True, rotation="0,90,0")
        self.assertTrue(any("ROTATION" in w and "deco.kn5" in w for w in self.report()["warnings"]),
                        self.report()["warnings"])

    def test_layouts(self):
        mod = fixture.build_mod(self.tmp, layouts=("gp", "short"))
        code, output = self.run_tool(mod, report=False)
        self.assertNotEqual(code, 0)
        self.assertIn("gp", output)
        self.assertIn("short", output)
        code, output = self.run_tool(mod, "--list-layouts", report=False)
        self.assertEqual(code, 0, output)
        self.assertIn("gp", output)
        self.assertIn("short", output)
        code, output = self.run_tool(mod, "--layout", "short", report=False)
        self.assertEqual(code, 0, output)

    def test_missing_ai(self):
        mod = fixture.build_mod(self.tmp, ai=None)
        code, output = self.run_tool(mod, report=False)
        self.assertNotEqual(code, 0)
        self.assertIn("--axis", output)
        axis = self.tmp / "axis.csv"
        fixture.write_axis_csv(axis)
        code, output = self.run_tool(mod, "--axis", str(axis), report=False)
        self.assertEqual(code, 0, output)
        timing = self.stage()["timing"]
        self.assertAlmostEqual(timing["finishStationMeters"] - timing["startStationMeters"], 628.3, delta=2)

    def test_exclude_kn5(self):
        mod = fixture.build_mod(self.tmp, instances=True)
        code, output = self.run_tool(mod)
        self.assertEqual(code, 0, output)
        faces = self.report()["contactFaces"]
        self.assertTrue(any(name.startswith("tree") for name, _, _ in
                            world_nodes(glb_json(self.out / "fixture_ring.glb"))))
        code, output = self.run_tool(mod, "--exclude", "^DECO")
        self.assertEqual(code, 0, output)
        self.assertIn("deco.kn5 : écarté (--exclude)", output)
        self.assertFalse(any(name.startswith("tree") for name, _, _ in
                             world_nodes(glb_json(self.out / "fixture_ring.glb"))))
        self.assertEqual(self.report()["contactFaces"], faces)

    def test_visual_keep_physical(self):
        def visual_names():
            return {name for name, _, _ in world_nodes(glb_json(self.out / "fixture_ring.glb"))}

        mod = fixture.build_mod(self.tmp, keep_visual=True)
        code, output = self.run_tool(mod)
        self.assertEqual(code, 0, output)
        self.assertEqual(visual_names(), {"asphalt_visual"})
        code, output = self.run_tool(mod, "--visual-keep-physical", "^1GRASS")
        self.assertEqual(code, 0, output)
        self.assertEqual(visual_names(), {"asphalt_visual", "1GRASS_0", "1GRASS_visible"})
        code, output = self.run_tool(mod, "--visual-keep-physical", "^1KERB")
        self.assertEqual(code, 0, output)
        self.assertEqual(visual_names(), {"asphalt_visual", "1KERB_0"})

    def test_missing_model_file(self):
        mod = fixture.build_mod(self.tmp, missing_model=True)
        code, output = self.run_tool(mod)
        self.assertEqual(code, 0, output)
        self.assertIn("absent.kn5 : absent du mod, ignoré", output)

    def test_suffixed_walls(self):
        self.imported()
        walls = self.report()["obstacles"]
        mod = fixture.build_mod(self.tmp, suffixed_walls=True)
        code, output = self.run_tool(mod)
        self.assertEqual(code, 0, output)
        report = self.report()
        self.assertEqual(report["droppedMeshKeys"], [])
        self.assertEqual(report["obstacles"], 3 * walls)
        names = {name for name, _, _ in world_nodes(glb_json(self.out / "fixture_ring.glb"))}
        self.assertEqual(names, {"asphalt_visual"})

    def test_decorative_ini_line(self):
        # models_*.ini du mod Long Beach : ligne décorative (suite de tirets), tolérée par AC.
        mod = fixture.build_mod(self.tmp)
        models = mod / "models.ini"
        models.write_text(models.read_text(encoding="utf-8") + "\n--------\n\n", encoding="utf-8")
        code, output = self.run_tool(mod)
        self.assertEqual(code, 0, output)
        self.assertNotIn("ParsingError", output)

    def test_tire_follows_slope(self):
        self.imported(report=False)
        self.assertNotIn("tirePatchFollowsSlope", self.stage())
        code, output = self.run_tool(fixture.build_mod(self.tmp), "--tire-follows-slope", report=False)
        self.assertEqual(code, 0, output)
        self.assertIs(self.stage()["tirePatchFollowsSlope"], True)

    def test_report_schema(self):
        self.imported()
        report = self.report()
        for key in REPORT_KEYS:
            self.assertIn(key, report)
        self.assertEqual(report["visualBytes"], (self.out / report["visual"]).stat().st_size)


class TestKn5(unittest.TestCase):
    def test_kn5_roundtrip(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "t.kn5"
            tri = [((0, 0, 0), (1, 0, 0), (0, 0, 1)), ((1, 0, 0), (1, 0, 1), (0, 0, 1))]
            nodes = [fixture.mesh_node("1ROAD_0", tri), fixture.empty_node("AC_START_0", (3, 4, 5))]
            fixture.write_kn5(path, nodes, [("m", "ksPerPixel", {"txDiffuse": "a.png"})], {"a.png": b"abc"})
            with Kn5(path) as model:
                walked = {node.name: (node, world) for node, world in model.walk()}
                self.assertEqual(model.texture_bytes("a.png"), b"abc")
            self.assertEqual(model.materials[0].textures, {"txDiffuse": "a.png"})
            self.assertEqual(walked["AC_START_0"][1][:3, 3].tolist(), [3, 4, 5])
            road = walked["1ROAD_0"][0]
            self.assertEqual(road.indices.tolist(), [[0, 1, 2], [3, 4, 5]])
            self.assertEqual(road.positions[4].tolist(), [1, 0, 1])


if __name__ == "__main__":
    unittest.main()
