"""Classement et re-parentage des matériaux de sol et de feuillage d'une spéciale (contrat-sols.md, « Re-parentage »).

Même classement que Godot (StageCatalog.cs : Apply, ApplySoil, ApplyGrass, ApplyRoad, ApplyFamilies, ApplyFoliage) :
multicouche, puis sol (nom de sable, gravier ou herbe, opaque), puis route (inchangée), familles (inchangées), feuillage.
Journal : RG_IMPORT sols famille=<f> materiaux=<n> manquants=<liste>.
"""
import json
import os
import re

import unreal

MEL = unreal.MaterialEditingLibrary
MAITRES = "/Game/Generated/Materials/Ground"

COUCHES = ("LayerR", "LayerG", "LayerB", "LayerA")


def log(message):
    unreal.log("RG_IMPORT " + message)


def read_json(folder, name):
    path = os.path.join(folder, name)
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def nom_asset(name):
    """Nom d'asset donné par Interchange à partir d'un nom glTF."""
    return re.sub(r"[^A-Za-z0-9_\-]", "_", name)


# Rôles et valeurs de la description (plan 74) que ce script n'applique pas : lus, consignés, déclarés « [moteur] » dans le scénario
# « frontière : Unreal lit la description de scène » (UnrealNotRead). Clé : section et nom JSON ; valeur : raison.
NON_APPLIQUES = {
    ("roles", "opaque"): "matériaux à transparence mélangée passés opaques : l'import glTF d'Unreal gère le mode alpha",
    ("roles", "fullDetail"): "LOD automatiques propres à Godot : Nanite n'a pas de détail à conserver",
    ("roles", "matte"): "rugosité et spéculaire du matériau glTF, sans équivalent testé",
    ("roles", "water"): "eau de ville (shader UrbanWater de Godot) : pas de matériau d'eau Unreal",
    ("roles", "walls"): "murs béton (shader TrackSurface de Godot) : pas d'équivalent Unreal",
    ("roles", "posters"): "filtrage anisotrope des affiches : réglage de texture propre à Godot",
    ("roles", "streaks"): "coulures du shader de famille de Godot : pas d'équivalent Unreal",
    ("roles", "underpassCasters"): "ombres double face des ouvrages (Godot) : Virtual Shadow Maps sans fuite équivalente",
    ("roles", "flagNodes"): "drapeaux animés par le shader de Godot : pas d'animation de tissu Unreal",
    ("values", "grass"): "style, teinte et luminance de l'herbe de Godot : le matériau d'herbe Unreal lit les couches glTF",
    ("values", "soilOverrides"): "relief et cailloux du shader de sol de Godot : pas de paramètre équivalent",
    ("values", "walls"): "réglages du shader des murs de Godot",
    ("values", "streakStrength"): "coulures du shader de famille de Godot",
    ("values", "familiesMinQuality"): "préréglage de qualité propre à Godot",
    ("values", "roadLook"): "la route Unreal garde le matériau glTF sous le calque de route : pas de facteur d'albédo ni de rugosité minimale",
    ("values", "slabs"): "teinte par dalle du multicouche de Godot",
    ("values", "fountainJets"): "jets de fontaine : particules de Godot",
    ("values", "lights"): "luminaires d'ouvrage : lumières de Godot",
    ("values", "vegetationAlphaFloor"): "seuil d'alpha des imposteurs de Godot",
}


def log_non_appliques(scene):
    """Journal des clés publiées de roles et values que ce script n'applique pas (voir NON_APPLIQUES)."""
    for (section, cle), raison in NON_APPLIQUES.items():
        valeur = scene.get(section, {}).get(cle)
        if valeur:
            log(f"description {section}.{cle} lu, non applique [moteur] {raison}")


