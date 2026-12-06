"""Réglages facultatifs de build_patches.py : sans fichier, les valeurs de Sebring ; Road Atlanta lit les siens."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_patches as bp  # noqa: E402


class PatchConfigTests(unittest.TestCase):
    def test_sebring_has_no_config(self):
        self.assertEqual(bp.load_config("sebring"), {})

    def test_road_atlanta_config(self):
        config = bp.load_config("road_atlanta")
        self.assertEqual(config["pitMaterial"], "RATL_CONC_PITS")
        self.assertIn("ac_ml_4", config["roadMaterials"])
        self.assertTrue(all(len(s) == 2 and s[0] < s[1] for s in config["pitStations"]))

    def test_daytona_config(self):
        config = bp.load_config("daytona")
        self.assertEqual(config["pitMaterial"], "road_dayt_concrete_001_diff")
        self.assertTrue(all(len(s) == 2 and s[0] < s[1] for s in config["pitStations"]))

    def test_defaults_unchanged(self):
        self.assertEqual((bp.PIT_MATERIAL, bp.PIT_STATIONS, bp.PATCH_EVERY, bp.STAIN_COUNT, bp.MAX_FLATNESS),
                         ("ac_ml_28", ((0.0, 650.0), (5450.0, 5850.0)), 22.0, 90, 0.02))


if __name__ == "__main__":
    unittest.main()
