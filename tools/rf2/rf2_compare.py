#!/usr/bin/env python3
"""Compare un tour enregistre dans rFactor 2 et son rejeu dans RacingGame (--rf2-replay), virage par virage.

Usage : python tools/rf2/rf2_compare.py <dossier_journal> <replay.csv> [--lap N]

Les deux jeux de donnees sont alignes par abscisse curviligne s, avec la meme construction que Rf2JournalReplay.cs
(voir la remarque de cette classe) : points du tour sans doublons, boucle fermee et raccordee a la ligne d'arrivee,
depart au point le plus lent, s mesure le long de la polyligne rF2. Le script n'imprime que des resultats.
"""
import argparse
import csv
import math
import os
import sys

import numpy as np

G = 9.80665
RATE_HZ = 48.5
SMOOTH_S = 0.5            # lissage du banc de limite (HandlingBench.TorqueSmoothSeconds)
CORNER_G = 1.0            # seuil de detection d'un virage : |ay| lisse > 1 g
BLEND_M = 100.0           # raccord de la ligne d'arrivee (BlendMeters)
STEP_M = 0.5              # pas de la trajectoire de reference (TargetStepMeters)

RF2_COLUMNS = ["t_s", "tour", "pos_x_m", "pos_z_m", "vitesse_kmh", "rapport", "gaz", "frein", "angle_volant_deg",
               "couple_colonne_nm", "acc_x_mps2", "acc_z_mps2", "av_g_charge_n", "av_d_charge_n",
               "av_g_pincement_rad", "av_d_pincement_rad"]


def read_journal(folder):
    path = os.path.join(folder, "telemetrie.csv")
    with open(path, newline="", encoding="utf-8") as handle:
        reader = csv.reader(handle)
        header = next(reader)
        index = {name: header.index(name) for name in RF2_COLUMNS}
        rows = [[float(row[i]) for i in index.values()] for row in reader if len(row) == len(header)]
    table = np.array(rows)
    return {name: table[:, k] for k, name in enumerate(index)}


