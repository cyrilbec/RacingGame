"""Point d'entrée sans interface : construit une essence (variantes, 3 niveaux, textures, planche).

    blender -b --factory-startup --python-exit-code 1 --python tools/content/blender/vegetation/build.py -- \
        --species live_oak --variants 3 --out content/vegetation [--preview artifacts/vegetation]

Code de sortie non nul si une exception survient ou si un budget de triangles est dépassé.
"""
import argparse
import importlib
import json
import os
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

# Registre unique des essences (content/vegetation/species.json) : l'ordre fixe les graines, ne pas réordonner.
REGISTRY = os.path.join(HERE, "..", "..", "..", "..", "content", "vegetation", "species.json")
with open(REGISTRY, encoding="utf-8") as _f:
    KINDS = {e["id"]: e["kind"] for e in json.load(_f)["species"]}
SPECIES = list(KINDS)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--species", required=True, choices=SPECIES)
    ap.add_argument("--variants", type=int, default=3)
    ap.add_argument("--out", required=True)
    ap.add_argument("--preview", default=None)
    ap.add_argument("--no-impostor", action="store_true")
    ap.add_argument("--state", choices=("leaf", "bare"), default="leaf",
                    help="bare : variantes nues <id>_v<k>_bare.glb et imposteurs _v<k>_bare_imp*.png (essences HD feuillues)")
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

    import common as C
    import impostor
    module = importlib.import_module("species." + args.species)
    idx = SPECIES.index(args.species)
    out_dir = os.path.join(os.path.abspath(args.out), args.species)
    t0 = time.time()
    # palmier : géométrie construite par l'essence sur hd_palm.py (`H`)
    is_palm = getattr(getattr(module, "H", None), "__name__", "") == "hd_palm"
    if is_palm != (KINDS[args.species] == "palm"):
        raise ValueError(f"{args.species} : type {KINDS[args.species]} de species.json incohérent avec son module")
    if hasattr(module, "make_materials"):
        mats, seam = module.make_materials(args.species, idx, out_dir)
    else:
        mats, seam = C.make_materials(args.species, idx, out_dir, module.PARAMS)
    print(f"[vegetation] textures écrites, raccord écorce {seam:.2f}")
    bare = args.state == "bare"
    if bare and not hasattr(module, "build_variant"):
        raise ValueError(f"{args.species} : l'état nu exige une essence HD (hd_tree.py)")
    tag = "_bare" if bare else ""  # nom des fichiers : <id>_v<k>_bare.glb, <id>_v<k>_bare_imp.png
    built = []
    for v in range(args.variants):
        objs, plans = module.build_variant(idx, v, mats, "bare") if bare else C.build_variant(module, idx, v, mats)
        objs[0]["impostorSizeM"] = impostor.size_m(objs[0]["heightM"], objs[0]["crownRadiusM"])
        C.export_variant(objs, os.path.join(out_dir, f"{args.species}_v{v}{tag}.glb"))
        built.append((objs, plans))
        if not args.no_impostor:
            t2 = time.time()
            atlas = impostor.bake_variant(objs, args.species, f"{v}{tag}", out_dir)
            if v == 0:
                atlas0 = atlas["albedo"]
            print(f"[vegetation] {args.species} v{v} : imposteurs {time.time() - t2:.1f} s")
        ex = {k: objs[0][k] for k in ("heightM", "crownRadiusM", "trunkRadiusM")}
        print(f"[vegetation] {args.species} v{v} : triangles {[p['tris'] for p in plans]} extras {ex} impostorSizeM {objs[0]["impostorSizeM"]} plans {plans}")
    print(f"[vegetation] construction {time.time() - t0:.1f} s")
    if args.preview and not bare:  # nu : pas de planche, l'utilisateur juge en jeu
        t1 = time.time()
        C.render_planche(args.species, built, os.path.join(os.path.abspath(args.preview), args.species + "-planche.png"),
                        **getattr(module, "PREVIEW", {}))
        print(f"[vegetation] planche {time.time() - t1:.1f} s")
        if not args.no_impostor:
            diff, m_imp, m_lod = impostor.compare_cell(built[0][0], atlas0, args.species, args.preview)
            print(f"[vegetation] {args.species} teinte imposteur {m_imp.round(3).tolist()} LOD0 {m_lod.round(3).tolist()} ecart {diff * 100:.2f} %")
            if not bare and impostor.compose_planche(args.preview, SPECIES):
                print("[vegetation] imposteurs-planche.png assemblée")


try:
    main()
except BaseException:
    traceback.print_exc()
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(1)
