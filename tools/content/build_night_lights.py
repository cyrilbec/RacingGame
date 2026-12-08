#!/usr/bin/env python
"""Genere content/stages/<id>/night_lights.json (contrat-eclairage-circuits.md).

OSM (lampadaires, mats, projecteurs) par Overpass, reponses en cache dans
tools/content/cache/osm/<id>.lights.json ; --fetch remplit le cache (reseau). Sans source OSM
exploitable, les positions sont estimees le long des voies (tous les 30 m) et marquees estimated.
Rejouable sans reseau : python -I tools/content/build_night_lights.py [--stage id]
"""
import argparse, json, math, sys, time, urllib.parse, urllib.request
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import site_orientation as so

ROOT, CACHE, STAGES = so.ROOT, so.CACHE, so.STAGES
UA = {"User-Agent": "RacingGame-tools"}
MAX_LIGHTS = 48  # plafond Godot (visibles) ; <= 128 Unreal
RADIUS = {"daytona": 2500, "sebring": 3000, "road_atlanta": 2500, "long_beach": 1500, "imola_2024": 2500}

MATERIALS = {
    "daytona": [
        {"match": "(?i)^(obj_dayt_light_spot_00[12]|obj_dayt_light_spot_orange_rod)(_diff|_LIT)?$", "luminanceNits": 20000, "colorK": 4500, "litFraction": 1.0},
        {"match": "(?i)^(sing_dayt_[a-z0-9_]+|sign_dayt_[a-z0-9_]+|BILLBOARD_SHEETS)$", "luminanceNits": 120, "colorK": 5000, "litFraction": 0.8},
        {"match": "(?i)^bldg_dayt_(pit_001_glass|airport_001_glass(wall|tile)_001|iscorp_001_glass)_diff$", "luminanceNits": 150, "colorK": 3500, "litFraction": 0.5},
    ],
    "sebring": [
        {"match": "(?i)^SEBRING_HOTELWINDOWS_", "luminanceNits": 150, "colorK": 3500, "litFraction": 0.5},
        {"match": "(?i)^(SEBRING_PORTABLELIGHTS_|navlights)", "luminanceNits": 15000, "colorK": 4500, "litFraction": 1.0},
        {"match": "(?i)^(SEBRING_SCOREBOARD_|scoreboard)", "luminanceNits": 200, "colorK": 6000, "litFraction": 1.0},
    ],
    "road_atlanta": [
        {"match": "(?i)^ratl_windows$", "luminanceNits": 150, "colorK": 3500, "litFraction": 0.4},
        {"match": "(?i)^portablelight$", "luminanceNits": 15000, "colorK": 4500, "litFraction": 1.0},
        {"match": "(?i)^RATL_SIGNAGE_?[0-9]*$", "luminanceNits": 100, "colorK": 5000, "litFraction": 0.8},
    ],
    "long_beach": [
        {"match": "(?i)^(?!glass_02$|.*logo)((Second_Floor_bldg_lb_secd_bldgd[0-9]+_)?window.*|ShoreMallA1_windows)$", "luminanceNits": 180, "colorK": 3200, "litFraction": 0.6},
        {"match": "(?i)^.*_sign(_|[0-9])[a-z0-9_]*diff$", "luminanceNits": 250, "colorK": 5000, "litFraction": 0.8},
        {"match": "(?i)^(MaiTaiFront|AmericanFront|MotegiFront|PatronFront|TamiyaFront|AAAFront|Forza_Big|FirestoneFront|GEHLFront|KingTacoFront|ToyotaFront|front_Tecate|Forza_sIGN)$", "luminanceNits": 200, "colorK": 5500, "litFraction": 0.7},
    ],
    "imola_2024": [
        {"match": "(?i)^windows[.]", "luminanceNits": 150, "colorK": 3500, "litFraction": 0.4},
        {"match": "(?i)^(StartBridgeFrontPanel|Main_board)[.]", "luminanceNits": 200, "colorK": 6000, "litFraction": 1.0},
    ],
}


def _post(q):
    body = urllib.parse.urlencode({"data": q}).encode()
    last = None
    for a in range(8):
        try:
            req = urllib.request.Request(so.OVERPASS[a % 2], body, headers=UA)
            with urllib.request.urlopen(req, timeout=120) as r:
                return json.loads(r.read())
        except Exception as e:
            last = e; time.sleep(5 * (a + 1))
    raise SystemExit(f"Overpass indisponible : {last}")


