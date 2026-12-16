"""Description de scène du contenu (plan 69, contrat-natif-scene.md) : lue dans la DLL de l'hôte, jamais recalculée ici.

describe_stage(id) et describe_vehicle(id) renvoient le JSON de rg_content_describe_stage et rg_content_describe_vehicle
(exports sans hôte, API C 18). DLL : artifacts/native/bin (tools/native/publish-host.ps1). Repli si ctypes échoue dans
l'éditeur : rg_bench --describe-stage <id> <fichier> (même JSON). Positions de la description en mètres ISO 8855.
"""
import ctypes
import json
import os
import subprocess
import tempfile

DEPOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
CONTENT = os.path.join(DEPOT, "content")
BIN = os.path.join(DEPOT, "artifacts", "native", "bin")
DLL = os.path.join(BIN, "RacingGame.Host.Native.dll")
BENCH = os.path.join(BIN, "rg_bench.exe")


class _Blob(ctypes.Structure):
    _fields_ = [("data", ctypes.c_void_p), ("length", ctypes.c_int32)]


_library = None


def _load():
    global _library
    if _library is None:
        if hasattr(os, "add_dll_directory"):
            os.add_dll_directory(BIN)
        library = ctypes.CDLL(DLL)
        for name in ("rg_content_describe_stage", "rg_content_describe_vehicle"):
            function = getattr(library, name)
            function.argtypes = [ctypes.c_char_p, ctypes.c_char_p, ctypes.POINTER(_Blob)]
            function.restype = ctypes.c_int32
        library.rg_content_free.argtypes = [ctypes.POINTER(_Blob)]
        library.rg_content_free.restype = None
        library.rg_last_error.argtypes = [ctypes.c_char_p, ctypes.c_int32]
        library.rg_last_error.restype = ctypes.c_int32
        _library = library
    return _library


def _describe_dll(export, identifier):
    library = _load()
    blob = _Blob()
    code = getattr(library, export)(CONTENT.encode("utf-8"), identifier.encode("utf-8"), ctypes.byref(blob))
    if code < 0:
        message = ctypes.create_string_buffer(1024)
        library.rg_last_error(message, len(message))
        raise RuntimeError(f"{export}({identifier}) a échoué ({code}) : {message.value.decode('utf-8', 'replace')}")
    try:
        return json.loads(ctypes.string_at(blob.data, blob.length).decode("utf-8"))
    finally:
        library.rg_content_free(ctypes.byref(blob))


def _describe_bench(option, identifier):
    with tempfile.TemporaryDirectory() as folder:
        target = os.path.join(folder, "description.json")
        subprocess.run([BENCH, option, identifier, target, "--content", CONTENT], check=True, cwd=BIN)
        with open(target, encoding="utf-8") as f:
            return json.load(f)


def _describe(export, option, identifier):
    try:
        return _describe_dll(export, identifier)
    except OSError:   # ctypes indisponible ou DLL non chargeable dans l'éditeur : repli sur le banc
        return _describe_bench(option, identifier)


def describe_stage(stage_id):
    """Racine piste : version, families, look, underpasses, grass, plants, trackside, ribbons, replacedMaterials, soilMaterials, grassMaterials, foliageMaterials,
    roles (listes de noms de matériaux et de nœuds du GLB) et values (réglages de contenu) : plan 74, jamais relus dans les fichiers de contenu ;
    multilayerMaterials, roadMaterials et speciesFoliage : plan 72, jamais relus non plus."""
    return _describe("rg_content_describe_stage", "--describe-stage", stage_id)


def multilayer_entries(scene):
    """{matériau : entrée multicouche} publiées par l'hôte (multilayerMaterials), objets du fichier de matériaux de la spéciale tels quels."""
    return {m["material"]: m["entry"] for m in scene.get("multilayerMaterials", [])}


