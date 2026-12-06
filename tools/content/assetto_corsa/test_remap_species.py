"""Tests de remap_species.py (plan 67, contrat-lieux.md) sur des arbres synthetiques.

Lancer : python -I tools/content/assetto_corsa/test_remap_species.py
"""
import copy
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import remap_species  # noqa: E402  (module a ecrire au prompt 12)

SEED = 67
TYPE_HEIGHT = {"live_oak": 14.6, "washingtonia": 17.0, "sabal": 8.7, "canary_palm": 13.0, "ficus": 14.0,
               "jacaranda": 12.0, "eucalyptus": 22.0}
LONG_BEACH = [
    {"from": ["washingtonia"], "maxHeightM": 14, "to": [["canary_palm", 0.5], ["washingtonia", 0.5]]},
    {"from": ["sabal"], "to": [["canary_palm", 1]]},
    {"from": ["laurel_oak"], "to": [["ficus", 0.4], ["eucalyptus", 0.25], ["jacaranda", 0.2], ["live_oak", 0.15]]},
    {"from": ["slender_oak"], "to": [["jacaranda", 0.5], ["ficus", 0.5]]},
    {"from": ["saw_palmetto"], "to": [["scrub", 1]]},
]
WEIGHTS = {"ficus": 0.4, "eucalyptus": 0.25, "jacaranda": 0.2, "live_oak": 0.15}
FIXED = ("x", "y", "z", "yawDeg", "rMaxM")


def laurel_oaks(n=1000):
    return [{"species": "laurel_oak", "variant": i % 3, "x": float(i), "y": 0.5 + i * 0.001, "z": -2.0 * i,
             "yawDeg": float(i % 360), "heightM": 6.0 + (i % 17), "rMaxM": 1.0 + (i % 5)} for i in range(n)]


class TestRemapSpecies(unittest.TestCase):
    def setUp(self):
        self.trees = laurel_oaks()
        self.result = remap_species.remap_trees(copy.deepcopy(self.trees), LONG_BEACH, SEED)

    def test_proportions(self):
        for species, weight in WEIGHTS.items():
            share = sum(t["species"] == species for t in self.result) / len(self.result)
            self.assertAlmostEqual(share, weight, delta=0.04, msg=species)
        self.assertEqual({t["species"] for t in self.result}, set(WEIGHTS))

    def test_geometry_unchanged(self):
        self.assertEqual(len(self.result), len(self.trees))
        for before, after in zip(self.trees, self.result):
            for key in FIXED:
                self.assertEqual(before[key], after[key], key)

    def test_height_range(self):
        for before, after in zip(self.trees, self.result):
            ref = TYPE_HEIGHT[after["species"]]
            self.assertGreaterEqual(after["heightM"], 0.6 * ref - 1e-9)
            self.assertLessEqual(after["heightM"], 1.25 * ref + 1e-9)

    def test_idempotent(self):
        again = remap_species.remap_trees(copy.deepcopy(self.result), LONG_BEACH, SEED)
        self.assertEqual(again, self.result)

    def test_deterministic(self):
        other = remap_species.remap_trees(copy.deepcopy(self.trees), LONG_BEACH, SEED)
        self.assertEqual(other, self.result)

    def test_max_height_respected(self):
        tall = {"species": "washingtonia", "variant": 1, "x": 3.0, "y": 0.0, "z": -4.0, "yawDeg": 10.0,
                "heightM": 16.0, "rMaxM": 2.0}
        out = remap_species.remap_trees([copy.deepcopy(tall)], LONG_BEACH, SEED)
        self.assertEqual(out, [tall])

    def test_no_rule_unchanged(self):
        tree = {"species": "scrub", "variant": 0, "x": 1.0, "y": 0.0, "z": 2.0, "yawDeg": 0.0, "heightM": 3.0, "rMaxM": 1.0}
        self.assertEqual(remap_species.remap_trees([copy.deepcopy(tree)], LONG_BEACH, SEED), [tree])

    def test_five_variants_for_emilia_species(self):
        trees = [{"species": "live_oak", "variant": 0, "x": float(i), "y": 0.0, "z": 0.0, "yawDeg": 0.0,
                  "heightM": 15.0, "rMaxM": 3.0} for i in range(400)]
        rules = [{"from": ["live_oak"], "to": [["plane_tree", 1]]}]
        out = remap_species.remap_trees(trees, rules, SEED)
        self.assertEqual({t["variant"] for t in out}, {0, 1, 2, 3, 4})
        self.assertEqual({t["species"] for t in out}, {"plane_tree"})


if __name__ == "__main__":
    unittest.main()
