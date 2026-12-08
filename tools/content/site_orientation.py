#!/usr/bin/env python
"""Recalage d'une speciale sur OpenStreetMap : relevement du nord et position du site.

Voir docs/plans/archives/87-heure-date-ciel/contrat-site.md. Rejouable sans reseau depuis
tools/content/cache/osm/<id>.geojson ; --fetch remplit le cache (Overpass, altitude).
"""
import argparse, json, math, sys, time, urllib.parse, urllib.request
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
CACHE = Path(__file__).resolve().parent / "cache" / "osm"
STAGES = ROOT / "content" / "stages"
EARTH_R = 6371008.8
MAX_RESIDUAL_M = 15.0
UA = {"User-Agent": "RacingGame-tools"}
OVERPASS = ["https://overpass-api.de/api/interpreter", "https://overpass.kumi.systems/api/interpreter"]
DEFAULTS = {  # valeurs de depart du contrat
    "daytona": (29.1852, -81.0705, 10, "America/New_York"),
    "sebring": (27.4544, -81.3483, 20, "America/New_York"),
    "road_atlanta": (34.1500, -83.8130, 290, "America/New_York"),
    "long_beach": (33.7650, -118.1890, 5, "America/Los_Angeles"),
    "imola_2024": (44.3439, 11.7167, 40, "Europe/Rome"),
}


def project(lat, lon, lat0, lon0):
    """Equirectangulaire local : (est, nord) en metres."""
    lat = np.asarray(lat, float); lon = np.asarray(lon, float)
    e = np.radians(lon - lon0) * math.cos(math.radians(lat0)) * EARTH_R
    n = np.radians(lat - lat0) * EARTH_R
    return np.stack([e, n], axis=-1)


def unproject(e, n, lat0, lon0):
    return (lat0 + math.degrees(n / EARTH_R),
            lon0 + math.degrees(e / (EARTH_R * math.cos(math.radians(lat0)))))


def rot(a_deg):
    """Matrice monde (x,y) -> (est,nord) pour un relevement a de +X."""
    a = math.radians(a_deg)
    return np.array([[math.sin(a), -math.cos(a)], [math.cos(a), math.sin(a)]])


def load_route(stage):
    frames = json.loads((STAGES / stage / "route.json").read_text(encoding="utf-8"))["frames"]
    return (np.array([[f["center"]["x"], f["center"]["y"]] for f in frames]),
            np.array([[f["forward"]["x"], f["forward"]["y"]] for f in frames]))


def load_osm(path):
    gj = json.loads(Path(path).read_text(encoding="utf-8"))
    return [np.array([[c[1], c[0]] for c in ft["geometry"]["coordinates"]])
            for ft in gj["features"] if ft["geometry"]["type"] == "LineString"]


def nearest_on_segments(pts, a, b):
    """Point le plus proche de chaque pt sur l'ensemble des segments [a,b]."""
    d = b - a
    l2 = np.maximum((d * d).sum(1), 1e-12)
    out = np.empty_like(pts); idx = np.empty(len(pts), int)
    for s in range(0, len(pts), 256):
        p = pts[s:s + 256]
        t = np.clip(((p[:, None, :] - a[None]) * d[None]).sum(2) / l2[None], 0, 1)
        q = a[None] + t[..., None] * d[None]
        dist = ((p[:, None, :] - q) ** 2).sum(2)
        k = dist.argmin(1)
        out[s:s + 256] = q[np.arange(len(p)), k]; idx[s:s + 256] = k
    return out, idx


def icp(route, a, b, start_deg, iters=50, step=6, shift=(0.0, 0.0), t0=None):
    sub = route[::step]
    R = rot(start_deg)
    t = (np.concatenate([a, b]).mean(0) - R @ sub.mean(0) + shift) if t0 is None else t0
    for _ in range(iters):
        cur = sub @ R.T + t
        q, _ = nearest_on_segments(cur, a, b)
        d = np.linalg.norm(q - cur, axis=1)
        keep = d <= np.quantile(d, 0.9)  # insensible aux voies annexes
        p, qq = sub[keep], q[keep]
        pc, qc = p.mean(0), qq.mean(0)
        U, _, Vt = np.linalg.svd((p - pc).T @ (qq - qc))
        M = Vt.T @ U.T
        if np.linalg.det(M) < 0:
            Vt[-1] *= -1; M = Vt.T @ U.T
        R = M; t = qc - R @ pc
    return R, t


