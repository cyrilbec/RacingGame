"""Jumeaux scannés des matériaux de sol (plan 86, prompt 04 ; contrat-sol.md, « Matériaux scannés »).

Pour chaque instance de sol, de route ou de vibreur importée <MI>, un jumeau <MI>_Scan : mêmes valeurs, plus les textures Poly Haven du rôle
(manifeste tools/unreal/polyhaven.json), ScanBlend 1, l'échelle de la classe et le rapport des moyennes de couleur (glTF d'origine sur scan,
borné à [0,6 ; 1,6]) qui garde l'identité du circuit. Le client (RacingGroundLook, RacingRoadSurface) choisit <MI> ou <MI>_Scan.
Sols : copie de <MI> (les valeurs du look posées avant restent). Route et vibreur : instance neuve de M_RgGroundSimple (leur parent d'origine
n'a pas les paramètres du scan) ; le vibreur garde sa couleur d'origine et prend le détail du scan.
Journal : RG_IMPORT scan. Rapport : stageRender.scan.
"""
import json
import os
import re
import shutil
import subprocess
import tempfile

import unreal

import rg_ground_import as ground
import rg_polyhaven_import as polyhaven
import rg_scene

# classe -> (rôle Poly Haven, échelle de la texture en mètres) ; contrat-sol.md.
CLASSES = {"route": ("asphalt", 4.0), "vibreur": ("kerb_paint", 2.0), "herbe": ("grass_ground", 3.0), "terre": ("dirt", 3.0), "gravier": ("gravel", 2.0)}
RATIO_MIN, RATIO_MAX = 0.6, 1.6
GRAVEL = re.compile(r"gravel|sand|stone|rock|pebble", re.IGNORECASE)


def log(message):
    unreal.log("RG_IMPORT scan " + message)


def classes_of(classes, scene):
    """[(matériau glTF, classe de surface)] : sols (herbe, gravier ou terre) puis route et vibreur ; les autres matériaux n'ont pas de jumeau."""
    herbes = set(scene["grassMaterials"])
    kerbs, routes = rg_scene.road_names(scene, ("kerb",)), rg_scene.road_names(scene, ("road",))
    found = []
    for material, _ in classes["sol"]:
        name = material["name"]
        found.append((material, "herbe" if name in herbes else "gravier" if GRAVEL.search(name) else "terre", "sol"))
    for material, _ in classes["route"]:
        name = material["name"]
        if name in kerbs:
            found.append((material, "vibreur", "route"))
        elif name in routes:
            found.append((material, "route", "route"))
    return found


def role_assets():
    """{rôle : identifiant Poly Haven} du manifeste."""
    with open(polyhaven.MANIFEST, encoding="utf-8") as f:
        return {a["role"]: a["id"] for a in json.load(f)["assets"] if a["type"] == "texture"}


def means(glb, names, diffuse):
    """Moyennes linéaires {scan, gltf} par texture_means.py (Pillow, hors Python de l'éditeur) ; None si indisponible."""
    python = shutil.which("python") or shutil.which("python3")
    if python is None:
        return None
    spec = {"scan": diffuse, "glb": glb, "materials": names}
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False, encoding="utf-8") as f:
        json.dump(spec, f)
    try:
        run = subprocess.run([python, "-I", os.path.join(os.path.dirname(os.path.abspath(__file__)), "texture_means.py"), f.name],
                             capture_output=True, text=True, timeout=300)
    finally:
        os.unlink(f.name)
    if run.returncode != 0:
        unreal.log_error("RG_IMPORT scan erreur moyennes : " + run.stderr.strip()[-300:])
        return None
    return json.loads(run.stdout)


def create_instance(path, master, material, doc, textures, stem, missing):
    """Instance neuve de M_RgGroundSimple remplie depuis le glTF (route et vibreur)."""
    folder, name = path.rsplit("/", 1)
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        unreal.EditorAssetLibrary.delete_asset(path)
    instance = unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, folder, unreal.MaterialInstanceConstant, unreal.MaterialInstanceConstantFactoryNew())
    if instance is None:
        missing.append(f"jumeau:{name}")
        return None
    ground.reparent(instance, master, material.get("doubleSided", False))
    ground.fill_imported(instance, material, doc, textures, stem, "sol", missing, material["name"])()
    return instance


