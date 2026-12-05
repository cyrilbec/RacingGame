"""Tests de audit_stage.py, inventory_ac_track.py et register_stage.py sur le mini-mod synthétique.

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
import register_stage  # noqa: E402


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


class RegisterCase(unittest.TestCase):
    FILES = (register_stage.FRONTIER, register_stage.CONTEXT, register_stage.README)
    ID = "mini_anneau"  # « ring » figure déjà dans « string » : C14 cherche une sous-chaîne
    setUp, build = AuditCase.setUp, AuditCase.build

    def repository(self):
        self.build()
        root = self.tmp / "repo"
        for name in self.FILES:
            (root / name).parent.mkdir(parents=True, exist_ok=True)
            (root / name).write_bytes((audit_stage.ROOT / name).read_bytes())
        (root / "content/stages" / self.ID).mkdir(parents=True)
        for name in ("stage.json", "route.json", "attribution.json"):
            (root / "content/stages" / self.ID / name).write_bytes((self.out / name).read_bytes())
        return root

    def register(self, root, output):
        log = self.tmp / "headless.log"
        log.write_text(output, encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()):
            return register_stage.main([self.ID, "--root", str(root), "--log", str(log)])

    def registered(self, root):
        audit = audit_stage.Audit({})
        with contextlib.redirect_stdout(io.StringIO()):
            audit_stage.check_registration(audit, root, self.ID)
        return audit.results[0]

    def test_one_command_turns_c14_green_and_only_adds(self):
        root = self.repository()
        before = {name: (root / name).read_text("utf-8").splitlines() for name in self.FILES}
        self.assertEqual((self.registered(root)["status"], len(self.registered(root)["where"])), ("FAIL", 3))
        fingerprint = "AB" * 32
        output = f"FAIL json : empreintes différentes. stage:{self.ID} : empreinte non inscrite, observée {fingerprint}"
        self.assertEqual(self.register(root, output), 0)
        self.assertEqual(self.registered(root)["status"], "PASS")
        after = {name: (root / name).read_text("utf-8").splitlines() for name in self.FILES}
        changed = {name: [line for line in before[name] if line not in after[name]] for name in self.FILES}
        self.assertEqual(len(changed[register_stage.FRONTIER]), 2)  # liste des identifiants et nombre
        self.assertEqual(changed[register_stage.CONTEXT] + changed[register_stage.README], [])
        self.assertIn(f'        ["stage:{self.ID}"] = "{fingerprint}",', after[register_stage.CONTEXT])
        self.assertTrue(any(line.startswith("Circuit fermé de") for line in after[register_stage.README]))
        written = [(root / name).read_bytes() for name in self.FILES]
        self.assertEqual(self.register(root, ""), 0)  # déjà inscrit : rien à relire ni à écrire
        self.assertEqual([(root / name).read_bytes() for name in self.FILES], written)

    def test_nothing_is_written_without_a_fingerprint(self):
        root = self.repository()
        written = [(root / name).read_bytes() for name in self.FILES]
        with self.assertRaises(SystemExit):
            self.register(root, "PASS json")
        self.assertEqual([(root / name).read_bytes() for name in self.FILES], written)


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
