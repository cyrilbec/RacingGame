"""Bord de piste et rubans d'une spéciale (plan 71, prompt 07) : objets importés en LOD0 et posés depuis la description de la DLL.

Positions, lacets, échelles et rubans : rg_scene.describe_stage (clés trackside et ribbons), aucune règle de placement ici. Les fichiers des objets sont ceux de la description (tracksideModels) ; la teinte par instance n'est pas portée. Journal : RG_IMPORT trackside et RG_IMPORT rubans.
"""
import math
import os

import unreal

import rg_look_import
import rg_scene
import rg_vegetation_import as vegetation


def log(message):
    unreal.log("RG_IMPORT " + message)


def import_models(stage, trackside, model_files, content, pipelines, importer):
    """Importe le LOD0 de chaque objet utilisé ; renvoie {identifiant: maillage}. model_files : tracksideModels de la description (fichier relatif à content)."""
    destination = f"/Game/Imported/Stages/{stage}/Trackside"
    if unreal.EditorAssetLibrary.does_directory_exist(destination):
        unreal.EditorAssetLibrary.delete_directory(destination)
    files = {asset: model["file"] for asset, model in model_files.items()}
    temp = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_saved_dir()), "RgTrackside")
    models, missing = {}, []
    for asset in sorted({t["asset"] for t in trackside}):
        if asset not in files:
            missing.append(f"asset:{asset}")
            continue
        try:
            vegetation.write_lod0(os.path.join(content, files[asset]), os.path.join(temp, asset + ".glb"))
        except StopIteration:
            missing.append(f"lod0:{asset}")
            continue
        paths = importer(os.path.join(temp, asset + ".glb"), f"{destination}/{asset}", pipelines)
        meshes = [m for m in (unreal.EditorAssetLibrary.load_asset(p) for p in paths) if isinstance(m, unreal.StaticMesh)]
        if len(meshes) != 1:
            missing.append(f"maillage:{asset}={len(meshes)}")
            continue
        models[asset] = meshes[0]
        behavior = model_files[asset].get("behavior", "None")
        posed = rg_look_import.HANDLERS[("TracksideBehaviorKind", behavior)](meshes[0], asset, missing)
        if behavior != "None":
            log(f"trackside comportement {asset}={behavior} materiaux={posed}")
    log(f"trackside modeles={len(models)} manquants={','.join(missing) or 'aucun'}")
    return models


def place(actors, trackside, models, to_unreal):
    """Acteur RgTrackside de la carte courante : une transformation par instance de la description, regroupées par objet."""
    actor = actors.spawn_actor_from_class(unreal.RacingTrackside, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    actor.set_actor_label("RgTrackside")
    groups, keys = {}, {}
    for item in trackside:
        if item["asset"] not in models:
            continue
        x, y, z = to_unreal(rg_scene.godot_position(item["position"]))
        sx, sy, sz = item["scaleXyz"]
        # Maillage importé : point glTF (x, y, z) en (x, z, y) ; lacet Godot (+Y) de yawRad, soit 90 - yaw en repère Unreal (comme les arbres).
        groups.setdefault(item["asset"], []).append(unreal.Transform(
            unreal.Vector(x, y, z), unreal.Rotator(0, 0, 90.0 - math.degrees(item["yawRad"])), unreal.Vector(sx, sz, sy)))
        # Clé « fichier#rang » de la description : les liaisons replace des objets mobiles (table de liaison, API 26) la citent ; le jeu masque l'instance.
        source = os.path.basename(item.get("sourceFile") or "")
        keys.setdefault(item["asset"], []).append(f"{source}#{item.get('sourceIndex', 0)}" if source else "")
    placed = sum(actor.add_asset(f"Trackside_{asset}", models[asset], transforms, keys[asset]) for asset, transforms in sorted(groups.items()))
    log(f"trackside objets={len(groups)} instances={placed} sur={len(trackside)}")
    return {"objects": len(groups), "instances": placed}


def place_ribbons(actors, ribbons, to_unreal):
    """Acteur RgRibbons : points de la description (mètres ISO) vers le repère Unreal ; largeur du maillage et hauteur publiées par la description."""
    actor = actors.spawn_actor_from_class(unreal.RacingRibbons, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    actor.set_actor_label("RgRibbons")
    count, kinds = 0, {}
    for item in ribbons:
        # Types 6 et 7 : lignes de la description (rows, mètres ISO), points rangés ligne par ligne ; maillage commun aux deux clients.
        rows = item.get("rows")
        if item["kind"] in (6, 7):
            if not rows or len(rows) < 2 or len({len(r) for r in rows}) != 1 or len(rows[0]) < 2:
                continue
            flat = [unreal.Vector(*to_unreal(rg_scene.godot_position(p))) for row in rows for p in row]
            seed = ((count * 0.6180339) % 1.0) * 97.0
            count = actor.add_ribbon_rows(item["kind"], flat, len(rows), item["width"], item["opacity"], item.get("tone", 0.0), seed)
            kinds[item["kind"]] = kinds.get(item["kind"], 0) + 1
            continue
        points = [unreal.Vector(*to_unreal(rg_scene.godot_position(p))) for p in item["points"]]
        if item["kind"] < 0 or item["kind"] > 5 or len(points) < 2:
            continue
        # Graine du motif : suite à faible discrépance de l'ordre des rubans (RoadRibbons.Build), purement visuelle.
        seed = ((count * 0.6180339) % 1.0) * 97.0
        count = actor.add_ribbon(item["kind"], points, item["width"], item["meshWidth"], item["lift"], item["opacity"], seed)
        kinds[item["kind"]] = kinds.get(item["kind"], 0) + 1
    log(f"rubans total={count} types={','.join(f'{k}={v}' for k, v in sorted(kinds.items())) or 'aucun'}")
    return {"ribbons": count, "kinds": kinds}
