#!/usr/bin/env python3
"""Run the deterministic headless off-track reference coast and print its target table."""

from __future__ import annotations

import argparse
import subprocess
import sys


SURFACES = ("Grass", "Gravel", "Sand", "Dirt")
TARGETS = {
    "Grass": ("—", "—", "—", "<0.020"),
    "Gravel": ("0.50–1.10", "50–150", "—", "0.040–0.120"),
    "Sand": ("—", "< gravier", "—", "—"),
    "Dirt": ("—", "—", "0.55–0.80", "—"),
}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--vehicles", default="src/RacingGame.Client/vehicles")
    parser.add_argument("--project", default="src/RacingGame.Physics.Headless")
    args = parser.parse_args()
    command = ["dotnet", "run", "--project", args.project, "-c", "Release", "--",
               "--offtrack-calibration", "--vehicles", args.vehicles]
    run = subprocess.run(command, text=True, encoding="utf-8", stdout=subprocess.PIPE,
                         stderr=subprocess.PIPE, check=False)
    if run.returncode:
        if run.stderr:
            sys.stderr.write(run.stderr)
        return run.returncode

    rows = {}
    lateral = {}
    special = {}
    factors = {}
    for line in run.stdout.splitlines():
        fields = line.split(";")
        if len(fields) == 5 and fields[0] in SURFACES:
            rows[fields[0]] = fields[1:]
        elif len(fields) == 3 and fields[0] == "lateral":
            lateral[fields[1]] = fields[2]
        elif fields[0] in {"curb-dry", "curb-wet", "porsche-factor-grass-0.85"} and len(fields) == 2:
            special[fields[0]] = fields[1]
        elif fields[0] in {"porsche-factors-front", "porsche-factors-rear"} and len(fields) == 7:
            factors[fields[0]] = fields[1:]
    print("surface | décélération g (cible) | arrêt m (cible) | g latéral (cible) | enfoncement m (cible)")
    print("---|---:|---:|---:|---:")
    for surface in SURFACES:
        measured = rows.get(surface, ["ND"] * 4)
        measured[2] = lateral.get(surface, "ND")
        targets = TARGETS[surface]
        print(f"{surface} | {measured[0]} ({targets[0]}) | {measured[1]} ({targets[1]}) | {measured[2]} ({targets[2]}) | {measured[3]} ({targets[3]})")
    print("\nEssai | Mesure | Cible")
    print("---|---:|---:")
    print(f"Vibreur sec / asphalte sec | {special.get('curb-dry', 'ND')} | 0.88–0.98")
    print(f"Vibreur mouillé / asphalte mouillé | {special.get('curb-wet', 'ND')} | < rapport sec")
    print(f"Facteur herbe 0.85 / facteur 1.00 (distance freinage) | {special.get('porsche-factor-grass-0.85', 'ND')} | 1.10–1.25")
    for axle in ("front", "rear"):
        value = factors.get(f"porsche-factors-{axle}", ["ND"] * 5)
        print(f"Facteurs Porsche {axle} (herbe, gravier, sable, terre, vibreur) | {', '.join(value)} | selon vehicle.json (bornes 0.5–1.5)")
    return 0 if len(rows) == len(SURFACES) and len(lateral) == len(SURFACES) and len(special) == 3 and len(factors) == 2 else 2


if __name__ == "__main__":
    raise SystemExit(main())
