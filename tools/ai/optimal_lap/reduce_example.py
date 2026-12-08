"""Reduit un dossier d'export (ident.json, vehicle.json) en un exemple de quelques dizaines de Ko pour les essais.

python tools/ai/optimal_lap/reduce_example.py <dossier-export> <dossier-exemple>
Les echantillons de skidpad et de longitudinal sont eclaircis (regulierement, pic d'acceleration laterale conserve) ;
aero, power et ggv restent entiers.
"""
from __future__ import annotations

import json
import shutil
import sys
from pathlib import Path

import numpy as np


def _round(o, digits=4):
    if isinstance(o, float):
        return float(f"{o:.{digits}g}")
    if isinstance(o, list):
        return [_round(x, digits) for x in o]
    if isinstance(o, dict):
        return {k: _round(v, digits) for k, v in o.items()}
    return o


def _pick(n, count, extra=()):
    idx = set(np.linspace(0, n - 1, min(count, n)).astype(int).tolist())
    for e in extra:
        idx.update(i for i in (e - 1, e, e + 1) if 0 <= i < n)
    return sorted(idx)


def reduce_ident(ident, skid=16, lon=14):
    out = dict(ident)
    out["skidpad"] = []
    for run in ident["skidpad"]:
        fy = np.array([f["lateralForceN"] + r["lateralForceN"] for f, r in zip(run["front"], run["rear"])])
        top = np.where(fy >= 0.97 * fy.max())[0]
        peak = [int(top[0]), int(top[len(top) // 2]), int(top[-1])]
        idx = _pick(len(fy), skid, peak)
        out["skidpad"].append({**run, "front": [run["front"][i] for i in idx], "rear": [run["rear"][i] for i in idx]})
    out["longitudinal"] = {}
    for mode, axles in ident["longitudinal"].items():
        out["longitudinal"][mode] = {}
        for axle, samples in axles.items():
            out["longitudinal"][mode][axle] = [samples[i] for i in _pick(len(samples), lon)]
    return _round(out)


def main(argv):
    src, dst = Path(argv[1]), Path(argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    ident = json.loads((src / "ident.json").read_text())
    (dst / "ident.json").write_text(json.dumps(reduce_ident(ident), separators=(",", ":")))
    shutil.copy(src / "vehicle.json", dst / "vehicle.json")
    print(f"{dst}: ident.json {(dst / 'ident.json').stat().st_size} octets")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
