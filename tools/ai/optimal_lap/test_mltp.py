"""Essais du probleme de temps minimal sur des cas analytiques (modele synthetique, sans export du jeu)."""
import json
import math
import sys
from pathlib import Path

import numpy as np
import pytest

sys.path.insert(0, str(Path(__file__).resolve().parent))
import mltp  # noqa: E402
import validate as val  # noqa: E402

MU = 1.6
G = 9.81


def synthetic_model(mu=MU, drive=9000.0, brake=14000.0, drag=2.0):
    """Voiture sans appui (trainee seule : vitesse maximale ~60 m/s), pneus a mu constant (pD = 0) : l'enveloppe est celle d'un point-masse
    (ay = mu g), a la repartition de charge pres."""
    tire = lambda c: {"lateral": {"mu0": mu, "pD": 0.0, "B": 12.0, "C": 1.5, "E": 0.0},
                      "longitudinal": {"mu0": mu, "pD": 0.0, "B": 12.0, "C": 1.5, "E": 0.0},
                      "fz0WheelN": c * 1300.0 * G / 4.0}
    return {
        "schemaVersion": 1,
        "geometry": {"massKg": 1300.0, "wheelbaseMeters": 2.6, "frontWeightFraction": 0.5, "cogHeightMeters": 0.4,
                     "frontTrackMeters": 1.6, "rearTrackMeters": 1.6, "yawInertiaKgM2": 1800.0, "steeringRatio": 12.0,
                     "maxSteerWheelRad": 5.0, "brakeBiasFront": 0.55, "rollStiffnessFrontFraction": 0.5,
                     "wheelRadiusMeters": 0.33},
        "tires": {"front": tire(1.0), "rear": tire(1.0)},
        "aero": {"cdFront": 0.0, "cdRear": 0.0, "cDrag": drag},
        "power": {"speedStepMps": 2, "driveForceN": [drive] * 40, "brakeForceN": [brake] * 40},
    }


def write_case(folder: Path, nodes, mdl, stage="synthetic"):
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "track.json").write_text(json.dumps({"schemaVersion": 1, "stageId": stage, "loop": True,
                                                    "spacingMeters": 5.0, "nodes": nodes}))
    (folder / "model.json").write_text(json.dumps(mdl))
    (folder / "vehicle.json").write_text(json.dumps(mdl["geometry"]))
    return folder


def circle_nodes(radius=100.0, width=10.0, spacing=5.0):
    n = int(round(2.0 * math.pi * radius / spacing))
    ds = 2.0 * math.pi * radius / n
    return [{"s": i * ds, "x": 0.0, "y": 0.0, "z": 0.0, "heading": i * ds / radius, "curvature": 1.0 / radius,
             "slope": 0.0, "bank": 0.0, "left": width / 2, "right": -width / 2} for i in range(n)], 2.0 * math.pi * radius


def stadium_nodes(straight=1000.0, radius=60.0, width=2.0, spacing=5.0):
    """Droite, demi-cercle a gauche, droite, demi-cercle (circuit horaire inverse : toujours a gauche)."""
    total = 2.0 * straight + 2.0 * math.pi * radius
    n = int(round(total / spacing))
    ds = total / n
    nodes = []
    for i in range(n):
        s = i * ds
        u = s % (straight + math.pi * radius)
        k = 0.0 if u < straight else 1.0 / radius
        nodes.append({"s": s, "x": 0.0, "y": 0.0, "z": 0.0, "heading": 0.0, "curvature": k, "slope": 0.0, "bank": 0.0,
                      "left": width / 2, "right": -width / 2})
    return nodes, total


