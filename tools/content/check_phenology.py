#!/usr/bin/env python
"""Controle de content/vegetation/phenology.json et des blocs phenology / grassGreen01 des site.json
(contrat-phenologie.md du plan 91). python -I tools/content/check_phenology.py ; code 0 si conforme."""
import json, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HABITS = {"deciduous", "semi", "evergreen"}
DOYS = ["budBreakDoy", "fullLeafDoy", "colorStartDoy", "colorPeakDoy", "leafFallEndDoy"]
GRASS = {"road_atlanta": ("winter_max", 0.3), "sebring": ("min", 0.8), "daytona": ("min", 0.8),
         "imola_2024": ("min", 0.5), "long_beach": ("min", 0.9)}
PALETTES = {"tulip_poplar", "sweetgum", "hickory", "slender_oak", "laurel_oak", "plane_tree", "lombardy_poplar"}


def num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool)


def check_species(sid, s):
    e = []
    if s.get("habit") not in HABITS: e.append("habit invalide")
    if not num(s.get("minLeaf")) or not 0 <= s["minLeaf"] <= 1: e.append("minLeaf hors [0, 1]")
    d = [s.get(k) for k in DOYS]
    if not all(isinstance(x, int) and 1 <= x <= 365 for x in d): e.append("dates de feuillage invalides")
    elif not (d[0] < d[1] <= d[3] and d[2] <= d[3] < d[4]): e.append("ordre des dates de feuillage")
    for a, b, c in (("bloomStartDoy", "bloomPeakDoy", "bloomEndDoy"), ("springFlushStartDoy", None, "springFlushEndDoy")):
        v = [s.get(a), s.get(c)] if b is None else [s.get(a), s.get(b), s.get(c)]
        if all(x is None for x in v): continue
        if not all(isinstance(x, int) and 1 <= x <= 365 for x in v) or v != sorted(v) or v[0] == v[-1]:
            e.append(f"{a} : dates invalides")
    if (s.get("bloomStartDoy") is None) != (s.get("bloomColor") is None): e.append("bloomColor et floraison incoherents")
    bc = s.get("bloomColor")
    if bc is not None and not (isinstance(bc, list) and len(bc) == 3 and all(num(x) and 0 <= x <= 1 for x in bc)):
        e.append("bloomColor invalide")
    bt = s.get("bloomTexture")
    if bt is not None and (s.get("bloomStartDoy") is None or not isinstance(bt, str) or not (ROOT / "content/vegetation" / bt).is_file()):
        e.append("bloomTexture invalide ou absente")
    p = s.get("autumnPalette")
    if p is not None and p not in PALETTES: e.append(f"palette inconnue : {p}")
    if s.get("habit") == "deciduous" and p is None: e.append("caduc sans palette")
    if not isinstance(s.get("sources"), list) or not s["sources"]: e.append("sources absentes")
    return [f"{sid} : {x}" for x in e]


def ramp(d, a, b):
    return (1.0 if d >= b else 0.0) if b <= a else min(max((d - a) / (b - a), 0.0), 1.0)


def leaf(s, d, shift):
    if s["habit"] == "evergreen": return 1.0
    v = ramp(d, s["budBreakDoy"] + shift, s["fullLeafDoy"] + shift) if d < s["colorPeakDoy"] - shift \
        else 1 - ramp(d, s["colorPeakDoy"] - shift, s["leafFallEndDoy"] - shift)
    return max(v, s["minLeaf"]) if s["habit"] == "semi" else v


def autumn(s, d, shift):
    if s["habit"] == "evergreen" or d >= s["leafFallEndDoy"] - shift: return 0.0
    return ramp(d, s["colorStartDoy"] - shift, s["colorPeakDoy"] - shift)


SITE_BOUNDS = {"sebring": 0.8, "daytona": 0.8, "long_beach": 0.9}


def check_site(sp):
    """Bornes de discretion (contrat-contenu-autres.md), jour par jour, formules de SeasonModel (plan 91)."""
    err = []
    for st, grass_min in SITE_BOUNDS.items():
        site = json.loads((ROOT / "content/stages" / st / "site.json").read_text(encoding="utf-8"))
        shift = 3.0 * (site["latitudeDeg"] - 35)
        vp = ROOT / "content/stages" / st / "vegetation.json"
        text = vp.read_text(encoding="utf-8") if vp.is_file() else None
        present = [k for k in sp if text is None or f'"{k}"' in text]
        ov = site.get("phenology", {}).get("overrides", {})
        for k in present:
            s = {**sp[k], **ov.get(k, {})}
            lo = min(leaf(s, d, shift) for d in range(1, 366))
            hi = max(autumn(s, d, shift) for d in range(1, 366))
            if lo < 0.7 - 1e-9: err.append(f"{st} : {k} Leaf minimal {lo:.2f} sous 0.7")
            if hi > 0.2 + 1e-9: err.append(f"{st} : {k} Autumn maximal {hi:.2f} au-dessus de 0.2")
        g = min(site["grassGreen01"])
        if g < grass_min: err.append(f"{st} : GrassGreen01 minimal {g} sous {grass_min}")
    return err


def main():
    err = []
    try:
        ph = json.loads((ROOT / "content/vegetation/phenology.json").read_text(encoding="utf-8"))
        ids = [x["id"] for x in json.loads((ROOT / "content/vegetation/species.json").read_text(encoding="utf-8"))["species"]]
    except Exception as ex:
        print(f"ECHEC lecture : {ex}"); return 1
    if ph.get("schemaVersion") != 1: err.append("schemaVersion != 1")
    if ph.get("referenceLatitudeDeg") != 35 or not num(ph.get("latitudeShiftDaysPerDeg")): err.append("latitude de reference invalide")
    sp = ph.get("species", {})
    if sorted(sp) != sorted(ids): err.append(f"essences differentes de species.json : {sorted(set(sp) ^ set(ids))}")
    for sid, s in sp.items(): err += check_species(sid, s)
    for st, (mode, lim) in GRASS.items():
        try:
            site = json.loads((ROOT / "content/stages" / st / "site.json").read_text(encoding="utf-8"))
        except Exception as ex:
            err.append(f"{st} : site.json illisible ({ex})"); continue
        g = site.get("grassGreen01")
        if not (isinstance(g, list) and len(g) == 12 and all(num(x) and 0 <= x <= 1 for x in g)):
            err.append(f"{st} : grassGreen01 invalide"); continue
        if mode == "min" and min(g) < lim: err.append(f"{st} : grassGreen01 sous {lim}")
        if mode == "winter_max" and (max(g[11], g[0], g[1]) >= lim or g[6] < 0.9):
            err.append(f"{st} : dormance hivernale ou gazon d'ete incorrect")
        p = site.get("phenology")
        if p is not None:
            if not num(p.get("springShiftDays")) or not num(p.get("autumnShiftDays")) or not isinstance(p.get("overrides"), dict):
                err.append(f"{st} : bloc phenology invalide")
            else:
                for k, o in p["overrides"].items():
                    if k not in sp or not set(o) <= {"habit", "minLeaf"} or o.get("habit", "semi") not in HABITS:
                        err.append(f"{st} : override invalide : {k}")
    if "--site" in sys.argv and not err: err += check_site(sp)
    for x in err: print("ECHEC", x)
    if not err: print(f"OK {len(sp)} essences, {len(GRASS)} circuits")
    return 1 if err else 0


if __name__ == "__main__":
    sys.exit(main())
