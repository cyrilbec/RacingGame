"""Applique au GLB d'un circuit les modifications de bord de piste d'un lot (contrat-glb.md), ou les annule (--restore).

python -I tools/content/trackside/build_trackside.py --stage content/stages/sebring --lot tools/content/trackside/lots/sebring.json
        --frames artifacts/road-uv/sebring/road_frames.json [--restore]
Ramène d'abord le GLB à l'état d'origine (roadUvBake et trackside annulés), applique les générateurs, réécrit le fichier.
Le prochain bake-road-uv.ps1 recuit TEXCOORD_1 sur le résultat.
"""
import argparse
import glob
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import glb_edit  # noqa: E402
import kerb_teeth_mesh  # noqa: E402
import place_objects  # noqa: E402
import replace_building  # noqa: E402
import replace_palms  # noqa: E402
from road_projection import RoadFrames  # noqa: E402


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", required=True)
    parser.add_argument("--lot", required=True)
    parser.add_argument("--frames", required=True)
    parser.add_argument("--restore", action="store_true")
    args = parser.parse_args()
    started = time.time()
    glb_path = sorted(glob.glob(os.path.join(args.stage, "*.glb")))[0]
    if args.restore:
        stats = glb_edit.restore_file(glb_path)
        with open(args.lot, encoding="utf-8") as handle:
            if json.load(handle).get("palms"):
                replace_palms.rewrite(args.stage, [])  # sinon les palmiers d'origine revenus doublent les instances
        print("restauration : GLB ramené à l'état d'origine, %.1f s" % (time.time() - started))
        return 0
    with open(args.lot, encoding="utf-8") as handle:
        lot = json.load(handle)
    frames = RoadFrames.load(args.frames)
    library = os.path.join(HERE, "..", "..", "..", "content", "trackside")
    buildings = os.path.join(HERE, "buildings")
    # replace_building avant place_objects : celui-ci écrit trackside.json avec les instances des bâtiments.
    generators = [g for g in (kerb_teeth_mesh.generate_factory(args.stage, lot, frames),
                              replace_palms.generate_factory(args.stage, lot),
                              replace_building.generate_factory(lot, frames, buildings),
                              place_objects.generate_factory(args.stage, lot, frames, library)) if g]
    stats = glb_edit.apply(glb_path, generators)
    print("trackside : +%d triangles (%d primitives), -%d triangles, %d primitives vidées, %.1f s" %
          (stats["trianglesAdded"], stats["primitivesAdded"], stats["trianglesRemoved"], stats["primitivesEmptied"], time.time() - started))
    return 0


if __name__ == "__main__":
    sys.exit(main())
