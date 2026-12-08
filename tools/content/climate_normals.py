#!/usr/bin/env python
"""Bloc `climate` des site.json (contrat-climat.md du plan 91), rejouable depuis le cache.

Telechargement : python -I tools/content/climate_normals.py --fetch (NOAA NCEI, User-Agent generique,
fichiers dans tools/content/cache/climate/). Sans option, lit le cache et ecrit les site.json.
Temperatures : NOAA en degres F, converties en degres C. rainDays : jours >= 1 mm, interpoles entre
les seuils NOAA 0,01 in (0,25 mm) et 0,10 in (2,5 mm) a 30 % du premier vers le second (1 mm).
"""
import csv, json, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CACHE = Path(__file__).resolve().parent / "cache" / "climate"
STAGES = ROOT / "content" / "stages"
URL = "https://www.ncei.noaa.gov/data/normals-monthly/1991-2020/access/{}.csv"
NOAA = "NOAA NCEI normales mensuelles 1991-2020, station {name} ({id}), cache tools/content/cache/climate/{id}.csv"

# circuit -> station NOAA (Sebring : Avon Park 2 W, a 30 km ; Road Atlanta : Gainesville GA, a 30 km)
STATIONS = {"daytona": "USW00012834", "sebring": "USC00080369",
            "road_atlanta": "USC00093621", "long_beach": "USW00023129"}

EST = "estimation : %s (aucune normale mensuelle publiee dans les fichiers NOAA/telechargeables retenus)"
# Series sans donnee telechargee : estimations d'apres les climatologies publiees (NCEI, AERONET).
ESTIM = {
    "daytona": dict(
        cloud=[.50, .48, .48, .42, .48, .62, .62, .62, .62, .52, .45, .48],
        fog=[3, 3, 3, 2, 1, .5, .5, 1, 1, 2, 2, 3],
        beta=[.05, .06, .07, .08, .09, .10, .10, .09, .08, .07, .05, .05]),
    "sebring": dict(
        cloud=[.48, .46, .46, .42, .48, .64, .66, .64, .62, .50, .44, .46],
        fog=[3, 2, 2, 1, 1, .5, .5, 1, 1, 1, 2, 3],
        beta=[.05, .06, .07, .08, .09, .10, .10, .09, .08, .07, .05, .05]),
    "road_atlanta": dict(
        cloud=[.60, .55, .55, .50, .52, .55, .58, .55, .50, .42, .50, .58],
        fog=[4, 3, 3, 2, 2, 3, 4, 5, 5, 4, 3, 4],
        beta=[.05, .06, .07, .08, .09, .11, .12, .11, .09, .07, .06, .05]),
    "long_beach": dict(
        cloud=[.50, .50, .52, .52, .62, .58, .40, .35, .38, .42, .42, .48],
        fog=[3, 3, 3, 2, 2, 2, 2, 2, 2, 2, 2, 3],
        beta=[.06, .06, .07, .07, .08, .08, .09, .09, .08, .07, .06, .06]),
}
# Imola : normales 1991-2020 de Bologne (Aeronautica Militare / Arpae), recopiees faute d'API publique stable.
IMOLA = dict(
    station="Bologna Urbana (normales 1991-2020, Aeronautica Militare / Arpae), ramenee a Imola",
    tMaxC=[7.7, 10.3, 14.6, 18.5, 23.4, 27.7, 30.5, 30.2, 25.4, 19.5, 13.0, 8.4],
    tMinC=[-0.2, 0.6, 3.8, 7.5, 12.0, 16.0, 18.3, 18.2, 13.8, 9.6, 4.8, 0.5],
    rainDays=[6, 6, 6, 8, 8, 6, 4, 5, 6, 7, 8, 7],
    cloud=[.62, .57, .52, .55, .50, .40, .28, .30, .40, .55, .65, .65],
    fog=[8, 6, 4, 2, 1, 0, 0, 1, 3, 6, 9, 9],
    beta=[.07, .08, .10, .12, .14, .15, .16, .15, .13, .10, .08, .07])


def fetch():
    import urllib.request
    CACHE.mkdir(parents=True, exist_ok=True)
    for sid in STATIONS.values():
        req = urllib.request.Request(URL.format(sid), headers={"User-Agent": "climate-normals-client"})
        (CACHE / f"{sid}.csv").write_bytes(urllib.request.urlopen(req, timeout=60).read())


def f2c(v): return round((float(v) - 32) * 5 / 9, 1)


def series(rows, col, fn):
    rows = sorted(rows, key=lambda r: int(r["month"]))
    assert len(rows) == 12, col
    return [fn(r[col]) for r in rows]


def noaa_block(stage, sid):
    rows = list(csv.DictReader(open(CACHE / f"{sid}.csv", encoding="utf-8")))
    name = rows[0]["NAME"].strip()
    g1 = series(rows, "MLY-PRCP-AVGNDS-GE001HI", float)
    g10 = series(rows, "MLY-PRCP-AVGNDS-GE010HI", float)
    e = ESTIM[stage]
    return {
        "station": f"{name}, {sid}", "period": "1991-2020",
        "tMaxC": series(rows, "MLY-TMAX-NORMAL", f2c), "tMinC": series(rows, "MLY-TMIN-NORMAL", f2c),
        "rainDays": [round(a - 0.3 * (a - b), 1) for a, b in zip(g1, g10)],
        "cloudCover01": e["cloud"], "fogDays": e["fog"], "turbidityBeta": e["beta"],
        "sources": [NOAA.format(name=name, id=sid),
                    EST % "cloudCover01 (nebulosite mensuelle typique), fogDays (jours de brouillard typiques)",
                    EST % "turbidityBeta (ordre de grandeur AERONET regional)"]}


def imola_block():
    m = IMOLA
    return {
        "station": m["station"], "period": "1991-2020",
        "tMaxC": m["tMaxC"], "tMinC": m["tMinC"], "rainDays": m["rainDays"],
        "cloudCover01": m["cloud"], "fogDays": m["fog"], "turbidityBeta": m["beta"],
        "sources": ["Normales climatiques 1991-2020 de Bologne (Aeronautica Militare, Arpae), valeurs mensuelles recopiees",
                    EST % "cloudCover01 et fogDays (plaine du Po : brouillard frequent en hiver)",
                    EST % "turbidityBeta (ordre de grandeur AERONET Bologne/Ispra)"]}


def main():
    if "--fetch" in sys.argv: fetch()
    blocks = {s: noaa_block(s, i) for s, i in STATIONS.items()}
    blocks["imola_2024"] = imola_block()
    for stage, b in blocks.items():
        p = STAGES / stage / "site.json"
        site = json.loads(p.read_text(encoding="utf-8"))
        site["climate"] = b
        p.write_text(json.dumps(site, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        print(stage, "ok")


if __name__ == "__main__":
    main()