def choose_lap(d, requested):
    lap, time, x, z = d["tour"], d["t_s"], d["pos_x_m"], d["pos_z_m"]
    runs = []
    start = 0
    for i in range(1, len(lap) + 1):
        if i < len(lap) and lap[i] == lap[start]:
            continue
        runs.append((int(lap[start]), start, i - 1, time[i - 1] - time[start]))
        start = i
    if requested is not None:
        for run in runs:
            if run[0] == requested:
                return run[0], run[1], run[2]
        raise SystemExit(f"Tour {requested} absent du journal.")
    candidates = []
    for k, run in enumerate(runs):
        inner = run[1] > 0 and k < len(runs) - 1 and run[2] - run[1] > 500
        gap = math.hypot(x[run[1]] - x[run[2]], z[run[1]] - z[run[2]])
        if inner and gap < 20:
            candidates.append(run)
    if not candidates:
        raise SystemExit("Aucun tour complet dans le journal.")
    median = sorted(r[3] for r in candidates)[len(candidates) // 2]
    best = min((r for r in candidates if abs(r[3] - median) <= 0.15 * median), key=lambda r: r[3])
    return best[0], best[1], best[2]


def box_circular(values, width):
    half = width // 2
    total = np.zeros_like(values, dtype=float)
    for k in range(-half, half + 1):
        total += np.roll(values, -k)
    return total / width


def build_reference(d, first, last):
    """Meme algorithme que Rf2JournalReplay.Reference.Build ; renvoie aussi, par echantillon rF2, s et le temps."""
    px_all, pz_all = d["pos_x_m"], d["pos_z_m"]
    keep = [first]
    for i in range(first + 1, last + 1):
        if math.hypot(px_all[i] - px_all[keep[-1]], pz_all[i] - pz_all[keep[-1]]) >= 0.02:
            keep.append(i)
    keep = np.array(keep)
    n = len(keep)
    px, pz, steer = px_all[keep], pz_all[keep], d["angle_volant_deg"][keep]
    steps = np.sort(np.diff(d["t_s"][first:last + 1]))
    lap_seconds = d["t_s"][last] - d["t_s"][first] + (steps[len(steps) // 2] if len(steps) else 0.0)

    sxy = sxx = syy = 0.0
    for i in range(5, n - 5):
        c = (px[i] - px[i - 5]) * (pz[i + 5] - pz[i]) - (pz[i] - pz[i - 5]) * (px[i + 5] - px[i])
        sxy += steer[i] * c
        sxx += steer[i] ** 2
        syy += c * c
    sign = 1 if sxy / math.sqrt(sxx * syy + 1e-30) < 0 else -1

    speed = d["vitesse_kmh"][keep]
    slow = int(np.argmin(speed))
    k = (slow + np.arange(n + 1)) % n
    rx, ry = px[k].copy(), sign * pz[k]
    rt = d["t_s"][keep][k] - d["t_s"][keep][slow] + np.where(k < slow, lap_seconds, 0.0)
    rt[n] = lap_seconds

    wrap = n - slow
    if 1 < wrap < n:
        gx = rx[wrap] - (2 * rx[wrap - 1] - rx[wrap - 2])
        gy = ry[wrap] - (2 * ry[wrap - 1] - ry[wrap - 2])
        travelled = 0.0
        j = wrap - 1
        while j >= 0 and travelled < BLEND_M:
            u = 1 - travelled / BLEND_M
            w = u * u * (3 - 2 * u)
            rx[j] += gx * w
            ry[j] += gy * w
            if j > 0:
                a, b = (slow + j) % n, (slow + j - 1) % n
                travelled += math.hypot(px[a] - px[b], pz[a] - pz[b])
            j -= 1
    rs = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(rx), np.diff(ry)))])
    length = rs[n]
    count = int(round(length / STEP_M))
    ds = length / count
    s_grid = np.arange(count) * ds
    x = np.interp(s_grid, rs, rx)
    y = np.interp(s_grid, rs, ry)
    for _ in range(3):
        x, y = box_circular(x, 7), box_circular(y, 7)
    psi = np.arctan2(np.roll(y, -1) - np.roll(y, 1), np.roll(x, -1) - np.roll(x, 1))
    dpsi = np.angle(np.exp(1j * (np.roll(psi, -1) - np.roll(psi, 1))))
    kappa = box_circular(dpsi / (2 * ds), 5)
    ref = {"s": s_grid, "x": x, "y": y, "psi": psi, "kappa": kappa, "length": length, "lap_seconds": lap_seconds, "sign": sign}
    samples = {"s": rs[:n], "t": rt[:n], "src": keep[k[:n]]}
    return ref, samples


def check_sidecar(replay_path, ref):
    sidecar = os.path.splitext(replay_path)[0] + ".reference.csv"
    if not os.path.exists(sidecar):
        print("ALIGNEMENT  fichier .reference.csv absent : reconstruction non verifiee contre le C#")
        return
    data = np.genfromtxt(sidecar, delimiter=",", names=True)
    if len(data) != len(ref["s"]):
        print(f"ALIGNEMENT  ECART reconstruction : {len(ref['s'])} points ici, {len(data)} dans le C#")
        return
    dx = float(np.max(np.hypot(data["x_m"] - ref["x"], data["y_m"] - ref["y"])))
    dk = float(np.max(np.abs(data["courbure_1pm"] - ref["kappa"])))
    print(f"ALIGNEMENT  reconstruction de la trajectoire vs C# : {len(data)} points, ecart de position max {dx:.3f} m, de courbure max {dk:.5f} 1/m")


def uniform(t, values, t_end):
    grid = np.arange(0.0, t_end, 1.0 / RATE_HZ)
    return grid, np.interp(grid, t, values)


