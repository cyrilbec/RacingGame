"""Outil hors ligne du tour optimal : python tools/ai/optimal_lap/cli.py identify|validate|solve <dossier>."""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(prog="optimal_lap")
    ap.add_argument("command", choices=("identify", "validate", "solve"))
    ap.add_argument("folder", type=Path)
    a = ap.parse_args(argv)
    if a.command == "identify":
        import identify as ident

        mdl = ident.identify(a.folder)
        print(f"{a.folder}: model.json ecrit")
        for axle, r in mdl["fit"]["rmsRelByAxle"].items():
            t = mdl["tires"][axle]
            print(f"  {axle}: RMS lat {r['lateralRmsRel']:.2%}  long {r['longitudinalRmsRel']:.2%}")
            print(f"    lat  {t['lateral']}")
            print(f"    long {t['longitudinal']}")
        print(f"  aero {mdl['aero']}")
        worst = max(max(r.values()) for r in mdl["fit"]["rmsRelByAxle"].values())
        return 0 if worst <= 0.05 else 1
    print(f"commande '{a.command}' : prompts 04 et 05", file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
