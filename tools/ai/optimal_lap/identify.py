"""Identification du modele depuis ident.json + vehicle.json -> model.json."""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from scipy.optimize import least_squares

import model as M
from model import G

PEAK_WEIGHT = 8.0
PARAM_NAMES = ("mu0", "pD", "B", "C", "E")
LOWER = np.array([0.3, -0.8, 1.0, 1.0, -3.0])
UPPER = np.array([4.0, 0.3, 80.0, 3.0, 1.0])


def magic_np(x, fz, theta, fz0):
    mu0, pd, b, c, e = theta
    mu = mu0 * (1.0 + pd * (fz - fz0) / fz0)
    bx = b * x
    return mu * fz * np.sin(c * np.arctan(bx - e * (bx - np.arctan(bx))))


def fit_pair(x, f, fz_left, fz_right, fz0, starts=None):
    """Ajustement d'un essieu : force totale f = F(x, fz_left) + F(x, fz_right) (meme derive sur les deux roues).
    `starts` : departs (liste de theta) ; par defaut grille multi-departs."""
    n = len(x)
    idx = _thin_index(x)
    xs, fs, zl, zr = x[idx], f[idx], fz_left[idx], fz_right[idx]
    scale = max(np.sqrt(np.mean(fs**2)), 1.0)
    # poids x10 autour du pic (>= 95 % du maximum mesure) : c'est la valeur du pic que l'enveloppe g-g-v utilise
    weight = 1.0 + 9.0 * (np.abs(fs) >= 0.95 * np.max(np.abs(f)))
    peak_mu = np.max(np.abs(f) / (fz_left + fz_right))
    if starts is None:
        starts = [[peak_mu, -0.1, b0, c0, e0] for b0 in (5.0, 10.0, 20.0, 40.0) for c0 in (1.3, 1.7, 2.2) for e0 in (-1.0, 0.0, 0.7)]
    best = None
    for th0 in starts:
        th0 = np.clip(th0, LOWER + 1e-6, UPPER - 1e-6)
        r = least_squares(
            lambda th: weight * (magic_np(xs, zl, th, fz0) + magic_np(xs, zr, th, fz0) - fs) / scale,
            th0, bounds=(LOWER, UPPER), x_scale=[1, 0.1, 5, 0.5, 0.5],
        )
        if best is None or r.cost < best.cost:
            best = r
    th = best.x
    pred = magic_np(x, fz_left, th, fz0) + magic_np(x, fz_right, th, fz0)
    rms = float(np.sqrt(np.mean((pred - f) ** 2)) / np.sqrt(np.mean(f**2)))
    return th, rms


def fit_magic(x, f, fz, fz0):
    """Ajustement par moindres carres multi-departs. x, f, fz par roue (moitie de l'essieu, charges egales)."""
    return fit_pair(x, 2.0 * f, fz, fz, fz0)


def _thin_index(x, bins=40, per_bin=8):
    """Indices d'un echantillon uniforme en |glissement| (les rampes lentes sur-representent le lineaire)."""
    ax = np.abs(x)
    edges = np.linspace(0.0, ax.max() + 1e-12, bins + 1)
    keep = []
    for i in range(bins):
        idx = np.where((ax >= edges[i]) & (ax < edges[i + 1]))[0]
        if len(idx):
            keep.extend(idx[np.linspace(0, len(idx) - 1, min(per_bin, len(idx))).astype(int)])
    return np.array(sorted(set(keep)))


def _arr(samples, k1, k2):
    """(glissement, effort ramene a la gomme de reference, charge) par echantillon. L'export divise l'effort par le facteur
    de grip du solveur (`gripFactor` : temperature, pression, usure) : la rampe de skidpad et le freinage echauffent les pneus,
    et sans cette correction le residu mesure la derive thermique, pas la forme de la courbe. Sans `gripFactor` (ancien export) : 1."""
    return np.array([[s[k1], s[k2] / s.get("gripFactor", 1.0), s["normalLoadN"]] for s in samples], float)


