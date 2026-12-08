"""Identification du modele depuis ident.json + vehicle.json -> model.json."""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from scipy.optimize import least_squares

from model import G

PARAM_NAMES = ("mu0", "pD", "B", "C", "E")
LOWER = np.array([0.3, -0.8, 1.0, 1.0, -3.0])
UPPER = np.array([4.0, 0.3, 80.0, 3.0, 1.0])


def magic_np(x, fz, theta, fz0):
    mu0, pd, b, c, e = theta
    mu = mu0 * (1.0 + pd * (fz - fz0) / fz0)
    bx = b * x
    return mu * fz * np.sin(c * np.arctan(bx - e * (bx - np.arctan(bx))))


def _thin(x, f, fz, bins=40, per_bin=8):
    """Echantillon uniforme en |glissement| (les rampes lentes sur-representent le lineaire)."""
    ax = np.abs(x)
    edges = np.linspace(0.0, ax.max() + 1e-12, bins + 1)
    keep = []
    for i in range(bins):
        idx = np.where((ax >= edges[i]) & (ax < edges[i + 1]))[0]
        if len(idx):
            keep.extend(idx[np.linspace(0, len(idx) - 1, min(per_bin, len(idx))).astype(int)])
    keep = np.array(sorted(set(keep)))
    return x[keep], f[keep], fz[keep]


def fit_magic(x, f, fz, fz0):
    """Ajustement par moindres carres multi-departs. x, f, fz par roue (moitie de l'essieu)."""
    xs, fs, zs = _thin(x, f, fz)
    scale = max(np.sqrt(np.mean(fs**2)), 1.0)
    peak_mu = np.max(np.abs(f) / fz)
    best = None
    for b0 in (5.0, 10.0, 20.0, 40.0):
        for c0 in (1.3, 1.7, 2.2):
            for e0 in (-1.0, 0.0, 0.7):
                th0 = np.clip([peak_mu, -0.1, b0, c0, e0], LOWER + 1e-6, UPPER - 1e-6)
                r = least_squares(
                    lambda th: (magic_np(xs, zs, th, fz0) - fs) / scale,
                    th0, bounds=(LOWER, UPPER), x_scale=[1, 0.1, 5, 0.5, 0.5],
                )
                if best is None or r.cost < best.cost:
                    best = r
    th = best.x
    pred = magic_np(x, fz, th, fz0)
    rms = float(np.sqrt(np.mean((pred - f) ** 2)) / np.sqrt(np.mean(f**2)))
    return th, rms


def _arr(samples, k1, k2):
    return np.array([[s[k1], s[k2], s["normalLoadN"]] for s in samples], float)


def identify_tires(ident, geo):
    wf = geo["frontWeightFraction"]
    fn = geo["massKg"] * G
    fz0 = {"front": wf * fn / 2.0, "rear": (1.0 - wf) * fn / 2.0}
    tires, report = {}, {}
    for axle in ("front", "rear"):
        lat = np.vstack([_arr(s[axle], "slipAngleRad", "lateralForceN") for s in ident["skidpad"]])
        # donnees par essieu -> par roue (charge egale sur les deux roues)
        th_y, rms_y = fit_magic(lat[:, 0], lat[:, 1] / 2.0, lat[:, 2] / 2.0, fz0[axle])
        parts = [_arr(ident["longitudinal"]["braking"][axle], "slipRatio", "longitudinalForceN")]
        if axle == "rear":  # essieu avant non moteur : traction = roulement seulement
            parts.append(_arr(ident["longitudinal"]["traction"][axle], "slipRatio", "longitudinalForceN"))
        lon = np.vstack(parts)
        th_x, rms_x = fit_magic(lon[:, 0], lon[:, 1] / 2.0, lon[:, 2] / 2.0, fz0[axle])
        tires[axle] = {
            "fz0WheelN": fz0[axle],
            "lateral": dict(zip(PARAM_NAMES, map(float, th_y))),
            "longitudinal": dict(zip(PARAM_NAMES, map(float, th_x))),
        }
        report[axle] = {"lateralRmsRel": rms_y, "longitudinalRmsRel": rms_x}
    return tires, report


def identify_aero(ident):
    v = np.array([a["speedMps"] for a in ident["aero"]], float)
    out = {}
    for key, name in (("downforceFrontN", "cdFront"), ("downforceRearN", "cdRear"), ("dragN", "cDrag")):
        f = np.array([a[key] for a in ident["aero"]], float)
        out[name] = float(np.sum(f * v**2) / np.sum(v**4))  # F = c v^2 aux moindres carres
        out[name + "RmsRel"] = float(np.sqrt(np.mean((out[name] * v**2 - f) ** 2)) / np.sqrt(np.mean(f**2)))
    return out


def smooth(a, w=5):
    """Moyenne glissante centree (denteles des rapports de boite)."""
    a = np.asarray(a, float)
    h = w // 2
    return np.array([a[max(0, i - h): i + h + 1].mean() for i in range(len(a))])


def identify_power(ident):
    p = ident["power"]
    drive, brake = np.array(p["maxDriveForceN"], float), np.array(p["maxBrakeForceN"], float)
    return {
        "speedStepMps": p["speedStepMps"],
        "driveForceN": [float(x) for x in smooth(drive)],
        "brakeForceN": [float(x) for x in smooth(brake)],
        "driveForceRawN": [float(x) for x in drive],
        "brakeForceRawN": [float(x) for x in brake],
    }


GEOMETRY_KEYS = (
    "massKg", "wheelbaseMeters", "frontWeightFraction", "cogHeightMeters", "frontTrackMeters",
    "rearTrackMeters", "yawInertiaKgM2", "steeringRatio", "maxSteerWheelRad", "brakeBiasFront",
    "rollStiffnessFrontFraction", "wheelRadiusMeters",
)


def identify(folder: Path) -> dict:
    ident = json.loads((folder / "ident.json").read_text())
    veh = json.loads((folder / "vehicle.json").read_text())
    geo = {k: veh[k] for k in GEOMETRY_KEYS}
    tires, rms = identify_tires(ident, geo)
    aero = identify_aero(ident)
    mdl = {
        "schemaVersion": 1,
        "geometry": geo,
        "tires": tires,
        "aero": aero,
        "power": identify_power(ident),
        "fit": {"rmsRelByAxle": rms, "warmup": ident.get("warmup")},
    }
    (folder / "model.json").write_text(json.dumps(mdl, indent=1))
    return mdl
