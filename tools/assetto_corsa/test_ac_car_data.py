"""Tests de ac_car_data.py (cas chiffres des contrats repere et physique, tolerance 1e-3).

Lancer : python -I -m unittest tools/assetto_corsa/test_ac_car_data.py
"""
import json
import math
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
import ac_car_data as acd  # noqa: E402

MOD = os.path.join(ROOT, "ac_cars", "bny_porsche_992_gt3_cup")
REF = os.path.join(ROOT, "src", "RacingGame.Client", "vehicles", "2024_porsche_992_gt3_r", "vehicle.json")
OVR = os.path.join(HERE, "overrides", "porsche_992_gt3_cup.json")
TOL = 1e-3


@unittest.skipUnless(os.path.isdir(MOD) and os.path.isfile(REF), "mod AC ou reference absents")
class ConvertTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with open(OVR, encoding="utf-8") as f:
            overrides = json.load(f)
        cls.fragment, cls.report = acd.convert(MOD, REF, overrides)
        cls.p = cls.fragment["physics"]
        cls.mc = {c["name"]: c for c in cls.p["massComponents"]}

    def near(self, a, b, tol=TOL):
        self.assertAlmostEqual(a, b, delta=tol)

    def test_cg_and_height(self):
        self.near(self.mc["chassis"]["positionMeters"][0], 2.459 / 2 - 1.4656, 2e-3)
        self.near(self.mc["chassis"]["positionMeters"][2], 0.4135)
        self.near(self.mc["chassis"]["massKg"], 1260)

    def test_inertia(self):
        for got, want in zip(self.mc["chassis"]["inertiaKgM2"], (430.5, 1487.9, 1664.3)):
            self.near(got, want, 0.06)

    def test_dist_to_axles(self):
        wb = 2.459
        self.near((1 - 0.404) * wb, 1.4656)
        self.near(0.404 * wb, 0.9934)

    def test_torque_peak(self):
        curve = self.p["engine"]["torqueCurve"]
        peak = max(curve, key=lambda pt: pt[1])
        self.assertEqual(peak[0], 6250)
        self.near(peak[1], 470, 0.5)
        self.assertEqual(curve[0][0], 1900)
        self.assertEqual(curve[-1][0], 8750)

    def test_steering_angle(self):
        self.near(self.p["maximumRoadWheelAngleRadians"], 0.2844)
        self.near(self.p["suspension"]["front"]["kinematics"]["rackTravelLimitMeters"], 0.0322)
        self.near(self.p["suspension"]["front"]["kinematics"]["rackTravelPerSteeringRadian"], 0.00838)

    def test_brakes(self):
        self.near(self.p["frontBrakeTorqueNm"], 2432)
        self.near(self.p["rearBrakeTorqueNm"], 1368)

    def test_gearbox_and_engine(self):
        self.near(self.p["gearbox"]["finalDriveRatio"], 3.7375)
        self.near(self.p["engine"]["displacementLiters"], 3.996)
        self.assertEqual(self.p["gearbox"]["shiftDynamics"]["kind"], "dog")

    def test_no_driver_aids(self):
        self.assertNotIn("driverAids", self.p)
        self.assertNotIn("abs", self.p.get("cockpit", {}))
        self.assertNotIn("tractionControl", self.p.get("cockpit", {}))

    def test_upper_inner(self):
        # Pivot avant (WBCAR_TOP_FRONT x = 0,347) : 0,836 - 0,347 ; le pivot arriere (0,339) donne 0,4965.
        pivots = self.p["suspension"]["front"]["kinematics"]["upperInner"]
        self.near(pivots[0][1], 0.489, 2e-3)
        self.near(pivots[1][1], 0.4965, 1e-3)

    def test_signs(self):
        eyes = (0.3229, 0.9327, -0.2467)
        self.near(acd.ac_to_physics(eyes, 0.4135)[1], 0.323, 1e-3)
        self.near(acd.ac_to_glb(eyes)[0], -0.323, 1e-3)
        self.near(self.mc["driver"]["positionMeters"][1], 0.323, 1e-3)
        fuel = acd.ac_to_physics((0, -0.07, 1.55), 0.4135)
        self.near(fuel[0], 1.55)
        self.assertGreater(self.mc["fuel"]["positionMeters"][0], 1.0)

    def test_springs_marked_fallback(self):
        rows = {r[0]: r[3] for r in self.report.rows}
        self.assertEqual(rows["ressort avant"], "repli")
        self.assertEqual(rows["ressort arrière"], "repli")
        for axle in ("front", "rear"):
            k = self.p["suspension"][axle]["springRateNPerMeter"]
            self.assertTrue(acd.SPRING_RANGE[0] <= k <= acd.SPRING_RANGE[1])

    def test_aero_targets(self):
        t = self.fragment["aeroTargets"]
        self.assertGreater(t["claRear"], t["claFront"])
        self.assertGreater(t["cdaBody"], 0)


class LutTests(unittest.TestCase):
    def test_lut_interp_and_clamp(self):
        pts = [(0, 0), (10, 10)]
        self.near = self.assertAlmostEqual
        self.assertAlmostEqual(acd.lut_eval(pts, 5), 5)
        self.assertEqual(acd.lut_eval(pts, -3), 0)
        self.assertEqual(acd.lut_eval(pts, 30), 10)

    def test_inline_lut(self):
        self.assertEqual(acd.parse_inline_lut("(|0=0.8|150=0.98|)"), [(0.0, 0.8), (150.0, 0.98)])


if __name__ == "__main__":
    unittest.main()
