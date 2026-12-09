import sys
from pathlib import Path

import casadi as ca
import numpy as np
import pytest
from scipy.optimize import brentq

sys.path.insert(0, str(Path(__file__).resolve().parent))
import identify as idf  # noqa: E402
import model as M  # noqa: E402

P = {"mu0": 1.9, "pD": -0.1, "B": 12.0, "C": 1.6, "E": 0.4}
FZ0 = 5000.0
GEO = {"massKg": 1300.0, "frontWeightFraction": 0.42, "cogHeightMeters": 0.44,
       "wheelbaseMeters": 2.5, "rollStiffnessFrontFraction": 0.6}
AERO = {"cdFront": 0.5, "cdRear": 0.6, "cDrag": 0.62}


def test_magic_formula_peak():
    a = ca.SX.sym("a")
    fz = 6000.0
    fy = M.magic(a, fz, P, FZ0)
    dfy = ca.Function("d", [a], [ca.gradient(fy, a)])
    f = ca.Function("f", [a], [fy])
    # pic : le sinus vaut 1, donc Fy = mu(Fz) * Fz
    y_star = np.tan(np.pi / (2 * P["C"]))
    # B*a - E*(B*a - atan(B*a)) = y_star
    x = brentq(lambda x: x - P["E"] * (x - np.arctan(x)) - y_star, 0.01, 50.0)
    a_star = x / P["B"]
    assert abs(float(dfy(a_star))) < 1e-3 * float(f(a_star)) / a_star
    assert float(f(a_star)) == pytest.approx(M.mu_of_load(fz, P, FZ0) * fz, rel=1e-9)
    assert float(dfy(0.5 * a_star)) > 0 > float(dfy(2.0 * a_star))


def test_fit_recovers_synthetic_parameters():
    rng = np.random.default_rng(1)
    alpha = np.linspace(0.0, 0.25, 800)
    fz = rng.uniform(3500, 6500, alpha.size)
    f = idf.magic_np(alpha, fz, [P[k] for k in idf.PARAM_NAMES], FZ0)
    th, rms = idf.fit_magic(alpha, f, fz, FZ0)
    for k, v in zip(idf.PARAM_NAMES, th):
        assert v == pytest.approx(P[k], rel=0.01), k
    assert rms < 1e-3


def test_loads_sum_with_downforce():
    v, slope = 40.0, 0.05
    fn = ca.SX.sym("v")
    loads = M.wheel_loads(fn, 0.0, 0.0, slope, 0.0, GEO, AERO)
    f = ca.Function("l", [fn], [sum(loads)])
    dff, dfr, _ = M.downforce(v, AERO)
    assert float(f(v)) == pytest.approx(GEO["massKg"] * M.G * np.cos(slope) + dff + dfr, rel=1e-12)
    # transferts : somme conservee
    tot = sum(M.wheel_loads(v, 6.0, 1500.0, slope, 0.02, GEO, AERO))
    ref = sum(M.wheel_loads(v, 0.0, 0.0, slope, 0.02, GEO, AERO))
    assert float(tot) == pytest.approx(float(ref), rel=1e-12)


def test_ellipse_and_envelope():
    assert float(M.ellipse(0.0, 1.9 * 5000, 5000, 1.8, 1.9)) == pytest.approx(1.0)
    mdl = {"power": {"speedStepMps": 2, "driveForceN": [10.0, 8.0, 6.0], "brakeForceN": [1.0, 2.0, 3.0]}}
    assert float(M.max_drive_force(3.0, mdl)) == pytest.approx(7.0)
    assert float(M.max_brake_force(100.0, mdl)) == pytest.approx(3.0)


def test_thermal_grip_normalisation():
    """Des efforts mesures a temperature variable (facteur de grip du solveur) donnent, une fois ramenes a la gomme de
    reference (`gripFactor`), les memes parametres que des efforts a temperature constante."""
    alpha = np.linspace(0.0, 0.2, 300)
    fz = np.full(alpha.size, 5000.0)
    grip = np.linspace(1.0, 0.7, alpha.size)  # la rampe echauffe les pneus
    f = idf.magic_np(alpha, fz, [P[k] for k in idf.PARAM_NAMES], FZ0)
    samples = [{"slipRatio": a, "longitudinalForceN": 2.0 * x * g, "normalLoadN": 2.0 * z, "gripFactor": g}
               for a, x, z, g in zip(alpha, f, fz, grip)]
    arr = idf._arr(samples, "slipRatio", "longitudinalForceN")
    th, rms = idf.fit_magic(arr[:, 0], arr[:, 1] / 2.0, arr[:, 2] / 2.0, FZ0)
    assert rms < 1e-3
    assert th[0] == pytest.approx(P["mu0"], rel=0.01)
    raw = np.array([[s["slipRatio"], s["longitudinalForceN"], s["normalLoadN"]] for s in samples])
    _, rms_raw = idf.fit_magic(raw[:, 0], raw[:, 1] / 2.0, raw[:, 2] / 2.0, FZ0)
    assert rms_raw > 5 * rms