def _lateral_arrays(ident, geo):
    """Echantillons de skidpad par essieu (efforts ramenes a la gomme de reference) et accélération laterale reelle
    (efforts bruts / masse : elle fixe le transfert de charge que les pneus ont vraiment subi)."""
    out = {"front": [], "rear": [], "ay": []}
    for s in ident["skidpad"]:
        out["front"].append(_arr(s["front"], "slipAngleRad", "lateralForceN"))
        out["rear"].append(_arr(s["rear"], "slipAngleRad", "lateralForceN"))
        out["ay"].append(np.array([f["lateralForceN"] + r["lateralForceN"] for f, r in zip(s["front"], s["rear"])], float) / geo["massKg"])
    return {k: np.concatenate(v) if k == "ay" else np.vstack(v) for k, v in out.items()}


def lateral_wheel_loads(fz_axle, ay, share, geo):
    """Charges des roues interieure et exterieure d'un essieu en virage stationnaire : transfert
    share * m * ay * h / t par cote (meme regle que `model.pair_loads`)."""
    track = 0.5 * (geo["frontTrackMeters"] + geo["rearTrackMeters"])
    transfer = 2.0 * share * geo["massKg"] * ay * geo["cogHeightMeters"] / track
    inner = np.clip(fz_axle / 2.0 - transfer / 2.0, 0.0, np.maximum(fz_axle, 0.0))
    return inner, fz_axle - inner


def identify_longitudinal(ident, geo):
    """Pneus longitudinaux par essieu : (theta, RMS relatif), sur les efforts ramenes a la gomme de reference."""
    wf, fn = geo["frontWeightFraction"], geo["massKg"] * G
    fz0 = {"front": wf * fn / 2.0, "rear": (1.0 - wf) * fn / 2.0}
    out = {}
    for axle in ("front", "rear"):
        modes = [ident["longitudinal"]["braking"][axle]]
        if axle == "rear":  # essieu avant non moteur : traction = roulement seulement
            modes.append(ident["longitudinal"]["traction"][axle])
        parts = [_arr(m, "slipRatio", "longitudinalForceN") for m in modes]
        lon = np.vstack(parts)
        out[axle] = fit_magic(lon[:, 0], lon[:, 1] / 2.0, lon[:, 2] / 2.0, fz0[axle])
    return out


def identify_tires(ident, geo, lon, roll_front=None, warm=None):
    """Pneus par essieu. Lateral : deux roues de charges inegales (transfert par `roll_front`, part avant de la raideur de
    roulis, sur les charges d'essieu mesurees) ; longitudinal : deux roues de charge egale (pas de transfert lateral)."""
    wf = geo["frontWeightFraction"]
    rf = geo["rollStiffnessFrontFraction"] if roll_front is None else roll_front
    fn = geo["massKg"] * G
    fz0 = {"front": wf * fn / 2.0, "rear": (1.0 - wf) * fn / 2.0}
    lat_all = _lateral_arrays(ident, geo)
    tires, report = {}, {}
    for axle, share in (("front", rf), ("rear", 1.0 - rf)):
        lat = lat_all[axle]
        inner, outer = lateral_wheel_loads(lat[:, 2], lat_all["ay"], share, geo)
        w0 = None if warm is None else np.array([warm[axle]["lateral"][k] for k in PARAM_NAMES])
        starts = None if w0 is None else [w0, w0 * 0.9, w0 * 1.1]
        th_y, rms_y = fit_pair(lat[:, 0], lat[:, 1], inner, outer, fz0[axle], starts)
        th_x, rms_x = lon[axle]
        tires[axle] = {
            "fz0WheelN": fz0[axle],
            "lateral": dict(zip(PARAM_NAMES, map(float, th_y))),
            "longitudinal": dict(zip(PARAM_NAMES, map(float, th_x))),
        }
        report[axle] = {"lateralRmsRel": rms_y, "longitudinalRmsRel": rms_x}
    return tires, report