def point_mass_lap(mdl, nodes, total, offset):
    """Temps de tour d'un point-masse de meme enveloppe (g-g-v de validate, cercle de friction) sur la ligne
    decalee de `offset` (m, + a gauche) : passes avant et arriere, deux tours."""
    env = val.Envelope(mdl)
    grid = np.arange(8.0, 76.0, 4.0)
    ay = np.array([env.lateral(float(v)) for v in grid])
    ax = np.array([env.accel(float(v)) for v in grid])
    br = np.array([-env.brake(float(v)) for v in grid])
    n = len(nodes)
    h = total / n
    kap = np.array([q["curvature"] for q in nodes])
    k = np.abs(kap / (1.0 - offset * kap))
    k = np.maximum(k, 1e-6)
    h_eff = h * (1.0 - offset * kap)
    vgrid = np.linspace(grid[0], grid[-1], 800)
    cap = np.interp(vgrid, grid, ay) / vgrid ** 2
    v = np.array([vgrid[min(len(vgrid) - 1, int(np.searchsorted(-cap, -ki)))] for ki in k])

    def used(vi, ki):
        return math.sqrt(max(0.0, 1.0 - min(1.0, vi * vi * ki / np.interp(vi, grid, ay)) ** 2))

    for _ in range(3):
        for i in range(n):
            j = (i + 1) % n
            v[j] = min(v[j], math.sqrt(v[i] ** 2 + 2.0 * np.interp(v[i], grid, ax) * used(v[i], k[i]) * h_eff[i]))
        for i in range(n - 1, -1, -1):
            j = (i - 1) % n
            v[j] = min(v[j], math.sqrt(v[i] ** 2 + 2.0 * np.interp(v[i], grid, br) * used(v[i], k[i]) * h_eff[j]))
    return float(np.sum(h_eff / v))


def test_flat_circle_speed(tmp_path):
    mdl = synthetic_model(drag=0.0)  # appui nul et pas de trainee : seul le grip lateral fixe la vitesse
    nodes, _ = circle_nodes(100.0, 10.0)
    traj = mltp.solve(write_case(tmp_path / "circle", nodes, mdl))
    assert traj["solverStatus"] in mltp.OK_STATUSES
    r_eff = 100.0 - 5.0  # la ligne se colle au bord interieur
    expected = math.sqrt(MU * G * r_eff)
    speeds = [q["v"] for q in traj["nodes"]]
    assert np.mean(speeds) == pytest.approx(expected, rel=0.02)
    assert np.mean([q["n"] for q in traj["nodes"]]) == pytest.approx(5.0, abs=0.3)
    assert traj["theoreticalLapSeconds"] == pytest.approx(2.0 * math.pi * r_eff / expected, rel=0.02)


def test_stadium_matches_point_mass(tmp_path):
    mdl = synthetic_model()
    nodes, total = stadium_nodes()
    traj = mltp.solve(write_case(tmp_path / "stadium", nodes, mdl))
    assert traj["solverStatus"] in mltp.OK_STATUSES
    reference = min(point_mass_lap(mdl, nodes, total, off) for off in (0.0, 1.0 - 1e-6))
    assert traj["theoreticalLapSeconds"] == pytest.approx(reference, rel=0.03)
    assert traj["theoreticalLapSeconds"] <= reference * 1.0 + 0.5


def test_solve_is_deterministic(tmp_path):
    mdl = synthetic_model(drag=0.0)
    nodes, _ = circle_nodes(100.0, 10.0)
    a = mltp.solve(write_case(tmp_path / "a", nodes, mdl), vehicle_id="v")
    first = (tmp_path / "a" / "trajectory.json").read_bytes()
    b = mltp.solve(write_case(tmp_path / "b", nodes, mdl), vehicle_id="v")
    second = (tmp_path / "b" / "trajectory.json").read_bytes()
    assert first == second
    assert a["theoreticalLapSeconds"] == b["theoreticalLapSeconds"]


def test_continuation_reaches_same_optimum(tmp_path):
    """Repli d'IPOPT : plat sans transfert, puis sans 3D, puis modele complet ; meme optimum que la resolution directe."""
    mdl = synthetic_model(drag=0.0)
    nodes, _ = circle_nodes(100.0, 10.0)
    direct = mltp.solve(write_case(tmp_path / "d", nodes, mdl))
    stepped = mltp.solve(write_case(tmp_path / "c", nodes, mdl), continuation=True)
    assert [s["stage"] for s in stepped["solverLog"]][-1] == "complet depuis la continuation"
    assert stepped["solverStatus"] in mltp.OK_STATUSES
    assert stepped["theoreticalLapSeconds"] == pytest.approx(direct["theoreticalLapSeconds"], rel=0.02)