def surcharges_multicouche(scene):
    """values.multilayer de la description : par matériau, les valeurs qui priment sur materials.json (même clés que l'entrée)."""
    surcharges = {}
    for entree in scene.get("values", {}).get("multilayer", []):
        valeurs = entree["values"]
        surcharge = {}
        if "replaceBase" in valeurs:
            surcharge["replaceBase"] = valeurs["replaceBase"][0] != 0
        if "layerTile" in valeurs:
            surcharge["layerTile"] = valeurs["layerTile"]
        for cle in ("detailStrength", "roughness"):
            if cle in valeurs:
                surcharge[cle] = valeurs[cle][0]
        surcharges[entree["material"]] = surcharge
    return surcharges


def classify(doc, folder, scene):
    """scene : description de la spéciale (rg_scene.describe_stage) ; familles, sol, herbe, feuillage et rôles (roles.soilLook, roles.road) y sont classés par nom, jamais recalculés ici."""
    familles, sols, herbes, feuillages = scene["families"], set(scene["soilMaterials"]), set(scene["grassMaterials"]), set(scene["foliageMaterials"])
    sols |= set(scene["roles"]["soilLook"])
    surcharges = surcharges_multicouche(scene)
    multilayer = {n: {**e, **surcharges.get(n, {})} for n, e in read_json(folder, "materials.json").get("materials", {}).items() if e.get("shader") == "multilayer"}
    routes = {e["name"] for e in read_json(folder, "road_materials.json").get("materials", []) if e.get("kind") in ("road", "kerb")}
    routes |= set(scene["roles"]["road"])
    classes = {"multicouche": [], "sol": [], "route": [], "feuillage": []}
    vus = set()
    for material in doc.get("materials", []):
        name = material.get("name", "")
        if name in vus:
            continue
        vus.add(name)
        opaque = material.get("alphaMode", "OPAQUE") == "OPAQUE"
        textured = "baseColorTexture" in material.get("pbrMetallicRoughness", {})
        if name in multilayer:
            classes["multicouche"].append((material, multilayer[name]))
        elif opaque and (name in sols or name in herbes):
            classes["sol"].append((material, None))
        elif name in routes:
            classes["route"].append((material, None))
        elif opaque and name in familles:
            continue
        elif not opaque and textured and name in feuillages:
            classes["feuillage"].append((material, None))
    return classes


def textures_importees(root):
    textures = {}
    for path in unreal.EditorAssetLibrary.list_assets(root + "/Textures", recursive=True, include_folder=False):
        package = path.split(".")[0]
        textures[package.rsplit("/", 1)[1]] = package
    return textures


def texture_gltf(doc, textures, stem, ref):
    """Texture importée d'une référence glTF : nom de l'image, ou <glb>_texture_<n> pour une image sans nom."""
    source = doc["textures"][ref["index"]]["source"]
    name = doc["images"][source].get("name")
    candidats = [nom_asset(name)] if name else [f"{stem}_texture_{ref['index']}", f"{stem}_texture_{source}"]
    for candidat in candidats:
        if candidat in textures:
            return unreal.EditorAssetLibrary.load_asset(textures[candidat])
    return None


class CouchesTextures:
    """Textures des couches (content/stages/<id>/materials/), importées une fois par fichier et par usage."""

    def __init__(self, stage, folder):
        self.folder = folder
        self.destination = f"/Game/Imported/Stages/{stage}/SolTextures"
        self.done = {}

    def get(self, relative, usage):
        """usage : color (sRGB), mask (linéaire) ou normal."""
        key = (relative, usage)
        if key not in self.done:
            self.done[key] = self.importer(relative, usage)
        return self.done[key]

    def importer(self, relative, usage):
        source = os.path.join(self.folder, relative)
        if not os.path.exists(source):
            return None
        name = f"{nom_asset(os.path.basename(relative))}_{usage}"
        task = unreal.AssetImportTask()
        task.set_editor_property("filename", source)
        task.set_editor_property("destination_path", self.destination)
        task.set_editor_property("destination_name", name)
        task.set_editor_property("automated", True)
        task.set_editor_property("replace_existing", True)
        task.set_editor_property("save", False)
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
        texture = unreal.EditorAssetLibrary.load_asset(f"{self.destination}/{name}")
        if not isinstance(texture, unreal.Texture2D):
            return None
        compression = unreal.TextureCompressionSettings.TC_NORMALMAP if usage == "normal" else unreal.TextureCompressionSettings.TC_DEFAULT
        texture.set_editor_property("compression_settings", compression)
        texture.set_editor_property("srgb", usage == "color")
        texture.set_editor_property("flip_green_channel", False)
        unreal.EditorAssetLibrary.save_loaded_asset(texture)
        return texture


