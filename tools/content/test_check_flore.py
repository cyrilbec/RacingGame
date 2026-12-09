"""Tests de check_flore.py (plan 67, contrat-lieux.md) sur un depot factice.

Interface supposee : check_flore.py --root <racine> --stage <id>, la racine contenant
content/stages/<id>/vegetation.json, content/vegetation/species.json et
tools/content/trackside/dressing/<id>*.json (par defaut : la racine du depot).
Sortie : une ligne par circuit (OK <id> <n> arbres | ECHEC ...) ; en cas d'echec, lignes `circuit : essence : nombre`.

Lancer : python -I tools/content/test_check_flore.py
"""
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL = os.path.join(HERE, "check_flore.py")
KNOWN = ["washingtonia", "canary_palm", "ficus", "jacaranda", "eucalyptus", "live_oak", "scrub", "slash_pine"]


def write_json(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data), "utf-8")


class TestCheckFlore(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self._tmp.cleanup)
        self.root = Path(self._tmp.name)
        write_json(self.root / "content/vegetation/species.json",
                   {"schemaVersion": 1, "species": [{"id": s, "kind": "broadleaf"} for s in KNOWN]})

    def stage(self, species):
        trees = [{"species": s, "variant": 0, "x": float(i), "y": 0.0, "z": 0.0, "yawDeg": 0.0, "heightM": 8.0, "rMaxM": 1.0}
                 for i, s in enumerate(species)]
        write_json(self.root / "content/stages/long_beach/vegetation.json", {"schemaVersion": 1, "trees": trees})

    def run_tool(self):
        result = subprocess.run([sys.executable, "-I", TOOL, "--root", str(self.root), "--stage", "long_beach"],
                                capture_output=True, text=True, encoding="utf-8", errors="replace")
        return result.returncode, result.stdout + result.stderr

    def test_forbidden_species_detected(self):
        self.stage(["washingtonia", "slash_pine", "slash_pine"])  # slash_pine connu mais interdit a Long Beach
        code, output = self.run_tool()
        self.assertEqual(code, 1, output)
        self.assertIn("long_beach : slash_pine : 2", output)
        self.assertIn("ECHEC", output)

    def test_allowed_species_accepted(self):
        self.stage(["washingtonia", "ficus", "scrub", "scrub"])
        code, output = self.run_tool()
        self.assertEqual(code, 0, output)
        self.assertIn("OK long_beach 4 arbres", output)

    def test_species_missing_from_registry(self):
        self.stage(["ficus", "banyan"])
        code, output = self.run_tool()
        self.assertEqual(code, 1, output)
        self.assertIn("long_beach : banyan : 1", output)

    def test_sebring_forbidden_and_allowed(self):
        write_json(self.root / "content/vegetation/species.json",
                   {"schemaVersion": 1, "species": [{"id": s, "kind": "broadleaf"} for s in KNOWN + []]})

        def run(species):
            trees = [{"species": s, "variant": 0, "x": float(i), "y": 0.0, "z": 0.0, "yawDeg": 0.0, "heightM": 8.0, "rMaxM": 1.0}
                     for i, s in enumerate(species)]
            write_json(self.root / "content/stages/sebring/vegetation.json", {"schemaVersion": 1, "trees": trees})
            result = subprocess.run([sys.executable, "-I", TOOL, "--root", str(self.root), "--stage", "sebring"],
                                    capture_output=True, text=True, encoding="utf-8", errors="replace")
            return result.returncode, result.stdout + result.stderr

        code, output = run(["live_oak", "slash_pine", "scrub"])
        self.assertEqual(code, 0, output)
        self.assertIn("OK sebring 3 arbres", output)
        code, output = run(["live_oak", "washingtonia", "washingtonia"])  # palmier connu mais interdit a Sebring
        self.assertEqual(code, 1, output)
        self.assertIn("sebring : washingtonia : 2", output)


if __name__ == "__main__":
    unittest.main()
