#!/usr/bin/env python
"""Controle de content/stages/<id>/night_lights.json (contrat-eclairage-circuits.md).

Schema, plages, plafonds ; code de retour 1 en cas d'erreur.
"""
import json, re, sys
from pathlib import Path

STAGES = Path(__file__).resolve().parents[2] / "content" / "stages"
IDS = ["daytona", "sebring", "road_atlanta", "long_beach", "imola_2024"]
GROUPS = {"pit", "paddock", "street", "oval", "building", "sign"}
MAX_LIGHTS_UNREAL = 128   # plafonds de depart, a confirmer au prompt 12
MAX_LIGHTS_GODOT = 48
MAX_SHADOWS = 4


def num(v, lo, hi):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and lo <= v <= hi


def vec(v, n, lim=20000):
    return isinstance(v, list) and len(v) == n and all(num(x, -lim, lim) for x in v)


def check(stage, d):
    err = []
    if d.get("schemaVersion") != 1: err.append("schemaVersion != 1")
    for k in ("lights", "fixtures", "emissiveMaterials", "sources"):
        if not isinstance(d.get(k), list): err.append(f"{k} absent ou non liste")
    if err: return err
    if not d["sources"] or not all(isinstance(s, str) and s for s in d["sources"]): err.append("sources vides")
    if len(d["lights"]) > MAX_LIGHTS_UNREAL: err.append(f"{len(d['lights'])} sources > {MAX_LIGHTS_UNREAL} (Unreal)")
    if len(d["lights"]) > MAX_LIGHTS_GODOT: err.append(f"{len(d['lights'])} sources > {MAX_LIGHTS_GODOT} (Godot)")
    if sum(1 for l in d["lights"] if l.get("castsShadows")) > MAX_SHADOWS: err.append("castsShadows > 4")
    for i, l in enumerate(d["lights"]):
        t = f"lights[{i}]"
        if l.get("group") not in GROUPS: err.append(f"{t}.group")
        if l.get("kind") not in ("Spot", "Point"): err.append(f"{t}.kind")
        if not vec(l.get("position"), 3): err.append(f"{t}.position")
        if not vec(l.get("direction"), 3, 1.0001) or all(x == 0 for x in l.get("direction", [0])): err.append(f"{t}.direction")
        if not num(l.get("candela"), 1, 1e6): err.append(f"{t}.candela")
        if not num(l.get("outerConeDeg"), 1, 180): err.append(f"{t}.outerConeDeg")
        if not num(l.get("colorK"), 1500, 10000): err.append(f"{t}.colorK")
        if not num(l.get("rangeM"), 1, 500): err.append(f"{t}.rangeM")
        if not isinstance(l.get("castsShadows"), bool): err.append(f"{t}.castsShadows")
    for i, f in enumerate(d["fixtures"]):
        t = f"fixtures[{i}]"
        if f.get("group") not in GROUPS: err.append(f"{t}.group")
        if not vec(f.get("position"), 3): err.append(f"{t}.position")
        if not (vec(f.get("sizeM"), 2, 100) and all(x > 0 for x in f["sizeM"])): err.append(f"{t}.sizeM")
        if not num(f.get("luminanceNits"), 0, 1e6): err.append(f"{t}.luminanceNits")
        if not num(f.get("colorK"), 1500, 10000): err.append(f"{t}.colorK")
    if not d["emissiveMaterials"]: err.append("emissiveMaterials vide")
    for i, m in enumerate(d["emissiveMaterials"]):
        t = f"emissiveMaterials[{i}]"
        try: re.compile(m.get("match", "").replace("(?i)", "", 1))
        except Exception: err.append(f"{t}.match invalide")
        if not m.get("match"): err.append(f"{t}.match")
        if not num(m.get("luminanceNits"), 0, 1e6): err.append(f"{t}.luminanceNits")
        if not num(m.get("colorK"), 1500, 10000): err.append(f"{t}.colorK")
        if not num(m.get("litFraction"), 0, 1): err.append(f"{t}.litFraction")
    return err


def main():
    bad = 0
    for s in IDS:
        p = STAGES / s / "night_lights.json"
        if not p.exists():
            print(f"{s} : night_lights.json absent"); bad += 1; continue
        try: errs = check(s, json.loads(p.read_text(encoding="utf-8")))
        except ValueError as e: errs = [f"JSON invalide : {e}"]
        for e in errs: print(f"{s} : {e}")
        bad += bool(errs)
    print("night_lights : %s" % ("echec" if bad else "ok"))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
