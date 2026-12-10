"""Pilot data checks, including invalid overrides and the fallback to the original obstacle."""
import copy
from pathlib import Path
import sys
import unittest

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_physics_pilot as pilot


class SebringPilot(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.directory = HERE.parents[2] / "content/stages/sebring"
        cls.config = pilot.read(HERE / "lots/sebring_physics.json")
        cls.data = pilot.detect(cls.directory)
        cls.panel = next(r for r in cls.config["corrections"] if r["id"] == "sebring-board-590")

    def apply(self, rules, profiles=None):
        return pilot.apply_corrections(self.directory, rules, profiles or self.config["profiles"], *self.data)

    def test_pilot(self):
        rows, issues = self.apply(self.config["corrections"])
        self.assertEqual(issues, [])
        self.assertEqual(len(rows), 4)
        self.assertEqual(set(r["family"] for r in rows), {"rigid", "mobile", "tireBarrier"})
        tire = next(r for r in rows if r["family"] == "tireBarrier")
        self.assertEqual(tire["replaceObstacles"], [242])
        self.assertLess(tire["strokeMeters"], 2 * tire["halfSizeMeters"]["x"])
        self.assertEqual({v["node"] for v in tire["visuals"] if v["mode"] == "clip"}, {69, 417})

    def test_persistent_author_decision(self):
        rules = [{"op": "add", "target": "my-board", "source": "dressing:41"},
                 {"op": "reclassify", "target": "my-board", "family": "mobile"},
                 dict(self.panel, target="my-board", id="custom-board")]
        before = copy.deepcopy(rules)
        first = self.apply(rules)
        self.assertEqual((len(first[0]), first[1]), (1, []))
        self.assertEqual(first[0][0]["id"], "custom-board")
        self.assertEqual(self.apply(rules), first)
        self.assertEqual(rules, before)
        self.assertEqual(self.apply(rules + [{"op": "exclude", "target": "my-board"}]), ([], []))

    def test_invalid_falls_back(self):
        profiles = copy.deepcopy(self.config["profiles"])
        profiles["braking-board"]["breakForceN"] = 0
        cases = [([dict(self.panel, signature="obsolete")], None), ([self.panel, self.panel], None),
                 ([self.panel, dict(self.panel, id="other-board")], None), ([self.panel], profiles),
                 ([dict(self.panel, profile="unknown")], None),
                 ([{"op": "reclassify", "target": "dressing:41", "family": "rigid"}, self.panel], None)]
        for rules, config in cases:
            with self.subTest(rules=rules):
                active, issues = self.apply(rules, config)
                self.assertEqual(active, [])
                self.assertTrue(issues)


if __name__ == "__main__":
    unittest.main()