def reparent(instance, master, double_sided):
    """Parent = maître, surcharges importées effacées (le mode de mélange du maître prime), seul le double face glTF est gardé."""
    MEL.clear_all_material_instance_parameters(instance)
    instance.set_editor_property("parent", master)
    overrides = unreal.MaterialInstanceBasePropertyOverrides()
    if double_sided:
        overrides.set_editor_property("override_two_sided", True)
        overrides.set_editor_property("two_sided", True)
    instance.set_editor_property("base_property_overrides", overrides)


def set_scalar(instance, name, value):
    MEL.set_material_instance_scalar_parameter_value(instance, name, float(value))


def set_vector(instance, name, v):
    MEL.set_material_instance_vector_parameter_value(instance, name, unreal.LinearColor(v[0], v[1], v[2], v[3]))


def set_texture(instance, name, texture):
    MEL.set_material_instance_texture_parameter_value(instance, name, texture)


def fill_multilayer(instance, entry, couches, missing, name):
    textures = {"Mask": couches.get(entry.get("mask", ""), "mask") if entry.get("mask") else None}
    layers = entry.get("layers", [])
    for i, param in enumerate(COUCHES):
        textures[param] = couches.get(layers[i], "color") if len(layers) == 4 else None
    absent = [p for p, t in textures.items() if t is None]
    if absent:
        missing.append(f"{name}:{'+'.join(absent)}")
        return None
    for param, key, usage in (("BaseTex", "base", "color"), ("DetailNormal", "normal", "normal")):
        if entry.get(key):
            textures[param] = couches.get(entry[key], usage)
            if textures[param] is None:
                missing.append(f"{name}:{entry[key]}")
    has_base = textures.get("BaseTex") is not None

    def apply():
        for param, texture in textures.items():
            if texture is not None:
                set_texture(instance, param, texture)
        set_vector(instance, "LayerEnabled", entry.get("layerEnabled", [1, 1, 1, 1]))
        set_vector(instance, "LayerTile", entry.get("layerTile", [1, 1, 1, 1]))
        set_scalar(instance, "UseBase", 1 if has_base else 0)
        set_scalar(instance, "ReplaceBase", 1 if not has_base or entry.get("replaceBase", True) else 0)
        set_scalar(instance, "UseNormal", 1 if textures.get("DetailNormal") is not None else 0)
        set_scalar(instance, "DetailMean", entry.get("detailMean", 0.5))
        set_scalar(instance, "DetailStrength", entry.get("detailStrength", 0.8))
        set_scalar(instance, "RoughnessBase", entry.get("roughness", 0.9))
        set_scalar(instance, "FresnelC", entry.get("fresnelC", 0.0))
        set_scalar(instance, "FresnelExp", entry.get("fresnelExp", 6.0))

    return apply


