"""Pilot data checks, including invalid overrides and the fallback to the original obstacle."""
import copy
from pathlib import Path
import sys
import unittest

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_physics_pilot as pilot
import pilot_inventory as inventory


class SebringPilot(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.directory = HERE.parents[2] / "content/stages/sebring"
        cls.config = pilot.read(HERE / "lots/sebring_physics.json")
        cls.data = pilot.detect(cls.directory)
        cls.panel = next(r for r in cls.config["corrections"] if r["id"] == "sebring-board-590")

    def apply(self, rules, profiles=None, families=None):
        return pilot.apply_corrections(self.directory, rules, profiles or self.config["profiles"], *self.data, families)

    def test_classes_and_size_rule(self):
        box = lambda hx, hy, hz, z=0: (np.array([-hx, -hy, z]), np.array([hx, hy, z + 2 * hz]))
        self.assertEqual([inventory.mobile_class(n) for n in ("cone_022", "brake_board_100", "sign_stop", "armco_rail", "tyre_sign")],
                         ["plot", "brake", "sign", None, None])
        self.assertTrue(inventory.size_verdict("plot", *box(.2, .2, .3), 0))
        self.assertFalse(inventory.size_verdict("plot", *box(.5, .2, .3), 0))
        self.assertTrue(inventory.size_verdict("brake", *box(5, 5, 5), 0))
        self.assertTrue(inventory.size_verdict("sign", *box(.05, .6, .5), 0))
        self.assertFalse(inventory.size_verdict("sign", *box(.5, .6, .5), 0))
        self.assertFalse(inventory.size_verdict("sign", *box(.05, 1.5, .5), 0))
        self.assertFalse(inventory.size_verdict("sign", *box(.05, .6, 1), 0))
        self.assertFalse(inventory.size_verdict("sign", *box(.05, .6, .5, z=.5), 0))
        self.assertFalse(inventory.size_verdict("sign", *box(.05, .6, .5), 0, blocked=True))

    def test_sign_panel_profile(self):
        profiles = self.config["profiles"]
        pilot.validate_profile(profiles["sign-panel"])
        brake = profiles["braking-board"]
        sign = profiles["sign-panel"]
        self.assertEqual(sign["massKg"], 12)
        self.assertEqual(sign["breakForceN"], 1.5 * brake["breakForceN"])
        self.assertEqual(len(sign["pieces"]), 2)
        self.assertEqual([p["offsetMeters"][2] for p in sign["pieces"]], [.4, -.4])

    def test_automatic_links_and_mobile_only(self):
        rules, report = pilot.auto_rules(self.directory, self.config["corrections"], self.config["profiles"], *self.data[:3])
        links = [r for r in rules if r["op"] == "link"]
        self.assertTrue(all(r["id"].startswith("sebring-") for r in links))
        for kind in ("plot", "sign"):
            self.assertGreater(report[kind]["retenus"], 0)
            self.assertGreater(report[kind]["rejetesTaille"], 0)
        everything = [r for r in rules if r["op"] == "reclassify"] + self.config["corrections"] + links
        active, issues = self.apply(everything)
        self.assertEqual(issues, [])
        self.assertEqual(len(active), 4 + len(links))
        manual = self.apply(self.config["corrections"])[0]
        self.assertTrue(all(o in active for o in manual))
        only, issues = self.apply(everything, families={"mobile"})
        self.assertEqual(issues, [])
        self.assertEqual({o["family"] for o in only}, {"mobile"})
        self.assertEqual(len(only), len(active) - 2)

    def test_pilot(self):
        rows, issues = self.apply(self.config["corrections"])
        self.assertEqual(issues, [])
        self.assertEqual(len(rows), 4)
        self.assertEqual(set(r["family"] for r in rows), {"rigid", "mobile", "tireBarrier"})
        tire = next(r for r in rows if r["family"] == "tireBarrier")
        self.assertEqual(tire["replaceObstacles"], [242])
        self.assertLess(tire["strokeMeters"], 2 * tire["halfSizeMeters"]["x"])
        self.assertEqual({v["node"] for v in tire["visuals"] if v["mode"] == "clip"}, {69, 417})

    def test_auto_link_tire_valid(self):
        key = "segment:242:0"
        rules = [r for r in self.config["corrections"] if r["target"] != key]
        links, manual, rejected = pilot.auto_tire_rules(self.directory, rules, self.config["profiles"], *self.data)
        mine = [r for r in links if r["target"] == key]
        self.assertEqual(len(mine), 1)
        self.assertEqual(mine[0]["id"], "sebring-tires-242")
        active, issues = self.apply(rules + links)
        self.assertEqual(issues, [])
        self.assertIn(242, [i for o in active for i in o["replaceObstacles"]])
        profile = dict(self.config["profiles"]["tire-row"], unloadEnergyFraction=.3)
        pilot.validate_profile(profile)
        with self.assertRaises(ValueError):
            pilot.validate_profile(dict(profile, unloadEnergyFraction=.6))

    def test_auto_link_tire_rejected_counted(self):
        boxes, meshes, placements, segments = self.data
        key = "segment:242:0"
        bad = {key: dict(segments[key], coversBox=False)}
        rules = [r for r in self.config["corrections"] if r["target"] != key]
        links, _, rejected = pilot.auto_tire_rules(self.directory, rules, self.config["profiles"], boxes, meshes, placements, bad)
        self.assertFalse([r for r in links if r["target"] == key])
        self.assertEqual(rejected["rangée de pneus incomplète le long du solide"], 1)

    def test_auto_link_tire_outside_front_layer_rejected(self):
        boxes, meshes, placements, segments = self.data
        key = "segment:242:0"
        bad = {key: dict(segments[key], strokeMeters=.16)}
        rules = [r for r in self.config["corrections"] if r["target"] != key]
        links, _, rejected = pilot.auto_tire_rules(self.directory, rules, self.config["profiles"], boxes, meshes, placements, bad)
        self.assertFalse([r for r in links if r["target"] == key])
        self.assertEqual(rejected["collision source hors couche avant butée"], 1)

    def test_auto_link_tire_recessed_face_snapped(self):
        boxes, meshes, placements, segments = self.data
        segment = dict(segments["segment:242:0"])
        n, _, thickness, _ = boxes.face(242)
        base = boxes.centers[242]
        face = pilot.array(segment["positionMeters"])
        entries = [e for e in meshes.values() if e[0]["family"] == "tireBarrier" and e[0]["source"]["node"] in (69, 417)]
        recessed = dict(segment, positionMeters=pilot.vec(face - ((face - base) @ n - thickness + .04) * n))
        geom = pilot.tire(recessed, entries, boxes, placements)[0]
        self.assertAlmostEqual(float((pilot.array(geom["positionMeters"]) - base) @ n), float(thickness), places=5)
        far = dict(segment, positionMeters=pilot.vec(face - ((face - base) @ n - thickness + .08) * n))
        with self.assertRaises(ValueError):
            pilot.tire(far, entries, boxes, placements)

    def test_only_clips_may_share_triangles(self):
        self.assertEqual(pilot.shared_claims([("t", True), ("t", True)]), set())
        self.assertEqual(pilot.shared_claims([("t", True), ("t", False)]), {"t"})
        self.assertEqual(pilot.shared_claims([("p", False), ("p", False)]), {"p"})

    def test_shared_placed_tire_animated_once(self):
        def barrier(name, indices):
            return {"id": name, "family": "tireBarrier", "visuals": [{"file": "trackside.json", "mode": "replace", "indices": indices}]}
        objects = [barrier("b", [[2, 3]]), barrier("a", [[0, 3]]), barrier("c", [[1, 2]])]
        pilot.trim_shared_tires(objects)
        self.assertEqual([o["visuals"] and o["visuals"][0]["indices"] for o in objects], [[[3, 2]], [[0, 3]], []])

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
