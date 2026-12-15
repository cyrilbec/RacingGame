"""Visuels mobiles du bord de piste (plan 113, prompt 12) : nœuds GLB liés en `replace` importés à part, table lue par le client.

Clés lues dans `content/stages/<id>/trackside_physics.json` (objets[].visuals[], grammaire du contrat-liaison), aucun nom de circuit ou d'objet ici.
Un nœud GLB `replace` donne un maillage `SM_TS_<stage>_<node>` (copie du maillage importé ; l'original n'est pas placé dans la carte).
Table produite : Content/Imported/Stages/<stage>/trackside_visuals.json, format 1 :
  nodes      : {nom de nœud GLB : chemin du maillage SM_TS_*}
  placements : [{file, indices: [[premier, nombre], ...]}]  (fichiers de placement du circuit en replace, masqués à l'exécution par clé fichier#rang)
Journal : RG_IMPORT trackside_visuals.
"""
import json
import os

import unreal

import rg_ground_import as ground


def log(message):
    unreal.log("RG_IMPORT " + message)


def read(stage_dir):
    """(noms de nœuds GLB en replace, placements en replace) du manifeste du circuit ; vides si le manifeste est absent."""
    path = os.path.join(stage_dir, "trackside_physics.json")
    if not os.path.isfile(path):
        return [], []
    with open(path, encoding="utf-8") as f:
        objects = json.load(f).get("objects", [])
    nodes, placements = [], []
    for obj in objects:
        for visual in obj.get("visuals", []):
            if visual.get("mode") != "replace":
                continue
            file = visual.get("file", "")
            if file.lower().endswith(".glb"):
                name = visual.get("nodeName")
                if name and name not in nodes:
                    nodes.append(name)
            elif visual.get("indices"):
                placements.append({"file": file, "indices": visual["indices"]})
    return nodes, placements


def node_assets(nodes):
    """Noms d'assets Interchange des nœuds GLB en replace : à exclure du décor statique."""
    return {ground.nom_asset(n) for n in nodes}


def import_nodes(stage, stage_dir, mesh_folder, find_asset):
    """Copie chaque maillage de nœud replace en SM_TS_<stage>_<node> et écrit la table ; renvoie le compte rendu."""
    nodes, placements = read(stage_dir)
    destination = f"/Game/Imported/Stages/{stage}/Moving"
    produced, missing = {}, []
    for node in nodes:
        asset = ground.nom_asset(node)
        source = find_asset(mesh_folder, asset)
        if source is None:
            missing.append(node)
            continue
        target = f"{destination}/SM_TS_{ground.nom_asset(stage)}_{asset}"
        if unreal.EditorAssetLibrary.does_asset_exist(target):
            unreal.EditorAssetLibrary.delete_asset(target)
        if not unreal.EditorAssetLibrary.duplicate_asset(source, target):
            missing.append(node)
            continue
        unreal.EditorAssetLibrary.save_asset(target)
        produced[node] = target
    outdir = os.path.join(unreal.Paths.project_content_dir(), "Imported", "Stages", stage)
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, "trackside_visuals.json"), "w", encoding="utf-8") as f:
        json.dump({"format": 1, "nodes": produced, "placements": placements}, f, indent=1)
    log(f"trackside_visuals {stage} : maillages={len(produced)} placements={len(placements)} manquants={','.join(missing) or 'aucun'}")
    return {"meshes": len(produced), "placements": len(placements), "missing": missing}
