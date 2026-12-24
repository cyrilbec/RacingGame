"""Tests du serveur de la visualisation : python -I tools/physics_view/test_view.py"""
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import view  # noqa: E402

SCENE = """[ext_resource type="PackedScene" path="res://vehicles/auto/assets/auto.glb" id="1"]
[node name="Model" type="Node3D"]
target_dimensions_meters = Vector3(1.9, 1.2, 4.5)
[node name="SteeringWheel" type="Node3D" parent="."]
transform = Transform3D(1, 0, 0, 0, 1, 0, 0, 0, 1, -0.3, 0.7, 0.2)
"""


class ViewTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.vehicles, self.data, self.web = (self.root / name for name in ("vehicles", "data", "web"))
        for path, text in {
            self.vehicles / "auto" / "vehicle.json": json.dumps({"displayName": "Auto"}),
            self.vehicles / "auto" / "model.tscn": SCENE,
            self.vehicles / "auto" / "assets" / "auto.glb": "glb",
            self.data / "auto" / "vehicle.json": json.dumps({"maneuvers": [{"id": "arret"}]}),
            self.data / "auto" / "arret.json": "{}",
            self.web / "index.html": "page",
            self.root / "secret.txt": "secret",
        }.items():
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text, encoding="utf-8")
        self.layout = {"default": {"engine": [0, 0, 0]}}

    def entry(self):
        return view.vehicle_entry("auto", self.vehicles, self.layout)

    def resolve(self, path):
        return view.resolve(path, self.web, self.data, self.vehicles, [self.entry()])

    def test_entree_du_vehicule(self):
        entry = self.entry()
        self.assertEqual(entry["name"], "Auto")
        self.assertEqual(entry["model"]["file"], "assets/auto.glb")
        self.assertEqual(entry["model"]["length"], 4.5)
        self.assertEqual(entry["model"]["steeringWheel"][9:], [-0.3, 0.7, 0.2])
        self.assertEqual(entry["layout"], self.layout["default"])

    def test_modele_absent(self):
        (self.vehicles / "auto" / "assets" / "auto.glb").unlink()
        self.assertIsNone(self.entry()["model"]["file"])
        self.assertIsNone(self.resolve("/model/auto"))

    def test_fichiers_servis(self):
        self.assertEqual(self.resolve("/?vehicle=auto"), self.web / "index.html")
        self.assertEqual(self.resolve("/data/auto/arret.json"), self.data / "auto" / "arret.json")
        self.assertEqual(self.resolve("/model/auto"), self.vehicles / "auto" / "assets" / "auto.glb")

    def test_rien_hors_des_dossiers(self):
        for path in ("/../secret.txt", "/data/../secret.txt", "/data/auto/..\\..\\secret.txt", "/%2e%2e/secret.txt", "/model/..", "/model/autre", "/C:/secret.txt", "/absent.js"):
            self.assertIsNone(self.resolve(path), path)

    def test_enregistrements_perimes(self):
        recent = os.stat(self.data / "auto" / "vehicle.json").st_mtime
        for path in (self.vehicles / "auto" / "vehicle.json",):
            os.utime(path, (recent - 100, recent - 100))
        self.assertFalse(view.stale("auto", recent - 50, self.data, self.vehicles))
        self.assertTrue(view.stale("auto", recent + 50, self.data, self.vehicles))
        (self.data / "auto" / "arret.json").unlink()
        self.assertTrue(view.stale("auto", 0, self.data, self.vehicles))

    def test_tour_demande(self):
        stages = [{"id": "piste", "name": "Piste"}]
        self.assertEqual(view.lap_request("/api/lap/auto/piste", [self.entry()], stages), ("auto", "piste"))
        for path in ("/api/lap/auto/autre", "/api/lap/autre/piste", "/api/lap/auto", "/api/lap/auto/piste/..", "/api/lap/auto/--out", "/data/lap/auto/piste"):
            self.assertIsNone(view.lap_request(path, [self.entry()], stages), path)

    def test_tour_perime(self):
        stages = self.root / "stages"
        (stages / "piste" / "ai").mkdir(parents=True)
        (stages / "piste" / "stage.json").write_text(json.dumps({"displayName": "Piste"}), encoding="utf-8")
        self.assertEqual(view.stage_entries(stages), [{"id": "piste", "name": "Piste"}])
        stale = lambda sources=0: view.lap_stale("auto", "piste", sources, self.data, self.vehicles, stages)
        self.assertTrue(stale())
        (self.data / "stages").mkdir()
        made = [self.data / "auto" / "tour-piste.json", self.data / "stages" / "piste.json"]
        for path in made:
            path.write_text("{}", encoding="utf-8")
        now = made[0].stat().st_mtime
        self.assertFalse(stale(now - 10))
        self.assertTrue(stale(now + 10))
        line = stages / "piste" / "ai" / "auto.line.json"
        line.write_text("{}", encoding="utf-8")
        os.utime(line, (now + 10, now + 10))
        self.assertTrue(stale())

    def test_vehicules_du_depot(self):
        for vehicle in view.vehicle_ids():
            self.assertIsNotNone(view.vehicle_entry(vehicle)["model"]["length"], vehicle)


if __name__ == "__main__":
    unittest.main()
