"""Tests de audit_stage.py et inventory_ac_track.py sur le mini-mod synthétique.

Lancer : python -I -m unittest discover -s tools/content/assetto_corsa -p "test_audit_stage.py" -v
"""
import contextlib
import io
import json
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import ac_track_fixture as fixture  # noqa: E402
import audit_stage  # noqa: E402
import inventory_ac_track  # noqa: E402


class AuditCase(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self._tmp.cleanup)
        self.tmp = Path(self._tmp.name)
        self.stages = self.tmp / "stages"
        self.out = self.stages / "ring"

    def build(self, *extra, **options):
        mod = fixture.build_mod(self.tmp, **options)
        result = subprocess.run([sys.executable, "-I", str(HERE / "import_ac_track.py"), str(mod), "--id", "ring",
                                 "--output", str(self.out), *extra], capture_output=True, cwd=HERE)
        self.assertEqual(result.returncode, 0, result.stdout)
        return mod

    def audit(self, *extra, phase="contact", recipe=None):
        recipe_path = self.tmp / "recipe.json"
        recipe_path.write_text(json.dumps(recipe or {}), encoding="utf-8")
        report = self.tmp / "audit.json"
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            code = audit_stage.main(["ring", "--stages", str(self.stages), "--phase", phase,
                                     "--recipe", str(recipe_path), "--json", str(report), *extra])
        results = {r["code"]: r for r in json.loads(report.read_text("utf-8"))["results"]}
        return code, results, output.getvalue()

    def test_clean_ring_passes_contact_phase(self):
        self.build()
        code, results, output = self.audit()
        self.assertEqual(code, 0, output)
        self.assertEqual({r["status"] for r in results.values()}, {"PASS"}, output)

    def test_obstacle_on_the_axis_fails_then_can_be_waived(self):
        self.build()
        route = json.loads((self.out / "route.json").read_text("utf-8"))
        frame = route["frames"][100]
        center = dict(frame["center"], z=frame["center"]["z"] + .6)
        forward = frame["forward"]
        box = {"center": center, "right": {"x": forward["y"], "y": -forward["x"], "z": 0},
               "up": {"x": 0, "y": 0, "z": 1}, "front": dict(forward, z=0), "halfSize": {"x": .5, "y": .6, "z": .5}}
        (self.out / "obstacles.json").write_text(json.dumps([box]), encoding="utf-8")
        code, results, output = self.audit()
        self.assertEqual((code, results["C06"]["status"]), (1, "FAIL"), output)
        code, results, output = self.audit(recipe={"waivers": {"C06": {"limit": 1, "reason": "essai"}}})
        self.assertEqual((code, results["C06"]["status"]), (0, "DEROG"), output)

    def test_hole_in_the_road_is_located(self):
        self.build()
        path = self.out / "terrain.bin"
        raw = path.read_bytes()
        _, vertex_count, face_count = struct.unpack_from("<5sii", raw)
        vertices = np.frombuffer(raw, "<f4", vertex_count * 6, 13).reshape(-1, 6)
        records = np.frombuffer(raw, [("v", "<i4", 3), ("m", "u1")], face_count, 13 + vertex_count * 24)
        middle = vertices[records["v"], :2].mean(axis=1)
        keep = records[~((middle[:, 0] < -90) & (np.abs(middle[:, 1]) < 15))]
        path.write_bytes(struct.pack("<5sii", b"\x04RST1", vertex_count, len(keep)) + vertices.tobytes() + keep.tobytes())
        code, results, output = self.audit()
        self.assertEqual((code, results["C04a"]["status"]), (1, "FAIL"), output)
        self.assertIn("station", results["C04a"]["where"][0])

    def test_ground_without_scenery_is_reported_until_kept(self):
        self.build()
        _, results, output = self.audit(phase="livraison")
        self.assertEqual(results["C10-grass"]["status"], "FAIL", output)
        self.assertEqual(results["C10-asphalt"]["status"], "PASS", output)
        self.build("--visual-keep-physical", "^1GRASS")
        _, results, output = self.audit(phase="livraison")
        self.assertEqual(results["C10-grass"]["status"], "PASS", output)

    def test_locate_gives_station_and_distance(self):
        self.build()
        center = json.loads((self.out / "route.json").read_text("utf-8"))["frames"][50]["center"]
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            audit_stage.main(["ring", "--stages", str(self.stages), f"--locate={center['x']},{center['y']}"])
        self.assertIn("à 0.0 m", output.getvalue())


class InventoryCase(unittest.TestCase):
    def test_unknown_keys_layouts_and_recipe(self):
        with tempfile.TemporaryDirectory() as tmp:
            mod = fixture.build_mod(Path(tmp), layouts=("drift", "gp"), unknown_keys=True)
            result, recipe = inventory_ac_track.inventory(mod, "", "ring")
        self.assertEqual(result["layout"], "gp")
        self.assertEqual(recipe["surfaceMap"], "surface-maps/ring.json")
        self.assertEqual(sorted(result["unknownSurfaceKeys"]), ["FOO"])
        self.assertIn("1FOO_0", result["meshExamples"]["FOO"])


if __name__ == "__main__":
    unittest.main()