def residual(route, R, t, a, b):
    cur = route[::2] @ R.T + t
    q, _ = nearest_on_segments(cur, a, b)
    return float(np.linalg.norm(q - cur, axis=1).mean())


def _seg(ways, lat0, lon0):
    a_pts, b_pts = [], []
    for w in ways:
        xy = project(w[:, 0], w[:, 1], lat0, lon0)
        a_pts.append(xy[:-1]); b_pts.append(xy[1:])
    return np.concatenate(a_pts), np.concatenate(b_pts)


def solve(route, a, b):
    """36 angles (tous les 10 deg) x 9 decalages (+-250 m) en depart ; les 3 meilleurs
    sont raffines (50 iterations, pas fin)."""
    coarse = []
    for s in range(0, 360, 10):
        for dx in (-250.0, 0.0, 250.0):
            for dy in (-250.0, 0.0, 250.0):
                R, t = icp(route, a, b, s, iters=10, step=24, shift=(dx, dy))
                coarse.append((residual(route, R, t, a, b), R, t))
    coarse.sort(key=lambda r: r[0])
    best = None
    for _, R0, t0 in coarse[:3]:
        ang0 = math.degrees(math.atan2(R0[0, 0], R0[1, 0]))
        R, t = icp(route, a, b, ang0, iters=50, step=3, t0=t0)
        r = residual(route, R, t, a, b)
        if best is None or r < best[0]:
            best = (r, R, t)
    r, R, t = best
    return math.degrees(math.atan2(R[0, 0], R[1, 0])) % 360.0, t, r


def fit(stage, osm_path, lat0, lon0):
    ways = load_osm(osm_path)
    route, fwd = load_route(stage)
    ang, t, res = solve(route, *_seg(ways, lat0, lon0))
    c = rot(ang) @ route.mean(0) + t  # centre du trace en (est,nord)
    lat0, lon0 = unproject(c[0], c[1], lat0, lon0)  # site recentre sur le trace
    ang, t, res = solve(route, *_seg(ways, lat0, lon0))
    return ang, res, lat0, lon0, (route, fwd, ways, t)


def straight_check(ang, lat0, lon0, aux):
    """Releve de la ligne droite des stands (station 0) : route recalee vs segment OSM."""
    route, fwd, ways, t = aux
    R = rot(ang)
    p = route[0] @ R.T + t
    d = R @ fwd[0]
    brg_route = math.degrees(math.atan2(d[0], d[1])) % 360
    a, b = _seg(ways, lat0, lon0)
    q, k = nearest_on_segments(p[None], a, b)
    sd = b[k[0]] - a[k[0]]
    brg_osm = math.degrees(math.atan2(sd[0], sd[1])) % 360
    diff = abs((brg_route - brg_osm + 90) % 180 - 90)  # modulo 180 (sens du segment OSM libre)
    return brg_route, brg_osm, diff


# --- reseau (uniquement avec --fetch) ---------------------------------------
def _get(url, data=None):
    req = urllib.request.Request(url, data=data, headers=UA)
    with urllib.request.urlopen(req, timeout=120) as r:
        return r.read()


# Circuit urbain : le trace n'est pas balise raceway, on prend les voies nommees du parcours.
STREET_NAMES = {"long_beach": "Shoreline|Seaside|Pine Avenue|Pacific Avenue|Linden Avenue|Harbor Scenic|Queens"}
STREET_RADIUS_M = 900