def fetch(stage, lat, lon):
    r = RADIUS[stage]
    a = f"(around:{r},{lat},{lon})"
    q = (f'[out:json][timeout:90];(node["highway"="street_lamp"]{a};node["man_made"~"^(mast|floodlight)$"]{a};'
         f'node["light_source"]{a};way["man_made"~"^(mast|floodlight)$"]{a};node["tower:type"="lighting"]{a};);out center;')
    d = _post(q)
    els = []
    for e in d["elements"]:
        la, lo = (e["lat"], e["lon"]) if e["type"] == "node" else (e["center"]["lat"], e["center"]["lon"])
        els.append({"id": e["id"], "lat": la, "lon": lo, "tags": e.get("tags", {})})
    (CACHE / f"{stage}.lights.json").write_text(json.dumps({"elements": els}, indent=1), encoding="utf-8")
    return len(els)


def load_frame(stage):
    s = json.loads((STAGES / stage / "site.json").read_text(encoding="utf-8"))
    route, fwd = so.load_route(stage)
    R = so.rot(s["northBearingOfXDeg"])
    frames = json.loads((STAGES / stage / "route.json").read_text(encoding="utf-8"))["frames"]
    z = np.array([f["center"]["z"] for f in frames])
    return s, route, fwd, R, z


def to_iso(en, R, mean):
    return (np.asarray(en) @ R) + mean  # R^T applique aux lignes


def pit_lanes(ways_meta):
    return [i for i, m in enumerate(ways_meta) if "pit" in (m.get("name") or "").lower()]


def thin(pts, step):
    out = []
    for p in pts:
        if all(np.linalg.norm(p - q) >= step for q in out):
            out.append(p)
    return out


def along(poly, step):
    pts, acc, nxt = [], 0.0, 0.0
    for a, b in zip(poly[:-1], poly[1:]):
        l = float(np.linalg.norm(b - a))
        while nxt <= acc + l and l > 0:
            pts.append(a + (b - a) * ((nxt - acc) / l)); nxt += step
        acc += l
    return pts


def hull(points):
    pts = sorted(map(tuple, points))
    def cross(o, a, b): return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    lo, up = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0: up.pop()
        up.append(p)
    return np.array(lo[:-1] + up[:-1])


