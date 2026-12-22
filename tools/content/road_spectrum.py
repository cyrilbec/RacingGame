"""Spectre du relief de route contenu dans le maillage de contact d'une spéciale (terrain.bin).

Lit la hauteur de la surface d'asphalte le long de l'axe et des deux traces de roues, retire la pente lente, donne la
densité spectrale de hauteur G_d(n) (m^3) intégrée par bande de longueur d'onde (0,2-1 m, 1-3 m, 3-10 m, 10-30 m),
l'équivalent ISO 8608 et la taille de maille : il dit donc quelles longueurs d'onde le maillage ne contient pas.

    python -I tools/content/road_spectrum.py sebring
    python -I tools/content/road_spectrum.py daytona --section-m 1000 --target-g0 32e-6 --emit artifacts/road_profile_daytona.json

`--augment-profile` ajoute au road_profile.json existant, sans toucher aux amplitudes par tronçon, la modulation lente d'intensité (`variation`)
et les raccords / rapiéçages (`patches`) : positions lues des rubans `patch` et `manhole` de ribbons.json (jamais ses `joint` : slabs.json les porte déjà),
sinon tirées d'une graine et marquées « estimation » ; hauteurs et modulation sont toujours des estimations. Exemple :

    python -I tools/content/road_spectrum.py sebring --augment-profile

`--target-g0` (G_d(n0 = 0,1 cycle/m) visé, m^3 ; ISO 8608 : A < 32e-6, B < 128e-6, C < 512e-6, D < 2048e-6) calcule, par bande, l'amplitude
efficace COMPLÉMENTAIRE sqrt(max(0, cible^2 - maillage^2)) : celle que `road_profile.json` doit ajouter. Rien n'est lancé du jeu.
"""
import argparse
import json
import random
import re
import struct
import sys
from pathlib import Path

import numpy as np
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parents[2]
BANDS = ((0.2, 1.0), (1.0, 3.0), (3.0, 10.0), (10.0, 30.0))
BAND_NAMES = ("0.2-1", "1-3", "3-10", "10-30")
N0 = 0.1  # cycle/m, fréquence de référence ISO 8608
ISO_CLASS_LIMITS = (("A", 32e-6), ("B", 128e-6), ("C", 512e-6), ("D", 2048e-6), ("E", 8192e-6), ("F", 32768e-6), ("G", 131072e-6), ("H", 524288e-6))
STEP_M = 0.1  # pas d'échantillonnage le long du profil (Nyquist : 0,2 m)
WINDOW_M = 128.0
TRACK_OFFSET_M = 0.8  # demi-voie des deux traces de roues
MAX_GAP_M = 3.0  # trou de maillage comblé par interpolation linéaire
HIGH_PASS_SIGMA_M = 15.0  # filtre gaussien passe-bas retiré : coupe les longueurs d'onde au-delà de ~100 m
ASPHALT = 0
WIDE_ASPHALT_M = 24.0
LATERAL_MARGIN_M = 0.3  # retrait du bord d'asphalte où le relief fond


def read_terrain(path):
    """terrain.bin RST1 : sommets (xyz + 3 réservés, float32) et triangles (3 int32 + matériau)."""
    data = Path(path).read_bytes()
    if data[0] != 4 or data[1:5] != b"RST1":
        raise ValueError("en-tête RST1 attendu")
    v, f = struct.unpack_from("<ii", data, 5)
    off = 13
    verts = np.frombuffer(data, dtype="<f4", count=6 * v, offset=off).reshape(v, 6)[:, :3].astype(np.float64)
    off += 24 * v
    faces = np.frombuffer(data, dtype=np.dtype([("i", "<i4", 3), ("m", "u1")]), count=f, offset=off)
    return verts, faces["i"].astype(np.int64), faces["m"].astype(np.int64)


def read_route(path):
    frames = json.loads(Path(path).read_text(encoding="utf-8"))["frames"]
    s = np.array([fr["station"] for fr in frames])
    xy = np.array([[fr["center"]["x"], fr["center"]["y"]] for fr in frames])
    fw = np.array([[fr["forward"]["x"], fr["forward"]["y"]] for fr in frames])
    return s, xy, fw