def fetch(stage, lat, lon):
    CACHE.mkdir(parents=True, exist_ok=True)
    if stage in STREET_NAMES:
        sel = f'way["highway"]["name"~"({STREET_NAMES[stage]})"](around:{STREET_RADIUS_M},{lat},{lon})'
        sel = f'(way["highway"="raceway"](around:3000,{lat},{lon});{sel};)'
    else:
        sel = f'way["highway"="raceway"](around:3000,{lat},{lon})'
    q = f'[out:json][timeout:90];{sel};out geom;'
    body = urllib.parse.urlencode({"data": q}).encode()
    last = None
    for attempt in range(8):
        try:
            raw = _get(OVERPASS[attempt % len(OVERPASS)], body)
            data = json.loads(raw)
            break
        except Exception as e:  # reessai avec attente croissante
            last = e; time.sleep(5 * (attempt + 1))
    else:
        raise SystemExit(f"Overpass indisponible : {last}")
    feats = [{"type": "Feature",
              "properties": {"osmWayId": el["id"], **el.get("tags", {})},
              "geometry": {"type": "LineString",
                           "coordinates": [[p["lon"], p["lat"]] for p in el["geometry"]]}}
             for el in data["elements"] if el["type"] == "way" and "geometry" in el]
    (CACHE / f"{stage}.geojson").write_text(
        json.dumps({"type": "FeatureCollection", "features": feats}, indent=1), encoding="utf-8")
    return len(feats)


def fetch_elevation(stage, lat, lon):
    srcs = [
        (f"https://api.open-meteo.com/v1/elevation?latitude={lat:.5f}&longitude={lon:.5f}",
         lambda d: d["elevation"][0], "Open-Meteo Elevation API (Copernicus DEM GLO-90)"),
        (f"https://api.opentopodata.org/v1/srtm30m?locations={lat:.5f},{lon:.5f}",
         lambda d: d["results"][0]["elevation"], "OpenTopoData API (SRTM 30 m)"),
        (f"https://api.open-elevation.com/api/v1/lookup?locations={lat:.5f},{lon:.5f}",
         lambda d: d["results"][0]["elevation"], "Open-Elevation API (SRTM)"),
    ]
    for url, pick, name in srcs:
        for _ in range(3):
            try:
                h = pick(json.loads(_get(url)))
            except Exception:
                time.sleep(3); continue
            (CACHE / f"{stage}.elevation.json").write_text(json.dumps(
                {"elevationM": h, "source": name, "latitudeDeg": round(lat, 5),
                 "longitudeDeg": round(lon, 5)}, indent=1), encoding="utf-8")
            return
    print("altitude : aucune source joignable, valeur de depart conservee")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", required=True)
    ap.add_argument("--osm", help="GeoJSON (defaut : cache)")
    ap.add_argument("--write", action="store_true")
    ap.add_argument("--fetch", action="store_true", help="remplit le cache OSM et altitude (reseau)")
    a = ap.parse_args()
    lat0, lon0, alt, tz = DEFAULTS[a.stage]
    site_path = STAGES / a.stage / "site.json"
    if site_path.exists():
        s = json.loads(site_path.read_text(encoding="utf-8"))
        lat0, lon0, alt, tz = s["latitudeDeg"], s["longitudeDeg"], s["altitudeM"], s["timeZone"]
    osm = Path(a.osm) if a.osm else CACHE / f"{a.stage}.geojson"
    if a.fetch:
        print("ways OSM :", fetch(a.stage, lat0, lon0))
    ang, res, lat, lon, aux = fit(a.stage, osm, lat0, lon0)
    if a.fetch:
        fetch_elevation(a.stage, lat, lon)
    ev = CACHE / f"{a.stage}.elevation.json"
    what = ("highway=raceway et voies nommees du parcours" if a.stage in STREET_NAMES
            else "highway=raceway")
    sources = [f"OpenStreetMap {what}, cache tools/content/cache/osm/{a.stage}.geojson (ODbL)"]
    if ev.exists():
        e = json.loads(ev.read_text(encoding="utf-8"))
        alt = round(e["elevationM"]); sources.append(e["source"])
    else:
        sources.append("altitude : valeur de depart du contrat (non verifiee)")
    out = {"schemaVersion": 1, "latitudeDeg": round(lat, 5), "longitudeDeg": round(lon, 5),
           "altitudeM": alt, "timeZone": tz, "northBearingOfXDeg": round(ang % 360, 2),
           "fitResidualM": round(res, 2), "sources": sources}
    br, bo, diff = straight_check(ang, lat, lon, aux)
    print(json.dumps(out, indent=2))
    print(f"ligne droite (station 0) : route {br:.1f} deg, OSM {bo:.1f} deg, ecart {diff:.1f} deg")
    if a.write:
        site_path.write_text(json.dumps(out, indent=2) + "\n", encoding="utf-8")
    return 1 if res > MAX_RESIDUAL_M else 0


if __name__ == "__main__":
    sys.exit(main())