def build_twins(stage, folder, glb, doc, root, scene):
    """Crée les jumeaux ; renvoie le rapport (twins, classes, ratios, missing). root : dossier d'assets du GLB importé."""
    classes = classes_of(ground.classify(doc, folder, scene), scene)
    master = unreal.EditorAssetLibrary.load_asset(f"{ground.MAITRES}/M_RgGroundSimple")
    ids = role_assets()
    missing, counts, ratios = [], {c: 0 for c in CLASSES}, {}
    if master is None:
        missing.append("maitre:M_RgGroundSimple")
        classes = []
    textures, diffuse = {}, {}
    for cls, (role, _) in CLASSES.items():
        asset = ids.get(role)
        paths = {key: f"{polyhaven.ROOT}/{role}/T_{asset}_{key}" for key in ("Diffuse", "nor_dx", "Rough")} if asset else {}
        loaded = {key: unreal.EditorAssetLibrary.load_asset(p) for key, p in paths.items()}
        if not asset or any(t is None for t in loaded.values()):
            missing.append(f"textures:{role}")
            continue
        textures[cls] = loaded
        diffuse[cls] = os.path.join(polyhaven.store_folder(), asset, "Diffuse.png")
    classes = [c for c in classes if c[1] in textures]
    measured = means(glb, [m["name"] for m, _, _ in classes], diffuse) if classes else None
    if classes and measured is None:
        missing.append("moyennes:ratio 1")
    stem = os.path.splitext(os.path.basename(glb))[0]
    stage_textures = ground.textures_importees(root)
    for material, cls, family in classes:
        name = material["name"]
        path = f"{root}/Materials/{ground.nom_asset(name)}"
        twin_path = path + "_Scan"
        if not unreal.EditorAssetLibrary.does_asset_exist(path):
            missing.append(f"instance:{name}")
            continue
        if family == "sol":
            if unreal.EditorAssetLibrary.does_asset_exist(twin_path):
                unreal.EditorAssetLibrary.delete_asset(twin_path)
            twin = unreal.EditorAssetLibrary.duplicate_asset(path, twin_path)
        else:
            twin = create_instance(twin_path, master, material, doc, stage_textures, stem, missing)
        if twin is None:
            missing.append(f"jumeau:{name}")
            continue
        _, tile = CLASSES[cls]
        ratio = [1.0, 1.0, 1.0]
        luma = 0.5
        if measured:
            scan, origin = measured["scan"][cls], measured["gltf"].get(name)
            luma = 0.299 * scan[0] + 0.587 * scan[1] + 0.114 * scan[2]
            if origin:
                ratio = [min(RATIO_MAX, max(RATIO_MIN, o / max(s, 1e-4))) for o, s in zip(origin, scan)]
        ratios[name] = [round(r, 3) for r in ratio]
        ground.set_texture(twin, "ScanColorTex", textures[cls]["Diffuse"])
        ground.set_texture(twin, "ScanNormalTex", textures[cls]["nor_dx"])
        ground.set_texture(twin, "ScanRoughTex", textures[cls]["Rough"])
        ground.set_scalar(twin, "ScanBlend", 1.0)
        ground.set_scalar(twin, "ScanTile", tile)
        ground.set_scalar(twin, "ScanKeepColor", 1.0 if cls == "vibreur" else 0.0)
        ground.set_scalar(twin, "ScanMeanLuma", luma)
        ground.set_vector(twin, "ScanColorRatio", [ratio[0], ratio[1], ratio[2], 1.0])
        ground.MEL.update_material_instance(twin)
        unreal.EditorAssetLibrary.save_loaded_asset(twin)
        counts[cls] += 1
    total = sum(counts.values())
    log(f"jumeaux={total} classes={','.join(f'{c}={n}' for c, n in counts.items())} manquants={','.join(missing) or 'aucun'}")
    return {"twins": total, "classes": counts, "colorRatios": ratios, "missing": missing}