def skidpad_peaks(ident, geo):
    """Pic d'acceleration laterale (force des pneus ramenee a la gomme de reference / masse, moyenne glissante de 5 echantillons) par vitesse de skidpad."""
    out = {}
    for run in ident["skidpad"]:
        fy = np.array([f["lateralForceN"] / f.get("gripFactor", 1.0) + r["lateralForceN"] / r.get("gripFactor", 1.0)
                       for f, r in zip(run["front"], run["rear"])]) / geo["massKg"]
        out[run["speedMps"]] = float(smooth(fy).max())
    return out


def identify_roll_distribution(ident, geo, aero, loads):
    """Part avant effective du transfert de charge laterale (les specs ne donnent que les barres anti-roulis) : balayage
    borne, pneus reajustes a chaque valeur ; critere = residu des pneus + ecart du pic d'ay aux skidpads (g-g-v)."""
    from validate import Envelope

    lon = identify_longitudinal(ident, geo)
    base_tires, _ = identify_tires(ident, geo, lon)
    peaks = skidpad_peaks(ident, geo)

    def cost(rf, warm):
        tires, rep = identify_tires(ident, geo, lon, rf, warm)
        mdl = {"geometry": {**geo, "rollStiffnessFrontFraction": rf}, "tires": tires, "aero": aero, "loads": loads}
        env = Envelope(mdl)
        gap = sum(((env.lateral(v) - a) / a) ** 2 for v, a in peaks.items())
        return sum(r["lateralRmsRel"] ** 2 for r in rep.values()) + gap, tires, rep

    best = (None, None, None, None)
    for rf in np.arange(0.35, 0.951, 0.05):
        c, tires, rep = cost(float(rf), base_tires)
        if best[0] is None or c < best[0]:
            best = (c, float(rf), tires, rep)
    rf0 = best[1]
    for rf in (rf0 - 0.025, rf0 + 0.025):
        c, tires, rep = cost(float(rf), best[2])
        if c < best[0]:
            best = (c, float(rf), tires, rep)
    return best[1], best[2], best[3]


def identify_aero(ident):
    v = np.array([a["speedMps"] for a in ident["aero"]], float)
    out = {}
    for key, name in (("downforceFrontN", "cdFront"), ("downforceRearN", "cdRear"), ("dragN", "cDrag")):
        f = np.array([a[key] for a in ident["aero"]], float)
        out[name] = float(np.sum(f * v**2) / np.sum(v**4))  # F = c v^2 aux moindres carres
        out[name + "RmsRel"] = float(np.sqrt(np.mean((out[name] * v**2 - f) ** 2)) / np.sqrt(np.mean(f**2)))
    return out


def _load_samples(ident, geo, aero):
    """Echantillons de charge d'essieu : (v, ax, gamma, Fz_avant, Fz_arriere) en freinage, traction et skidpad."""
    m, h = geo["massKg"], geo["cogHeightMeters"]
    track = 0.5 * (geo["frontTrackMeters"] + geo["rearTrackMeters"])
    rows = []
    for mode in ("braking", "traction"):
        lon = ident["longitudinal"][mode]
        for f, r in zip(lon["front"], lon["rear"]):
            v = f["speedMps"]
            ax = (f["longitudinalForceN"] + r["longitudinalForceN"] - aero["cDrag"] * v * v) / m
            rows.append((v, ax, 0.0, f["normalLoadN"], r["normalLoadN"]))
    for run in ident["skidpad"]:
        for f, r in zip(run["front"], run["rear"]):
            ay = (f["lateralForceN"] + r["lateralForceN"]) / m
            rows.append((run["speedMps"], 0.0, 2.0 * m * ay * h / track, f["normalLoadN"], r["normalLoadN"]))
    return np.array(rows, float)


