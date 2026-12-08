"""Tests du générateur de LUT (contrat-lut.md) : python -I tools/look/test_build_luts.py"""
import json
import os
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_luts  # noqa: E402

DEFINITION = os.path.join(os.path.dirname(os.path.dirname(HERE)), "content", "look", "grading.json")


def diffusion():
    with open(DEFINITION, encoding="utf-8") as f:
        return json.load(f)["luts"]["diffusion"]


class BuildLutsTest(unittest.TestCase):
    def assert_close(self, a, b, tol=1e-3):
        for x, y in zip(a, b):
            self.assertAlmostEqual(x, y, delta=tol)

    def test_reference_cases(self):
        p = diffusion()
        self.assert_close(build_luts.grade((0.5, 0.5, 0.5), p), (0.505, 0.508, 0.502))
        self.assert_close(build_luts.grade((0, 0, 0), p), (0, 0, 0))
        self.assert_close(build_luts.grade((1, 1, 1), p), (1, 1, 1))

    def test_identity_read_back(self):
        with tempfile.TemporaryDirectory() as d:
            build_luts.build(DEFINITION, d, with_identity=True)
            with open(os.path.join(d, "identity.png"), "rb") as f:
                w, h, rows = build_luts.read_png_rows(f.read())
        self.assertEqual((w, h), (256, 16))
        for g in range(16):
            for b in range(16):
                for r in range(16):
                    px = rows[g][(16 * b + r) * 3:(16 * b + r) * 3 + 3]
                    expected = [round(v / 15 * 255) for v in (r, g, b)]
                    for got, want in zip(px, expected):
                        self.assertLessEqual(abs(got - want), 1)

    def test_versioned_pngs_match_definition(self):
        with tempfile.TemporaryDirectory() as d:
            build_luts.build(DEFINITION, d)
            luts = os.path.join(os.path.dirname(DEFINITION), "luts")
            for name in ("diffusion", "film"):
                with open(os.path.join(d, name + ".png"), "rb") as a, open(os.path.join(luts, name + ".png"), "rb") as b:
                    self.assertEqual(a.read(), b.read(), name + ".png périmé : relancer build_luts.py")


if __name__ == "__main__":
    unittest.main()