def moving_average(values, seconds):
    width = max(1, int(round(seconds * RATE_HZ)))
    kernel = np.ones(width) / width
    pad = np.pad(values, (width // 2, width - 1 - width // 2), mode="edge")
    return np.convolve(pad, kernel, mode="valid")


def fit_ratio(wheel, road):
    """Pente de |angle volant| sur |angle de roue ou pincement| (rapport effectif), avec ordonnee a l'origine."""
    if len(wheel) < 5:
        return float("nan")
    var = np.var(road)
    if var < 1e-8:
        return float("nan")
    return float(np.cov(road, wheel, bias=True)[0, 1] / var)


class Series:
    """Un jeu de donnees sur une grille de temps uniforme, avec l'abscisse s."""

    def __init__(self, t, s, speed_kmh, ay, torque, wheel_deg, road_deg):
        t_end = t[-1]
        self.t, self.s = uniform(t, np.maximum.accumulate(s), t_end)
        self.v = uniform(t, speed_kmh, t_end)[1]
        self.ay_raw = np.abs(uniform(t, ay, t_end)[1])
        self.ay = np.abs(moving_average(uniform(t, ay, t_end)[1], SMOOTH_S))
        self.torque_raw = np.abs(uniform(t, torque, t_end)[1])
        self.torque = moving_average(self.torque_raw, SMOOTH_S)
        self.wheel = moving_average(np.abs(uniform(t, wheel_deg, t_end)[1]), SMOOTH_S)
        self.wheel_raw = np.abs(uniform(t, wheel_deg, t_end)[1])
        self.road = np.abs(uniform(t, road_deg, t_end)[1])
        self.ratio_samples = (self.wheel_raw, self.road)


def corners(series, first_s, last_s):
    mask = series.ay > CORNER_G * G
    runs = []
    i = 0
    while i < len(mask):
        if mask[i]:
            j = i
            while j + 1 < len(mask) and mask[j + 1]:
                j += 1
            runs.append([i, j])
            i = j + 1
        else:
            i += 1
    merged = []
    for run in runs:
        if merged and run[0] - merged[-1][1] < 0.4 * RATE_HZ:
            merged[-1][1] = run[1]
        else:
            merged.append(run)
    return [(series.s[a], series.s[b]) for a, b in merged if (b - a) >= 0.5 * RATE_HZ]


def corner_metrics(series, s_from, s_to):
    idx = np.where((series.s >= s_from) & (series.s <= s_to))[0]
    if len(idx) < 5:
        return None
    ay = series.ay[idx]
    peak = idx[int(np.argmax(ay))]
    t_max = float(np.max(series.torque[idx]))
    around = idx[series.ay[idx] > 0.5 * series.ay[peak]]
    ratio = fit_ratio(series.wheel_raw[around], series.road[around])
    return {"v": float(series.v[peak]), "ay": float(series.ay[peak] / G), "t_max": t_max,
            "t_at_ay": float(series.torque[peak]), "l9": float(series.torque[peak] / t_max) if t_max > 0 else float("nan"),
            "wheel": float(series.wheel[peak]), "ratio": ratio, "pivot": t_max * ratio if ratio == ratio else float("nan")}


def lag_seconds(series):
    """Retard (s) du couple par rapport a a_y : decalage qui maximise la correlation de |couple| et |a_y| lisses sur 0,1 s."""
    ay = moving_average(series.ay_raw, 0.1)
    torque = moving_average(series.torque_raw, 0.1)
    best, best_lag = -2.0, 0
    for lag in range(-int(RATE_HZ), int(RATE_HZ) + 1):
        a = ay[max(0, -lag):len(ay) - max(0, lag)]
        b = torque[max(0, lag):len(torque) - max(0, -lag)]
        c = float(np.corrcoef(a, b)[0, 1])
        if c > best:
            best, best_lag = c, lag
    return best_lag / RATE_HZ, best


def safe_ratio(a, b):
    return a / b if b and b == b and a == a else float("nan")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("journal")
    parser.add_argument("replay")
    parser.add_argument("--lap", type=int, default=None)
    args = parser.parse_args()

    d = read_journal(args.journal)
    lap, first, last = choose_lap(d, args.lap)
    ref, samples = build_reference(d, first, last)
    src = samples["src"]
    print(f"TOUR rF2 {lap} : {len(src)} points, {ref['lap_seconds']:.2f} s, longueur {ref['length']:.0f} m, "
          f"{'sans' if ref['sign'] > 0 else 'avec'} miroir")
    check_sidecar(args.replay, ref)

    rf2 = Series(samples["t"], samples["s"], d["vitesse_kmh"][src], d["acc_x_mps2"][src], d["couple_colonne_nm"][src],
                 d["angle_volant_deg"][src], np.degrees((d["av_g_pincement_rad"][src] + d["av_d_pincement_rad"][src]) / 2))
    r = np.genfromtxt(args.replay, delimiter=",", names=True)
    ours = Series(r["t_s"], r["s_m"], r["vitesse_kmh"], r["ay_mps2"], r["couple_colonne_nm"], r["angle_volant_deg"], r["angle_roue_av_deg"])

    # Alignement : correlation de |a_y| lisse sur la grille de s, et decalage de s qui la maximise.
    s_max = min(rf2.s[-1], ours.s[-1])
    grid = np.arange(0.0, s_max, 1.0)
    ay_a = np.interp(grid, rf2.s, rf2.ay) / G
    ay_b = np.interp(grid, ours.s, ours.ay) / G
    shifts = range(-20, 21)
    best = max(shifts, key=lambda k: float(np.corrcoef(ay_a[20:-20], np.roll(ay_b, k)[20:-20])[0, 1]))
    print(f"ALIGNEMENT  correlation de |a_y| lisse rF2/jeu sur s : {np.corrcoef(ay_a, ay_b)[0, 1]:.3f}, decalage optimal {best} m "
          f"(0 = aligne), tour couvert {s_max:.0f} m sur {ref['length']:.0f} m")

    zones = corners(rf2, 0, ref["length"])
    print()
    print(f"VIRAGES  (|a_y| rF2 lisse 0,5 s > {CORNER_G:g} g) ; chaque colonne : rF2 / jeu")
    print(f"{'s0 m':>6} {'s1 m':>6} {'v km/h':>11} {'|ay| g':>11} {'Tmax N.m':>13} {'T@ay/Tmax':>11} {'volant@ay deg':>15} {'ratio dir.':>11} {'pivot max N.m':>15}")
    rows = []
    for s_from, s_to in zones:
        a, b = corner_metrics(rf2, s_from, s_to), corner_metrics(ours, s_from, s_to)
        if a is None or b is None:
            continue
        rows.append((s_from, s_to, a, b))
        print(f"{s_from:6.0f} {s_to:6.0f} {a['v']:5.0f}/{b['v']:<5.0f} {a['ay']:5.2f}/{b['ay']:<5.2f} {a['t_max']:6.1f}/{b['t_max']:<6.1f} "
              f"{a['l9']:5.2f}/{b['l9']:<5.2f} {a['wheel']:7.0f}/{b['wheel']:<7.0f} {a['ratio']:5.1f}/{b['ratio']:<5.1f} {a['pivot']:7.1f}/{b['pivot']:<7.1f}")

    def median_ratio(key):
        values = [safe_ratio(b[key], a[key]) for _, _, a, b in rows]
        values = [v for v in values if v == v]
        return (float(np.median(values)), len(values)) if values else (float("nan"), 0)

    print()
    print("SYNTHESE  mediane par virage des rapports jeu / rF2")
    for label, key in (("a_y max", "ay"), ("couple de colonne max", "t_max"), ("couple au pic de a_y / max (L9)", "l9"),
                       ("angle volant au pic de a_y", "wheel"), ("rapport de direction effectif", "ratio"), ("couple pivot max (colonne x rapport)", "pivot")):
        value, count = median_ratio(key)
        print(f"  {label:<40} {value:6.2f}   ({count} virages)")

    # Couple lisse sur tout le tour, sur la grille de s.
    ta = np.interp(grid, rf2.s, rf2.torque)
    tb = np.interp(grid, ours.s, ours.torque)
    rms = float(np.sqrt(np.mean((ta - tb) ** 2)))
    print(f"  couple lisse sur le tour : correlation {np.corrcoef(ta, tb)[0, 1]:.3f}, ecart RMS {rms:.1f} N.m, "
          f"moyenne rF2 {ta.mean():.1f} / jeu {tb.mean():.1f} N.m, maximum {ta.max():.1f} / {tb.max():.1f} N.m")
    lag_a, corr_a = lag_seconds(rf2)
    lag_b, corr_b = lag_seconds(ours)
    print(f"  retard du couple sur a_y : rF2 {lag_a * 1000:+.0f} ms (corr {corr_a:.2f}), jeu {lag_b * 1000:+.0f} ms (corr {corr_b:.2f})")
    dv = np.interp(grid, ours.s, ours.v) - np.interp(grid, rf2.s, rf2.v)
    print(f"  vitesse jeu - rF2 sur le tour : mediane {np.median(dv):+.1f} km/h, |ecart| p95 {np.percentile(np.abs(dv), 95):.1f} km/h")
    return 0


if __name__ == "__main__":
    sys.exit(main())