def road_names(scene, kinds=("road", "kerb")):
    """Noms des matériaux de route et de vibreur publiés par l'hôte (roadMaterials), des espèces demandées."""
    return {m["material"] for m in scene.get("roadMaterials", []) if m["kind"] in kinds}


def species_foliage(scene):
    """{essence : nom de la texture de feuillage sans extension}, publié par l'hôte (speciesFoliage)."""
    return {name: os.path.splitext(file)[0] for name, file in scene.get("speciesFoliage", {}).items()}


def _stage_block(scene, key):
    if key not in scene:
        raise RuntimeError(f"description de la piste sans '{key}' : DLL de l'hôte périmée (tools/native/publish-host.ps1)")
    return scene[key]


def visual_model(description):
    """Modèle glTF publié par l'hôte (visualModel d'une piste ou d'un véhicule) : chemin relatif au contenu, jamais relu dans les fichiers de contenu."""
    model = _stage_block(description, "visualModel")
    if not model:
        raise RuntimeError("description sans modèle glTF (visualModel vide)")
    return model


def trackside_models(scene):
    """{objet : {file, lod0EndMeters, lod1EndMeters}} publié par l'hôte (tracksideModels) : fichier relatif au contenu, jamais relu dans la bibliothèque."""
    return _stage_block(scene, "tracksideModels")


def bird_species(scene):
    """Espèces d'oiseaux publiées par l'hôte (birds.species de la description de la piste, plan 64) ; liste vide : rien à charger."""
    return list(scene.get("birds", {}).get("species", []))


def describe_vehicle(vehicle_id):
    """Racine véhicule : driverEye, steeringPivot, wheelNodes, groups, paintRoles, targetDimensions, steeringWheelGroup, nodes,
    keychain ({enabled, model}), tireDeformation ({enabled, tireMeshes}) ; JSON v1, champs ajoutés (plan 71, prompt 14)."""
    return _describe("rg_content_describe_vehicle", "--describe-vehicle", vehicle_id)


def _vehicle_block(description, key):
    if key not in description:
        raise RuntimeError(f"description du véhicule sans '{key}' : DLL de l'hôte périmée (tools/native/publish-host.ps1)")
    return description[key]


def paint_roles(description):
    """{rôle : [noms de matériaux]} publié par l'hôte (paintRoles), jamais relu dans le manifeste."""
    return {role: list(names) for role, names in _vehicle_block(description, "paintRoles").items()}


def liveries(description):
    """Livrées publiées par l'hôte (liveries : material, default, selected, items [{id, texture}], textures relatives au contenu) ; None sans livrées."""
    return description.get("liveries") or None


def cabin_nodes(description):
    """Chemins des pièces de l'habitacle publiés par l'hôte (cabinNodes, relatifs à la racine du modèle)."""
    return list(_vehicle_block(description, "cabinNodes"))


def keychain(description):
    """Peluche publiée : (modèle relatif au dossier de la voiture, ex. props/capybara_plush.glb) ou None si absente ou désactivée.

    Le pivot du marqueur « Keychain » est dans description["nodes"] (chemin « Keychain » ou « Asset/Keychain », origine et axes
    locaux en repère Godot du parent, mètres) : ne jamais relire le fichier de scène du modèle."""
    block = _vehicle_block(description, "keychain")
    return block["model"] if block["enabled"] and block["model"] else None


def tire_meshes(description):
    """Pneus déformés publiés : [avant gauche, avant droit, arrière gauche, arrière droit], chemins relatifs au groupe de roue ; None si désactivée."""
    block = _vehicle_block(description, "tireDeformation")
    meshes = block["tireMeshes"]
    return [meshes["frontLeft"], meshes["frontRight"], meshes["rearLeft"], meshes["rearRight"]] if block["enabled"] and meshes else None


def godot_position(iso):
    """Mètres ISO 8855 (x avant, y gauche, z haut) vers le repère Godot (x droite, y haut, z arrière) de to_unreal."""
    return (-iso[1], iso[2], -iso[0])
