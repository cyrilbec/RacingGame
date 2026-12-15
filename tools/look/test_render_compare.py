"""Tests de l'outil de comparaison (contrat-outil.md) : python -I tools/look/test_render_compare.py"""
import contextlib
import io
import json
import os
import sys
import tempfile
import unittest

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import render_compare as rc  # noqa: E402


def solid(color, size=(40, 40)):
    return np.full((size[1], size[0], 3), color, dtype=np.uint8)


def save(path, arr):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(arr).save(path)


def f01(arr):
    return arr.astype(np.float64) / 255.0


def run(argv):
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf):
        code = rc.main(argv)
    return code, buf.getvalue()


class RenderCompareTest(unittest.TestCase):
    def near(self, a, b, tol=1e-4):
        self.assertAlmostEqual(a, b, delta=tol)

    def test_uniform_grey(self):
        a = f01(solid((128, 128, 128)))
        s = rc.image_stats(a)
        for k in ("moy", "p2", "p50", "p98"):
            self.near(s[k], 0.50196)
        self.assertEqual((s["noir"], s["brule"]), (0, 0))
        self.near(rc.albedo(rc.zone_color(a, [0, 0, 1, 1])), 0.21586)

    def test_half_black_white(self):
        arr = solid((0, 0, 0))
        arr[:, 20:] = 255
        s = rc.image_stats(f01(arr))
        self.near(s["moy"], 0.5)
        self.near(s["noir"], 50)
        self.near(s["brule"], 50)

    def test_zone_values_and_median(self):
        arr = solid((51, 102, 26))
        a = f01(arr)
        c = rc.zone_color(a, [0, 0, 1, 1])
        v = rc.color_values(c)
        self.near(v["luma"], 0.33596)
        self.near(v["saturation"], 0.74510)
        self.near(v["hue"], 100.26, 1e-2)
        self.near(rc.albedo(c), 0.10281)
        arr[:8, :] = 255  # 20 % de pixels blancs
        c2 = rc.zone_color(f01(arr), [0, 0, 1, 1])
        self.assertEqual(c, c2)

    def test_hue_diff(self):
        self.near(rc.hue_diff(350, 10), -20)
        self.near(rc.hue_diff(10, 350), 20)

    def make_cfg(self, d, with_herbe=True):
        zones = [{"family": "herbe", "rect": [0, 0, 1, 1]}] if with_herbe else []
        cfg = {"version": 1, "photosRoot": os.path.join(d, "photos"),
               "thresholds": {"luma": 0.05, "saturation": 0.08, "hueDeg": 15, "percentile": 0.04,
                              "blackPct": 0.5, "burnedPct": 0.5},
               "albedoRanges": {"herbe": [0.08, 0.25]},
               "circuits": {"c1": {"photos": [{"file": "utilisateur_c1_01.png", "zones": zones}],
                                   "views": [{"name": "v1", "zones": [{"family": "herbe", "rect": [0, 0, 1, 1]}]}]}}}
        path = os.path.join(d, "ref.json")
        with open(path, "w", encoding="utf-8") as f:
            json.dump(cfg, f)
        save(os.path.join(d, "photos", "c1", "rendu", "utilisateur_c1_01.png"), solid((51, 102, 26)))
        return path

    def compare(self, d, cfgpath, color):
        save(os.path.join(d, "cap", "c1-sec-v1.png"), solid(color))
        return run(["--config", cfgpath, "compare", "--client", "unreal", "--tag", "t", "--state", "sec",
                    "--captures", os.path.join(d, "cap")])

    def test_compare_ok_and_echec(self):
        with tempfile.TemporaryDirectory() as d:
            cfg = self.make_cfg(d)
            self.assertEqual(run(["--config", cfg, "targets", "--circuit", "c1", "--write"])[0], 1)  # asphalte manque
            code, out = self.compare(d, cfg, (51, 102, 26))
            self.assertEqual(code, 0, out)
            self.assertIn("RESULTAT c1 unreal : OK", out)
            code, out = self.compare(d, cfg, (77, 128, 51))
            self.assertEqual(code, 1)
            line = next(x for x in out.splitlines() if x.startswith("herbe luma"))
            self.assertIn("mesure=0.43764", line)
            self.assertIn("ecart=+0.10168", line)
            self.assertTrue(line.endswith("ECHEC"))

    def test_compare_missing_capture(self):
        with tempfile.TemporaryDirectory() as d:
            cfg = self.make_cfg(d)
            code, _ = run(["--config", cfg, "compare", "--client", "unreal", "--tag", "t",
                           "--captures", os.path.join(d, "vide")])
            self.assertEqual(code, 2)

    def test_targets_manque(self):
        with tempfile.TemporaryDirectory() as d:
            cfg = self.make_cfg(d, with_herbe=False)
            code, out = run(["--config", cfg, "targets"])
            self.assertEqual(code, 1)
            self.assertIn("MANQUE c1 herbe", out)

    def test_json_manque_daytona_feuillage(self):
        code, out = run(["targets"])
        self.assertEqual(code, 1)
        self.assertEqual([x for x in out.splitlines() if x.startswith("MANQUE")], ["MANQUE daytona feuillage"])


if __name__ == "__main__":
    unittest.main()