def identify_loads(ident, geo, aero, tires=None, start=None):
    """Retention de l'appui en manoeuvre et echelle du transfert longitudinal (charges d'essieu mesurees).
    Avec `tires` (et `start`, premier resultat) : affinage conjoint, charges mesurees et pic d'ay des skidpads."""
    d = _load_samples(ident, geo, aero)
    v, ax, gam = d[:, 0], d[:, 1], d[:, 2]
    wf, fn = geo["frontWeightFraction"], geo["massKg"] * G
    track = 0.5 * (geo["frontTrackMeters"] + geo["rearTrackMeters"])
    a_int = np.sqrt((ax / G) ** 2 + (gam * track / (2 * geo["massKg"] * geo["cogHeightMeters"]) / G) ** 2 + 1e-6)
    dff, dfr = aero["cdFront"] * v**2, aero["cdRear"] * v**2
    tr = geo["massKg"] * ax * geo["cogHeightMeters"] / geo["wheelbaseMeters"]

    peak_w = 1.0 + 4.0 * (np.abs(gam) >= 0.9 * np.max(np.abs(gam)))  # les charges au pic de virage comptent plus

    def res(th):
        sig, sf, sr, lf, lr = th
        pf = wf * fn + dff * np.maximum(0, 1 - sf * a_int) - sig * tr - lf * fn * a_int
        pr = (1 - wf) * fn + dfr * np.maximum(0, 1 - sr * a_int) + sig * tr - lr * fn * a_int
        return np.concatenate([peak_w * (pf - d[:, 3]), peak_w * (pr - d[:, 4])]) / fn

    names = ("longTransferScale", "retentionFront", "retentionRear", "deficitFront", "deficitRear")
    lo_b, hi_b = ([0.3, 0.0, 0.0, -0.2, -0.2], [1.5, 2.0, 2.0, 0.5, 0.5])
    if tires is None:
        r = least_squares(res, [1.0, 0.5, 0.5, 0.0, 0.0], bounds=(lo_b, hi_b))
    else:
        from validate import Envelope

        peaks = skidpad_peaks(ident, geo)
        yaw = identify_yaw_balance(ident, geo)
        ggv = ident.get("ggvWarm", ident["ggv"])
        n = len(d)

        base_env = Envelope({"geometry": geo, "tires": tires, "aero": aero, "loads": None, "power": identify_power(ident, geo["massKg"], aero["cDrag"])})

        def joint(th):
            env = base_env.with_loads({**dict(zip(names, th)), **yaw})
            ay = [(env.lateral(v) - a) / a for v, a in peaks.items()]
            # freinage et traction du g-g-v : le transfert longitudinal (sigma) et la perte de charge les portent aussi
            ax = [(env.accel(r["speedMps"]) - r["axMaxMps2"]) / r["axMaxMps2"] for r in ggv] + [(env.brake(r["speedMps"]) - r["axMinMps2"]) / r["axMinMps2"] for r in ggv]
            return np.concatenate([res(th) / np.sqrt(n), PEAK_WEIGHT * np.array(ay) / np.sqrt(len(ay)), PEAK_WEIGHT * np.array(ax) / np.sqrt(len(ax))])

        # plusieurs departs : la surface a plusieurs minima (la retention avant et arriere se compensent) et le premier ajustement,
        # fait sur les seules charges, tombe dans un minimum local ou l'ecart du pic d'ay reste de 3 a 5 %
        starts = [[start[k] for k in names], [1.2, 0.5, 0.1, 0.0, 0.1], [0.6, 0.3, 0.3, 0.05, 0.05], [1.0, 0.3, 0.3, 0.0, 0.0], [1.2, 0.1, 0.5, 0.0, 0.1]]
        r = None
        for x0 in starts:
            c = least_squares(joint, x0, bounds=(lo_b, hi_b), diff_step=1e-3, max_nfev=40)
            if r is None or c.cost < r.cost:
                r = c
        r.fun = res(r.x)
    sig, sf, sr, lf, lr = r.x
    rms = float(np.sqrt(np.mean(r.fun**2)))
    out = {"longTransferScale": float(sig), "retentionFront": float(sf), "retentionRear": float(sr),
            "deficitFront": float(lf), "deficitRear": float(lr), "rmsRelWeight": rms}
    out.update(identify_yaw_balance(ident, geo))
    return out


