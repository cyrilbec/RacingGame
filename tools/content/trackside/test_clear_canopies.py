import unittest

import numpy as np

import clear_canopies as cc

MODELS = {("washingtonia", 0): (16.0, 3.0), ("washingtonia", 1): (16.0, 3.0), ("washingtonia", 2): (16.0, 3.0), ("ficus", 0): (14.0, 10.0)}


def wall(x, y):
    """Mur ISO le long de x = cte (axe long selon y), 40 m."""
    return {"center": {"x": x, "y": y}, "right": {"x": 1.0, "y": 0.0}, "front": {"x": 0.0, "y": 1.0},
            "halfSize": {"x": 0.1, "y": 0.5, "z": 20.0}}


def tree(species, iso_x, r_max=20.0):
    return {"species": species, "variant": 0, "x": 0.0, "y": 0.0, "z": -iso_x, "yawDeg": 0.0, "heightM": 14.0, "rMaxM": r_max}


class ClearCanopiesTest(unittest.TestCase):
    def check(self, trees, walls):
        out, report = cc.clear(trees, MODELS, walls)
        for t in out:
            if t is not None:
                radius = MODELS[(t["species"], t["variant"])][1] * cc.scale_of(t, MODELS)
                self.assertLessEqual(radius, walls.nearest(np.array([-t["z"], -t["x"]]))[0])
        return out, report

    def test_far_tree_untouched(self):
        trees = [tree("washingtonia", 10.0)]
        self.assertIs(self.check(trees, cc.Walls([wall(0.0, 0.0)]))[0][0], trees[0])

    def test_moves_back_without_shrinking(self):
        out, report = self.check([tree("washingtonia", 1.0)], cc.Walls([wall(0.0, 0.0)]))
        self.assertEqual((report["moved"], report["shrunk"]), (1, 0))
        self.assertGreater(-out[0]["z"], 2.6)

    def test_broadleaf_in_narrow_gap_becomes_palm(self):
        out, report = self.check([tree("ficus", 1.0)], cc.Walls([wall(0.0, 0.0), wall(4.0, 0.0)]))
        self.assertEqual((out[0]["species"], report["replaced"]), ("washingtonia", 1))
        self.assertLess(-out[0]["z"], 4.0)  # jamais à travers le mur arrière

    def test_no_room_removes(self):
        self.assertEqual(self.check([tree("washingtonia", 0.3)], cc.Walls([wall(0.0, 0.0), wall(0.6, 0.0)]))[0], [None])

    def test_rewrite_changes_only_touched_lines(self):
        old = [{"species": "washingtonia", "variant": 0, "x": 1.0, "y": 0.0, "z": 2.0, "rMaxM": 3.0}] * 2
        text = '{"trees": [\r\n' + ",\r\n".join(
            '{"species": "washingtonia", "variant": 0, "x": 1.0, "y": 0.0, "z": 2.0, "rMaxM": 3.0}' for _ in old) + '\r\n]}'
        self.assertEqual(cc.rewrite(text, old, list(old)), text)
        out = cc.rewrite(text, old, [dict(old[0], x=5.5), None])
        self.assertIn('"x": 5.5', out)
        self.assertEqual(out.count('"species"'), 1)
        self.assertNotIn(",\r\n]", out)


if __name__ == "__main__":
    unittest.main()
