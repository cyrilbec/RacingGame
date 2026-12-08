"""Import Unreal des ressources Poly Haven (plan 86, prompt 03) : textures et modèles de tools/unreal/polyhaven.json.

Les fichiers viennent du magasin (<dépôt>-ressources/polyhaven/<id>/, rempli par fetch-polyhaven.ps1) ; aucun téléchargement ici.
Textures : /Game/Imported/PolyHaven/<rôle>/T_<id>_<carte> (diffuse sRGB, normale TC_Normalmap, rugosité et déplacement linéaires).
Modèles : /Game/Imported/PolyHaven/<rôle>/<id>/ (glTF 1k, pile d'import fournie par l'appelant).
Journal : RG_IMPORT polyhaven.
"""
import json
import os

import unreal

ROOT = "/Game/Imported/PolyHaven"
MANIFEST = os.path.join(os.path.dirname(os.path.abspath(__file__)), "polyhaven.json")
# Carte -> (sRGB, compression) ; la normale est DirectX (nor_dx), à lire telle quelle.
TEXTURE_MAPS = {
    "Diffuse": (True, unreal.TextureCompressionSettings.TC_DEFAULT),
    "nor_dx": (False, unreal.TextureCompressionSettings.TC_NORMALMAP),
    "Rough": (False, unreal.TextureCompressionSettings.TC_DEFAULT),   # linéaire : le paramètre ScanRoughTex est LINEAR_COLOR
    "Displacement": (False, unreal.TextureCompressionSettings.TC_DISPLACEMENTMAP),
}


def log(message):
    unreal.log("RG_IMPORT polyhaven " + message)


def store_folder():
    """<dépôt>-ressources/polyhaven : voisin du dépôt principal, règle de tools/content/AssetStore.psm1 (Get-AssetContext)."""
    root = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
    git = os.path.join(root, ".git")
    main = root
    if os.path.isfile(git):  # worktree : .git est un fichier « gitdir: <dépôt>/.git/worktrees/<nom> »
        with open(git, encoding="utf-8") as f:
            gitdir = f.read().strip().split("gitdir:", 1)[1].strip()
        main = os.path.dirname(os.path.dirname(os.path.dirname(os.path.normpath(os.path.join(root, gitdir)))))
    return os.path.join(os.path.dirname(main), os.path.basename(main) + "-ressources", "polyhaven")


def import_texture(role, asset, name, source):
    srgb, compression = TEXTURE_MAPS[name]
    task = unreal.AssetImportTask()
    task.set_editor_property("filename", source)
    task.set_editor_property("destination_path", f"{ROOT}/{role}")
    task.set_editor_property("destination_name", f"T_{asset}_{name}")
    task.set_editor_property("automated", True)
    task.set_editor_property("replace_existing", True)
    task.set_editor_property("save", False)
    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    paths = list(task.get_editor_property("imported_object_paths"))
    texture = unreal.EditorAssetLibrary.load_asset(paths[0]) if paths else None
    if not isinstance(texture, unreal.Texture2D):
        return None
    texture.set_editor_property("srgb", srgb)
    texture.set_editor_property("compression_settings", compression)
    texture.set_editor_property("mip_gen_settings", unreal.TextureMipGenSettings.TMGS_FROM_TEXTURE_GROUP)
    unreal.EditorAssetLibrary.save_loaded_asset(texture)
    return texture


def import_all(pipelines, importer):
    """Importe les 8 ressources du manifeste ; renvoie {role: [{id, type, objets}]}. importer(fichier, destination, pipelines) : import_with_pipeline."""
    with open(MANIFEST, encoding="utf-8") as f:
        manifest = json.load(f)
    store = store_folder()
    result, errors = {}, []
    for entry in manifest["assets"]:
        role, asset = entry["role"], entry["id"]
        folder = os.path.join(store, asset)
        missing = [k for k in entry["files"] if not os.path.isfile(os.path.join(folder, k))]
        if missing:
            errors.append(f"{asset}:absent={','.join(missing)}")
            continue
        if entry["type"] == "texture":
            imported = []
            for name in TEXTURE_MAPS:
                texture = import_texture(role, asset, name, os.path.join(folder, f"{name}.png"))
                if texture is None:
                    errors.append(f"{asset}:{name}")
                else:
                    imported.append(name)
            result.setdefault(role, []).append({"id": asset, "type": "texture", "objects": imported})
        else:
            gltf = next(k for k in entry["files"] if k.endswith(".gltf"))
            paths = importer(os.path.join(folder, gltf), f"{ROOT}/{role}/{asset}", pipelines)
            meshes = [p for p in paths if isinstance(unreal.EditorAssetLibrary.load_asset(p), unreal.StaticMesh)]
            if not meshes:
                errors.append(f"{asset}:aucun maillage")
                continue
            result.setdefault(role, []).append({"id": asset, "type": "model", "objects": meshes})
    unreal.EditorAssetLibrary.save_directory(ROOT, only_if_is_dirty=True)
    count = sum(len(v) for v in result.values())
    textures = sum(1 for v in result.values() for e in v if e["type"] == "texture")
    log(f"ressources={count} textures={textures} modeles={count - textures} erreurs={','.join(errors) or 'aucune'}")
    for error in errors:
        unreal.log_error("RG_IMPORT polyhaven erreur " + error)
    return result