class Mesh:
    """Triangles d'asphalte, interrogés par plus proches centroïdes puis test barycentrique."""

    def __init__(self, verts, faces, material):
        keep = material == ASPHALT
        self.tri = faces[keep]
        a, b, c = (verts[self.tri[:, i]] for i in range(3))
        self.a, self.b, self.c = a, b, c
        self.tree = cKDTree((a[:, :2] + b[:, :2] + c[:, :2]) / 3.0)
        edges = np.stack([np.linalg.norm(b - a, axis=1), np.linalg.norm(c - b, axis=1), np.linalg.norm(a - c, axis=1)], axis=1)
        self.edges = edges

    def edge_near(self, xy, radius):
        """Médiane de l'arête la plus longue et de la plus courte des triangles à moins de `radius` de l'axe."""
        d, _ = cKDTree(xy).query(self.tree.data)
        near = d < radius
        if not near.any():
            return float("nan"), float("nan")
        return float(np.median(self.edges[near].max(axis=1))), float(np.median(self.edges[near].min(axis=1)))

    def height(self, pts, k=10):
        """Hauteur de la surface en chaque point XY (NaN sans triangle)."""
        _, idx = self.tree.query(pts, k=k)
        z = np.full(len(pts), np.nan)
        done = np.zeros(len(pts), bool)
        for j in range(idx.shape[1]):
            t = idx[:, j]
            a, b, c = self.a[t], self.b[t], self.c[t]
            d = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1])
            with np.errstate(divide="ignore", invalid="ignore"):
                w0 = ((b[:, 1] - c[:, 1]) * (pts[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (pts[:, 1] - c[:, 1])) / d
                w1 = ((c[:, 1] - a[:, 1]) * (pts[:, 0] - c[:, 0]) + (a[:, 0] - c[:, 0]) * (pts[:, 1] - c[:, 1])) / d
            w2 = 1.0 - w0 - w1
            inside = ~done & (w0 >= -1e-9) & (w1 >= -1e-9) & (w2 >= -1e-9) & np.isfinite(d)
            z[inside] = (w0 * a[:, 2] + w1 * b[:, 2] + w2 * c[:, 2])[inside]
            done |= inside
        return z


def lane_points(route, offset_m, step=STEP_M):
    """Points XY des échantillons à `offset_m` de l'axe (gauche > 0) ; `offset_m` : nombre ou fonction de la station."""
    s, xy, fw = route
    st = np.arange(0.0, s[-1], step)
    cx = np.interp(st, s, xy[:, 0])
    cy = np.interp(st, s, xy[:, 1])
    fx = np.interp(st, s, fw[:, 0])
    fy = np.interp(st, s, fw[:, 1])
    n = np.hypot(fx, fy)
    fx, fy = fx / n, fy / n
    o = offset_m(st) if callable(offset_m) else offset_m
    return st, np.stack([cx - fy * o, cy + fx * o], axis=1)


def runs(valid, minimum):
    """Intervalles [i, j) de échantillons valides d'au moins `minimum` points."""
    edge = np.diff(np.concatenate([[0], valid.astype(np.int8), [0]]))
    starts, ends = np.where(edge == 1)[0], np.where(edge == -1)[0]
    return [(a, b) for a, b in zip(starts, ends) if b - a >= minimum]


def fill_gaps(z, longest):
    """Interpole linéairement les trous de maillage d'au plus `longest` échantillons ; les plus longs restent NaN (coupent les fenêtres)."""
    z = z.copy()
    bad = ~np.isfinite(z)
    if not bad.any() or bad.all():
        return z
    idx = np.arange(len(z))
    filled = np.interp(idx, idx[~bad], z[~bad])
    edge = np.diff(np.concatenate([[0], bad.astype(np.int8), [0]]))
    for a, b in zip(np.where(edge == 1)[0], np.where(edge == -1)[0]):
        if b - a <= longest and a > 0 and b < len(z):
            z[a:b] = filled[a:b]
    return z


def psd_windows(station, z, step=STEP_M, window_m=WINDOW_M):
    """Pour chaque fenêtre de `window_m` sans trou : (station moyenne, fréquences, G_d). Pente lente retirée par filtre gaussien."""
    n = int(round(window_m / step))
    z = fill_gaps(z, int(round(MAX_GAP_M / step)))
    out = []
    taper = np.hanning(n)
    scale = 2.0 * step / np.sum(taper ** 2)
    freq = np.fft.rfftfreq(n, step)
    for a, b in runs(np.isfinite(z), n):
        seg = z[a:b]
        seg = seg - gaussian_filter1d(seg, HIGH_PASS_SIGMA_M / step, mode="nearest")
        for i in range(0, len(seg) - n + 1, n // 2):
            w = seg[i:i + n]
            w = w - np.polyval(np.polyfit(np.arange(n), w, 1), np.arange(n))
            g = scale * np.abs(np.fft.rfft(w * taper)) ** 2
            out.append((station[a + i + n // 2], freq, g))
    return out


def band_rms(freq, g):
    """RMS (m) de la densité g par bande de longueur d'onde (somme sur les raies, rectangle)."""
    df = freq[1] - freq[0]
    result = []
    for lo, hi in BANDS:
        m = (freq >= 1.0 / hi) & (freq < 1.0 / lo)
        result.append(float(np.sqrt(g[m].sum() * df)) if m.any() else 0.0)
    return result


def iso_g0(freq, g):
    """G_d(n0) équivalent : moyenne de G_d(n)(n/n0)^2 sur 3-30 m (pente -2 de la loi ISO)."""
    m = (freq >= 1.0 / 30.0) & (freq < 1.0 / 3.0)
    return float(np.mean(g[m] * (freq[m] / N0) ** 2)) if m.any() else float("nan")


def iso_class(g0):
    if not np.isfinite(g0):
        return "?"
    for name, limit in ISO_CLASS_LIMITS:
        if g0 < limit:
            return name
    return ">H"


def target_rms(g0):
    """RMS (m) par bande de la loi ISO G_d(n) = G0 (n/n0)^-2 : sigma^2 = G0 n0^2 (lambda_haut - lambda_bas)."""
    return [float(np.sqrt(g0 * N0 ** 2 * (hi - lo))) for lo, hi in BANDS]


def coverage(long_edge_m):
    """Bande contenue (lambda_bas >= 4 h), partielle (lambda_haut > 2 h) ou absente, h = arête médiane du maillage."""
    result = []
    for lo, hi in BANDS:
        result.append("contenue" if lo >= 4 * long_edge_m else "partielle" if hi > 2 * long_edge_m else "absente")
    return result


def asphalt_extents(mesh, route, spacing=10.0, step=0.25, reach=25.0):
    """Stations, étendue d'asphalte continu à gauche et à droite de l'axe (m, positifs). La fin de l'asphalte est 2 m sans triangle."""
    s, xy, fw = route
    stations = np.arange(0.0, s[-1], spacing)
    offsets = np.arange(0.0, reach, step)
    width = int(2.0 / step)
    left, right = [], []
    for st in stations:
        cx, cy = np.interp(st, s, xy[:, 0]), np.interp(st, s, xy[:, 1])
        fx, fy = np.interp(st, s, fw[:, 0]), np.interp(st, s, fw[:, 1])
        n = np.hypot(fx, fy)
        fx, fy = fx / n, fy / n
        for sign, out in ((1.0, left), (-1.0, right)):
            pts = np.stack([cx - fy * sign * offsets, cy + fx * sign * offsets], axis=1)
            miss = ~np.isfinite(mesh.height(pts, k=6))
            run = np.convolve(miss.astype(int), np.ones(width, int), mode="valid") == width
            out.append(offsets[np.argmax(run)] if run.any() else reach)
    return stations, np.array(left), np.array(right)


def smooth(values, window=9):
    """Médiane glissante (bords répétés)."""
    half = window // 2
    padded = np.concatenate([np.full(half, values[0]), values, np.full(half, values[-1])])
    return np.array([np.median(padded[i:i + window]) for i in range(len(values))])


def analyse(stage_dir, section_m=0.0, g0_target=None):
    stage_dir = Path(stage_dir)
    verts, faces, material = read_terrain(stage_dir / "terrain.bin")
    mesh = Mesh(verts, faces, material)
    route = read_route(stage_dir / "route.json")
    long_edge, short_edge = mesh.edge_near(route[1], 8.0)
    length = float(route[0][-1])
    ext_s, ext_left, ext_right = asphalt_extents(mesh, route)
    ext_left, ext_right = smooth(ext_left), smooth(ext_right)
    # Au-delà de WIDE_ASPHALT_M (places, paddock, rue ouverte) le milieu de l'asphalte n'est plus la voie : l'axe de la route sert de repère.
    narrow = (ext_left + ext_right > 2 * TRACK_OFFSET_M + 1.0) & (ext_left + ext_right <= WIDE_ASPHALT_M)
    centre = np.where(narrow, (ext_left - ext_right) / 2.0, 0.0)
    centre_of = lambda st: np.interp(st, ext_s, centre)  # noqa: E731
    lanes = {}
    for name, delta in (("gauche", TRACK_OFFSET_M), ("axe", 0.0), ("droite", -TRACK_OFFSET_M)):
        st, pts = lane_points(route, lambda x, d=delta: centre_of(x) + d)
        lanes[name] = (st, mesh.height(pts))
    erode = lambda a: np.array([a[max(0, i - 1):i + 2].min() for i in range(len(a))])  # noqa: E731
    report = {"stage": stage_dir.name,
              "lateral": {"stationsMeters": [round(float(x), 1) for x in ext_s[::2]],
                          "minOffsetMeters": [round(float(-x + LATERAL_MARGIN_M), 2) for x in erode(ext_right)[::2]],
                          "maxOffsetMeters": [round(float(x - LATERAL_MARGIN_M), 2) for x in erode(ext_left)[::2]]},
              "asphaltWidthMeters": {"p10": float(np.percentile(ext_left + ext_right, 10)), "median": float(np.median(ext_left + ext_right))}, "lengthMeters": length, "triangles": int(len(mesh.tri)),
              "meshLongEdgeMeters": long_edge, "meshShortEdgeMeters": short_edge, "coverage": dict(zip(BAND_NAMES, coverage(long_edge))),
              "lanes": {}, "sections": []}
    sections = max(1, int(round(length / section_m))) if section_m > 0 else 1
    size = length / sections
    for name, (st, z) in lanes.items():
        windows = psd_windows(st, z)
        report["lanes"][name] = {"holesFraction": float(np.mean(~np.isfinite(z))), "windows": len(windows)}
        if not windows:
            continue
        stations = np.array([w[0] for w in windows])
        g_all = np.array([w[2] for w in windows])
        freq = windows[0][1]
        gm = g_all.mean(axis=0)
        report["lanes"][name].update(bandRmsMeters=dict(zip(BAND_NAMES, band_rms(freq, gm))), g0=iso_g0(freq, gm), isoClass=iso_class(iso_g0(freq, gm)))
        if name == "axe" or (name != "axe" and "axe" not in lanes):
            continue
        # sections : moyenne des deux traces
        for k in range(sections):
            m = (stations >= k * size) & (stations < (k + 1) * size)
            if m.any():
                report["sections"].append({"lane": name, "k": k, "g": g_all[m].mean(axis=0), "freq": freq})
    # fusion des sections des deux traces
    merged = []
    for k in range(sections):
        gs = [s["g"] for s in report["sections"] if s["k"] == k]
        if not gs:
            merged.append({"fromStation": round(k * size, 1), "toStation": round((k + 1) * size, 1), "meshData": False})
            continue
        freq = next(s["freq"] for s in report["sections"] if s["k"] == k)
        g = np.mean(gs, axis=0)
        entry = {"fromStation": round(k * size, 1), "toStation": round((k + 1) * size, 1), "meshData": True,
                 "bandRmsMeters": dict(zip(BAND_NAMES, band_rms(freq, g))), "g0": iso_g0(freq, g), "isoClass": iso_class(iso_g0(freq, g))}
        if g0_target:
            tr = target_rms(g0_target)
            # Une bande que le maillage contient déjà n'est jamais complétée : seules les bandes partielles ou absentes le sont.
            entry["complementRmsMeters"] = {n: (0.0 if c == "contenue" else float(np.sqrt(max(0.0, t * t - r * r))))
                                            for n, t, r, c in zip(BAND_NAMES, tr, band_rms(freq, g), coverage(long_edge))}
        merged.append(entry)
    report["sections"] = merged
    if g0_target:
        report["targetRmsMeters"] = dict(zip(BAND_NAMES, target_rms(g0_target)))
        report["targetG0"] = g0_target
    return report


def print_report(r):
    print(f"{r['stage']} : {r['lengthMeters']:.0f} m, {r['triangles']} triangles d'asphalte, arête médiane longue {r['meshLongEdgeMeters']:.2f} m, courte {r['meshShortEdgeMeters']:.2f} m")
    print(f"  largeur d'asphalte : médiane {r['asphaltWidthMeters']['median']:.1f} m, 10e centile {r['asphaltWidthMeters']['p10']:.1f} m")
    print("  bandes (m) : " + ", ".join(f"{n} {c}" for n, c in r["coverage"].items()))
    for name, lane in r["lanes"].items():
        if "bandRmsMeters" not in lane:
            print(f"  {name:7s} aucune fenêtre sans trou ({lane['holesFraction'] * 100:.0f} % de trous)")
            continue
        rms = "  ".join(f"{n} m {v * 1000:6.3f} mm" for n, v in lane["bandRmsMeters"].items())
        print(f"  {name:7s} trous {lane['holesFraction'] * 100:4.1f} %  RMS {rms}  G0 {lane['g0'] * 1e6:8.2f}e-6 m3  ISO {lane['isoClass']}")
    if "targetRmsMeters" in r:
        print("  cible ISO (G0 {:.0f}e-6) RMS : ".format(r["targetG0"] * 1e6) + "  ".join(f"{n} {v * 1000:.2f} mm" for n, v in r["targetRmsMeters"].items()))
    for s in r["sections"]:
        if not s["meshData"]:
            print(f"  tronçon {s['fromStation']:.0f}-{s['toStation']:.0f} : sans donnée")
            continue
        rms = " ".join(f"{v * 1000:.3f}" for v in s["bandRmsMeters"].values())
        extra = ("  complément mm : " + " ".join(f"{v * 1000:.2f}" for v in s["complementRmsMeters"].values())) if "complementRmsMeters" in s else ""
        print(f"  tronçon {s['fromStation']:.0f}-{s['toStation']:.0f} : RMS mm {rms}  ISO {s['isoClass']}{extra}")


# Relief irrégulier : par circuit, (longueur de modulation m, profondeur) et (hauteur minimale, maximale) des plaques en mm. Estimations d'après le caractère
# connu de la chaussée (Sebring : béton très bosselé ; Long Beach : rue rapiécée ; Daytona et Road Atlanta : asphalte lisse), sans mesure.
RELIEF_PARAMS = {
    "sebring": {"variation": (90.0, 0.9), "height_mm": (1.0, 6.0)},
    "long_beach": {"variation": (60.0, 1.0), "height_mm": (1.5, 7.0)},
    "daytona": {"variation": (250.0, 0.6), "height_mm": (0.8, 3.5)},
    "road_atlanta": {"variation": (150.0, 0.7), "height_mm": (1.0, 4.0)},
}
DEFAULT_RELIEF_PARAMS = {"variation": (120.0, 0.7), "height_mm": (1.0, 4.0)}
RIBBON_KINDS = ("patch", "manhole")  # `joint` n'est jamais lu : slabs.json porte déjà les joints de dalles (Sebring)
MIN_PATCH_M = 0.3


def lateral_limits(lateral, station):
    """Décalages minimal et maximal de la bande de relief à `station` (interpolation linéaire, comme RoadProfileField)."""
    st = lateral["stationsMeters"]
    return (float(np.interp(station, st, lateral["minOffsetMeters"])), float(np.interp(station, st, lateral["maxOffsetMeters"])))


def patch_height_mm(rng, kind, bounds):
    """Hauteur signée (mm) d'une plaque : module en u² entre les bornes, plus souvent en creux pour un tampon (70 %)."""
    magnitude = bounds[0] + (bounds[1] - bounds[0]) * rng.random() ** 2
    negative = rng.random() < (0.7 if kind == "manhole" else 0.5)
    return round(-magnitude if negative else magnitude, 1)


def make_patch(rng, kind, s0, s1, o0, o1, lateral, bounds, placement, length):
    """Plaque bornée à la chaussée et à la piste, ou None (trop petite, hors bande, à cheval sur la ligne)."""
    if s0 < 0.5 or s1 > length - 0.5:
        return None
    lo, hi = lateral_limits(lateral, 0.5 * (s0 + s1))
    o0, o1 = max(o0, lo), min(o1, hi)
    if s1 - s0 < MIN_PATCH_M or o1 - o0 < MIN_PATCH_M:
        return None
    ramp = round(min(0.05 + 0.15 * rng.random(), 0.4 * min(s1 - s0, o1 - o0)), 2)
    return {"stationMeters": round(s0, 2), "lengthMeters": round(s1 - s0, 2), "minOffsetMeters": round(o0, 2), "maxOffsetMeters": round(o1, 2),
            "heightMillimeters": patch_height_mm(rng, kind, bounds), "rampMeters": ramp, "placement": placement}


def ribbon_patches(stage_dir, length, lateral, seed, bounds):
    """Plaques d'après les rubans `patch` et `manhole` de ribbons.json (position et emprise réelles du rapiéçage dessiné). Une trace à cheval sur la ligne est écartée."""
    path = Path(stage_dir) / "ribbons.json"
    if not path.is_file():
        return []
    rng = random.Random(seed * 1000003 + 17)
    patches = []
    for ribbon in json.loads(path.read_text(encoding="utf-8"))["ribbons"]:
        if ribbon["kind"] not in RIBBON_KINDS or not ribbon.get("road"):
            continue
        pts = np.array(ribbon["road"], dtype=float)
        st, off = pts[:, 0], pts[:, 1]
        if st.max() - st.min() > length / 2:  # trace qui franchit la ligne : on la déplie, puis on l'écarte si elle dépasse
            st = np.where(st < length / 2, st + length, st)
        half = 0.5 * float(ribbon["widthMeters"])
        along, across = st.max() - st.min(), off.max() - off.min()
        if along >= across:
            s0, s1, o0, o1 = st.min(), st.max(), off.min() - half, off.max() + half
        else:
            s0, s1, o0, o1 = st.min() - half, st.max() + half, off.min(), off.max()
        patch = make_patch(rng, ribbon["kind"], s0, s1, o0, o1, lateral, bounds, "ribbons", length)
        if patch:
            patches.append(patch)
    return sorted(patches, key=lambda p: p["stationMeters"])


def seeded_patches(length, lateral, seed, bounds):
    """Sans rubans : un rapiéçage tous les 180 m environ et un raccord transversal (pleine largeur, 0,6 à 2 m) tous les 700 m, placés par graine (« estimation »)."""
    rng = random.Random(seed * 1000003 + 29)
    patches = []
    for _ in range(max(1, round(length / 180.0))):
        s0 = rng.uniform(5.0, length - 12.0)
        lo, hi = lateral_limits(lateral, s0)
        width = rng.uniform(1.0, 2.5)
        centre = rng.uniform(lo + 0.5 * width, hi - 0.5 * width) if hi - lo > width else 0.5 * (lo + hi)
        patch = make_patch(rng, "patch", s0, s0 + rng.uniform(1.5, 6.0), centre - 0.5 * width, centre + 0.5 * width, lateral, bounds, "estimation", length)
        if patch:
            patches.append(patch)
    for _ in range(max(1, round(length / 700.0))):
        s0 = rng.uniform(5.0, length - 5.0)
        lo, hi = lateral_limits(lateral, s0)
        patch = make_patch(rng, "patch", s0, s0 + rng.uniform(0.6, 2.0), lo, hi, lateral, bounds, "estimation", length)
        if patch:
            patches.append(patch)
    return sorted(patches, key=lambda p: p["stationMeters"])


def add_relief(profile, stage_dir, length):
    """Ajoute `variation` et `patches` à un profil (amplitudes par tronçon inchangées) ; met à jour `source`."""
    params = RELIEF_PARAMS.get(Path(stage_dir).name, DEFAULT_RELIEF_PARAMS)
    wavelength, depth = params["variation"]
    patches = ribbon_patches(stage_dir, length, profile["lateral"], profile["seed"], params["height_mm"])
    origin = "positions lues dans ribbons.json (rubans patch et manhole, joints exclus : déjà dans slabs.json)"
    if not patches:
        patches = seeded_patches(length, profile["lateral"], profile["seed"], params["height_mm"])
        origin = "positions tirées d'une graine (estimation, aucun ruban de réparation)"
    profile["variation"] = {"wavelengthMeters": wavelength, "depth": depth}
    profile["patches"] = patches
    note = f" ; relief irrégulier : modulation d'intensité et hauteurs des {len(patches)} plaques estimées sans mesure, {origin}"
    profile["source"] = profile["source"].split(" ; relief irrégulier")[0] + note
    return profile


def route_length(stage_dir):
    return float(read_route(Path(stage_dir) / "route.json")[0][-1])


def profile_json(report, g0_target):
    """road_profile.json : amplitudes efficaces complémentaires par tronçon (mm -> m, arrondies à 0,01 mm)."""
    sections = []
    for s in report["sections"]:
        amp = s.get("complementRmsMeters") if s["meshData"] else None
        if amp is None:  # tronçon sans donnée de maillage : cible entière des bandes non contenues
            amp = {n: (0.0 if c == "contenue" else v) for (n, v), c in zip(report["targetRmsMeters"].items(), report["coverage"].values())}
        sections.append({"fromStationMeters": s["fromStation"], "toStationMeters": s["toStation"],
                         "amplitudesMeters": [round(amp[n], 5) for n in BAND_NAMES]})
    return {"schemaVersion": 1, "estimation": True,
            "source": f"road_spectrum.py : complément à G_d(n0)={g0_target * 1e6:.0f}e-6 m3 (ISO 8608), estimation sans mesure de la chaussée réelle",
            "fadeMeters": 1.0, "lateral": report["lateral"], "transitionMeters": 60.0,
            "seed": int(sum(ord(c) for c in report["stage"]) * 7919), "sections": sections}


def compact_json(data):
    """JSON indenté dont les tableaux de nombres tiennent sur une ligne."""
    text = json.dumps(data, indent=2, ensure_ascii=False)
    text = re.sub(r'\{\s*\n\s+("stationMeters"[^{}]*?)\n\s*\}', lambda m: "{" + re.sub(r"\n\s+", " ", m.group(1)) + "}", text)  # une plaque par ligne
    return re.sub(r"\[\s+(-?[\d.eE+-]+(?:,\s+-?[\d.eE+-]+)*)\s+\]", lambda m: "[" + re.sub(r",\s+", ", ", m.group(1)) + "]", text) + "\n"


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("stage", help="identifiant de la spéciale (content/stages/<id>) ou chemin du dossier")
    p.add_argument("--section-m", type=float, default=0.0, help="longueur des tronçons du détail (0 : un seul)")
    p.add_argument("--target-g0", type=float, default=None, help="G_d(n0) visé en m^3 pour calculer le complément")
    p.add_argument("--emit", help="écrit le rapport JSON")
    p.add_argument("--augment-profile", action="store_true", help="ajoute variation et patches au road_profile.json existant de la spéciale (amplitudes par tronçon inchangées) ; sans analyse du maillage")
    p.add_argument("--emit-profile", help="écrit un road_profile.json (estimation) d'après le complément ; exige --target-g0 et --section-m")
    args = p.parse_args(argv)
    d = Path(args.stage)
    if not d.is_dir():
        d = ROOT / "content" / "stages" / args.stage
    if args.augment_profile:
        target = d / "road_profile.json"
        profile = json.loads(target.read_text(encoding="utf-8"))
        add_relief(profile, d, route_length(d))
        target.write_text(compact_json(profile), encoding="utf-8", newline="\n")
        print(f"{d.name} : {len(profile['patches'])} plaques, variation {profile['variation']}")
        return 0
    report = analyse(d, args.section_m, args.target_g0)
    print_report(report)
    if args.emit:
        Path(args.emit).write_text(json.dumps(report, indent=1, ensure_ascii=False), encoding="utf-8")
    if args.emit_profile:
        if not args.target_g0:
            p.error("--emit-profile exige --target-g0")
        Path(args.emit_profile).write_text(compact_json(add_relief(profile_json(report, args.target_g0), d, report["lengthMeters"])), encoding="utf-8", newline="\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