def build(stage):
    s, route, fwd, R, zs = load_frame(stage)
    mean = route.mean(0)
    lat0, lon0 = s["latitudeDeg"], s["longitudeDeg"]
    gj = json.loads((CACHE / f"{stage}.geojson").read_text(encoding="utf-8"))
    ways = [(np.array([[c[1], c[0]] for c in f["geometry"]["coordinates"]]), f["properties"]) for f in gj["features"]]
    iso_ways = [(to_iso(so.project(w[:, 0], w[:, 1], lat0, lon0), R, mean), m) for w, m in ways]

    def ground(p):
        return float(zs[np.argmin(np.linalg.norm(route - p, axis=1))])

    def route_dist(p):
        return float(np.min(np.linalg.norm(route - p, axis=1)))

    sources = ["OpenStreetMap (ODbL), cache tools/content/cache/osm/%s.geojson ; positions converties par content/stages/%s/site.json" % (stage, stage)]
    osm_nodes = []
    lp = CACHE / f"{stage}.lights.json"
    if lp.exists():
        els = json.loads(lp.read_text(encoding="utf-8"))["elements"]
        if els:
            en = so.project([e["lat"] for e in els], [e["lon"] for e in els], lat0, lon0)
            xy = to_iso(en, R, mean)
            osm_nodes = [(xy[i], els[i]["tags"]) for i in range(len(els)) if route_dist(xy[i]) < 400]
    lights, fixtures = [], []

    def add(group, p, h, candela, cone, k, rng, est, aim=None):
        pos = [round(float(p[0]), 2), round(float(p[1]), 2), round(ground(p) + h, 2)]
        d = aim if aim is not None else [0.0, 0.0, -1.0]
        l = {"group": group, "kind": "Spot", "position": pos, "direction": [round(x, 3) for x in d],
             "candela": candela, "outerConeDeg": cone, "colorK": k, "rangeM": rng, "castsShadows": False}
        if est: l["estimated"] = True
        lights.append(l)
        f = {"group": group, "position": pos, "sizeM": [0.6, 0.3], "luminanceNits": 20000, "colorK": k}
        if est: f["estimated"] = True
        fixtures.append(f)

    # 1. stands : voies "Pit" (OSM), projecteurs tous les 30 m, du cote oppose a la piste (estime)
    pit = [w for w, m in iso_ways if "pit" in (m.get("name") or "").lower()]
    pit_pts = []
    for w in pit:
        pit_pts += along(w, 30.0)
    pit_pts = thin(pit_pts, 25.0)
    budget_pit = 14 if stage != "long_beach" else 0
    step = max(1, len(pit_pts) // max(budget_pit, 1)) if pit_pts else 1
    for p in pit_pts[::step][:budget_pit]:
        add("pit", p, 9.0, 20000, 60, 4000, 60, True)
    # paddock : estime a 60 m des stands, 4 projecteurs
    if pit_pts and stage != "long_beach":
        c = np.mean(pit_pts, axis=0)
        n = np.array([0.0, 0.0])
        d = pit_pts[-1] - pit_pts[0]; d = d / max(np.linalg.norm(d), 1e-6)
        n = np.array([-d[1], d[0]])
        side = 1.0 if route_dist(c + n * 60) > route_dist(c - n * 60) else -1.0
        for i in range(-2, 2):
            add("paddock", c + side * n * 60 + d * i * 40, 10.0, 20000, 60, 4000, 60, True)

    # 2. lampadaires / mats OSM, regroupes en grappes de 40 m
    street = [(p, t) for p, t in osm_nodes if t.get("highway") == "street_lamp"]
    masts = [(p, t) for p, t in osm_nodes if t.get("highway") != "street_lamp"]
    if stage == "daytona":
        # anneau eclaire : mats le long du contour de l'ovale (enveloppe convexe du trace), tous les 160 m,
        # decales de 35 m vers l'exterieur (estime ; l'interieur reste sombre hors stands)
        h = hull(route[::5]); c = h.mean(0)
        pts = along(np.vstack([h, h[:1]]), 160.0)
        for p in pts[:MAX_LIGHTS - len(lights)]:
            u = (p - c) / max(np.linalg.norm(p - c), 1e-6)
            q = p + u * 35.0
            add("oval", q, 30.0, 150000, 45, 5000, 150, True, [-u[0] * 0.6, -u[1] * 0.6, -0.8])
        for p, t in masts[:6]:
            pass
    elif stage in ("sebring", "road_atlanta", "imola_2024"):
        pass  # stands et paddock seulement
    if stage == "long_beach":
        cand = [p for p, _ in street] + [p for p, _ in masts]
        est = False
        if len(cand) < 20:
            est = True
            cand = []
            for w, m in iso_ways:
                cand += along(w, 30.0)
        cand = thin(cand, 40.0)
        stepl = max(1, len(cand) // (MAX_LIGHTS - len(lights)))
        for p in cand[::stepl][:MAX_LIGHTS - len(lights)]:
            add("street", p, 9.0, 30000, 70, 3000, 70, est)
        # grappes OSM : une source par grappe de 40 m deja assuree par thin()
        sources.append("eclairage urbain : lampadaires OSM highway=street_lamp si present, sinon tous les 30 m le long des voies OSM du parcours (estime)")
    if stage == "daytona":
        sources.append("anneau : mats estimes sur l'enveloppe convexe du trace (photos de course de nuit NASCAR Daytona 500 Rolex 24 : anneau eclaire, interieur sombre hors stands)")
    sources.append("stands : projecteurs estimes tous les ~30 m le long de la voie OSM 'Pit Lane' (cote et hauteur non releves)")
    sources.append("materiaux : noms de content/stages/%s/materials_look.json%s" % (stage, " et horizon.json/dressing.json" if stage == "long_beach" else ""))
    lights = lights[:MAX_LIGHTS]; fixtures = fixtures[:MAX_LIGHTS]
    mats = [dict(m, estimated=True) for m in MATERIALS[stage]]
    return {"schemaVersion": 1, "lights": lights, "fixtures": fixtures, "emissiveMaterials": mats, "sources": sources}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage"); ap.add_argument("--fetch", action="store_true")
    a = ap.parse_args()
    for st in ([a.stage] if a.stage else list(RADIUS)):
        if a.fetch:
            s = json.loads((STAGES / st / "site.json").read_text(encoding="utf-8"))
            print(st, "elements OSM :", fetch(st, s["latitudeDeg"], s["longitudeDeg"]))
        out = build(st)
        (STAGES / st / "night_lights.json").write_text(json.dumps(out, indent=1) + "\n", encoding="utf-8")
        print(st, len(out["lights"]), "sources,", len(out["fixtures"]), "appareils")


if __name__ == "__main__":
    main()
