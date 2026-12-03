"""Point d'entrée sans interface : construit une essence (variantes, 3 niveaux, textures, planche).

    blender -b --factory-startup --python-exit-code 1 --python tools/blender/vegetation/build.py -- \
        --species live_oak --variants 3 --out src/RacingGame.Client/vegetation [--preview artifacts/vegetation]

Code de sortie non nul si une exception survient ou si un budget de triangles est dépassé.
"""
import argparse
import importlib
import os
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

SPECIES = ["live_oak", "laurel_oak", "slender_oak", "washingtonia", "sabal"]  # l'indice fixe les graines


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--species", required=True, choices=SPECIES)
    ap.add_argument("--variants", type=int, default=3)
    ap.add_argument("--out", required=True)
    ap.add_argument("--preview", default=None)
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

    import common as C
    module = importlib.import_module("species." + args.species)
    idx = SPECIES.index(args.species)
    out_dir = os.path.join(os.path.abspath(args.out), args.species)
    t0 = time.time()
    if hasattr(module, "build_parts"):
        import palm
        mats, seam = palm.make_materials(args.species, idx, out_dir, module.PARAMS)
    else:
        mats, seam = C.make_materials(args.species, idx, out_dir, module.PARAMS)
    print(f"[vegetation] textures écrites, raccord écorce {seam:.2f}")
    built = []
    for v in range(args.variants):
        objs, plans = C.build_variant(module, idx, v, mats)
        C.export_variant(objs, os.path.join(out_dir, f"{args.species}_v{v}.glb"))
        built.append((objs, plans))
        ex = {k: objs[0][k] for k in ("heightM", "crownRadiusM", "trunkRadiusM")}
        print(f"[vegetation] {args.species} v{v} : triangles {[p['tris'] for p in plans]} extras {ex} plans {plans}")
    print(f"[vegetation] construction {time.time() - t0:.1f} s")
    if args.preview:
        t1 = time.time()
        C.render_planche(args.species, built, os.path.join(os.path.abspath(args.preview), args.species + "-planche.png"),
                        **getattr(module, "PREVIEW", {}))
        print(f"[vegetation] planche {time.time() - t1:.1f} s")


try:
    main()
except BaseException:
    traceback.print_exc()
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(1)