def fill_imported(instance, material, doc, textures, stem, family, missing, name):
    """Couleur, rugosité et normale du glTF, pour M_RgGroundSimple et M_RgFoliage."""
    pbr = material.get("pbrMetallicRoughness", {})
    slots = [("BaseColorTexture", pbr.get("baseColorTexture")), ("NormalTexture", material.get("normalTexture"))]
    if family == "sol":
        slots.append(("MetallicRoughnessTexture", pbr.get("metallicRoughnessTexture")))
    found = {}
    for param, ref in slots:
        if not ref:
            continue
        texture = texture_gltf(doc, textures, stem, ref)
        if texture is None:
            missing.append(f"{name}:{param}")
        else:
            found[param] = texture

    def apply():
        for param, texture in found.items():
            set_texture(instance, param, texture)
        transform = (pbr.get("baseColorTexture") or {}).get("extensions", {}).get("KHR_texture_transform", {})
        scale, offset = transform.get("scale", [1, 1]), transform.get("offset", [0, 0])
        set_vector(instance, "UvScaleOffset", [scale[0], scale[1], offset[0], offset[1]])
        set_vector(instance, "BaseColor", pbr.get("baseColorFactor", [1, 1, 1, 1]))
        set_scalar(instance, "RoughnessFactor", pbr.get("roughnessFactor", 1.0))
        if "NormalTexture" in found:
            set_scalar(instance, "NormalScale", material["normalTexture"].get("scale", 1.0))
        specular = material.get("extensions", {}).get("KHR_materials_specular", {}).get("specularFactor", 1.0)
        set_scalar(instance, "Specular", 0.5 * min(1.0, specular))

    return apply


def reparent_stage_materials(stage, folder, glb, doc, root, scene):
    """folder : content/stages/<id> ; root : dossier d'assets du GLB importé (Materials/, Textures/) ; scene : description de la spéciale."""
    classes = classify(doc, folder, scene)
    log_non_appliques(scene)
    textures = textures_importees(root)
    stem = os.path.splitext(os.path.basename(glb))[0]
    couches = CouchesTextures(stage, folder)
    masters = {"multicouche": "M_RgMultilayer", "sol": "M_RgGroundSimple", "feuillage": "M_RgFoliage"}
    report = {}
    for family, entries in classes.items():
        master = unreal.EditorAssetLibrary.load_asset(f"{MAITRES}/{masters[family]}") if family in masters else None
        missing, count = [], 0
        if family in masters and master is None:
            missing.append(f"maitre:{masters[family]}")
            entries = []
        for material, entry in entries:
            name = material["name"]
            path = f"{root}/Materials/{nom_asset(name)}"
            instance = unreal.EditorAssetLibrary.load_asset(path) if unreal.EditorAssetLibrary.does_asset_exist(path) else None
            if instance is None:
                missing.append(f"instance:{name}")
                continue
            if family == "route":
                # Matériau glTF gardé (le calque de route le couvre), spéculaire alignée sur Godot : RoadSurface.gdshader
                # pose SPECULAR 0,5 (F0 0,04) sur toute route ou vibreur, quel que soit KHR_materials_specular. M_GLTF lit
                # specularFactor (F0 = 0,04 x facteur) : 1,0 donne la base 0,5 que suppose le calque (plan 49, contrat-route.md).
                parent = instance.get_editor_property("parent")
                if parent is not None and parent.get_name() == "M_GLTF":
                    set_scalar(instance, "SpecularFactor", 1.0)
                    MEL.update_material_instance(instance)
                    unreal.EditorAssetLibrary.save_loaded_asset(instance)
                count += 1
                continue
            if family == "multicouche":
                apply = fill_multilayer(instance, entry, couches, missing, name)
            else:
                apply = fill_imported(instance, material, doc, textures, stem, family, missing, name)
            if apply is None:
                continue
            reparent(instance, master, material.get("doubleSided", False))
            apply()
            MEL.update_material_instance(instance)
            unreal.EditorAssetLibrary.save_loaded_asset(instance)
            count += 1
        log(f"sols famille={family} materiaux={count} manquants={','.join(missing) or 'aucun'}")
        report[family] = {"materials": count, "missing": missing, "names": [m["name"] for m, _ in entries]}
        log(f"sols noms famille={family} : {','.join(report[family]['names']) or 'aucun'}")
    return report