def identify_yaw_balance(ident, geo):
    """Part de la force laterale portee par l'essieu avant au pic d'accélération laterale :
    wf + yawBalanceOffset + yawBalanceSteer * (ay * L / v^2) (braquage ~ L/R). Ecart a wf = couple d'auto-alignement
    des pneus et projection du braquage, absents du modele."""
    wf, wb = geo["frontWeightFraction"], geo["wheelbaseMeters"]
    xs, ys = [], []
    for run in ident["skidpad"]:
        fy = np.array([[f["lateralForceN"], r["lateralForceN"]] for f, r in zip(run["front"], run["rear"])])
        ay = fy.sum(axis=1) / geo["massKg"]
        sel = ay >= 0.97 * ay.max()
        xs.append(float(np.mean(ay[sel] * wb / run["speedMps"] ** 2)))
        ys.append(float(np.mean(fy[sel, 0] / fy[sel].sum(axis=1))) - wf)
    b1, b0 = np.polyfit(xs, ys, 1)
    return {"yawBalanceOffset": float(b0), "yawBalanceSteer": float(b1)}


def smooth(a, w=5):
    """Moyenne glissante centree (denteles des rapports de boite)."""
    a = np.asarray(a, float)
    h = w // 2
    return np.array([a[max(0, i - h): i + h + 1].mean() for i in range(len(a))])


def identify_power(ident, mass_kg, c_drag):
    """Enveloppes de force : m * acceleration nette mesuree +- traînee ajustee (inclut les pertes que la somme des
    forces des pneus ne voit pas : refroidissement, assiette). Sans mesure d'acceleration : forces des pneus."""
    p = ident["power"]
    step = p["speedStepMps"]
    drive_tire, brake_tire = np.array(p["maxDriveForceN"], float), np.array(p["maxBrakeForceN"], float)
    out = {"speedStepMps": step, "driveForceTireRawN": [float(x) for x in drive_tire],
           "brakeForceTireRawN": [float(x) for x in brake_tire]}
    if "accelerationMps2" in p:
        acc, dec = np.array(p["accelerationMps2"], float), np.array(p["decelerationMps2"], float)
        drag_a = c_drag * (step * np.arange(len(acc))) ** 2
        drag_b = c_drag * (step * np.arange(len(dec))) ** 2
        drive, brake = mass_kg * acc + drag_a, mass_kg * dec - drag_b
    else:
        drive, brake = drive_tire, brake_tire
    out.update({
        "driveForceN": [float(x) for x in smooth(drive)],
        "brakeForceN": [float(x) for x in smooth(brake)],
        "driveForceRawN": [float(x) for x in drive],
        "brakeForceRawN": [float(x) for x in brake],
    })
    return out


GEOMETRY_KEYS = (
    "massKg", "wheelbaseMeters", "frontWeightFraction", "cogHeightMeters", "frontTrackMeters",
    "rearTrackMeters", "yawInertiaKgM2", "steeringRatio", "maxSteerWheelRad", "brakeBiasFront",
    "rollStiffnessFrontFraction", "wheelRadiusMeters",
)


def identify(folder: Path) -> dict:
    ident = json.loads((folder / "ident.json").read_text())
    veh = json.loads((folder / "vehicle.json").read_text())
    geo = {k: veh[k] for k in GEOMETRY_KEYS}
    spec_rf = geo["rollStiffnessFrontFraction"]
    aero = identify_aero(ident)
    loads = identify_loads(ident, geo, aero)
    rf, tires, rms = identify_roll_distribution(ident, geo, aero, loads)
    geo = {**geo, "rollStiffnessFrontFraction": rf, "rollStiffnessFrontFractionSpec": spec_rf}
    loads = identify_loads(ident, geo, aero, tires, loads)
    mdl = {
        "schemaVersion": 1,
        "geometry": geo,
        "tires": tires,
        "aero": aero,
        "loads": loads,
        "power": identify_power(ident, geo["massKg"], aero["cDrag"]),
        "fit": {"rmsRelByAxle": rms, "warmup": ident.get("warmup")},
    }
    (folder / "model.json").write_text(json.dumps(mdl, indent=1))
    return mdl
