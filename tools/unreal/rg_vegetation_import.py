"""Arbres 3D d'une spéciale (contrat-sols.md, « Arbres ») : modèles importés en Nanite (LOD0 seul) et placés depuis vegetation.json.

Placement et échelle de VegetationField.cs (client Godot), y compris la limite de couronne rMaxM. Journal : RG_IMPORT vegetation.
"""
import json
import math
import os
import struct

import unreal

import rg_ground_import as ground

MEL = unreal.MaterialEditingLibrary
FICHIER = "vegetation.json"
REGISTRE = "species.json"
ECHELLE_MIN, ECHELLE_MAX, ECHELLE_PLANCHER = 0.5, 1.5, 0.3


def log(message):
    unreal.log("RG_IMPORT " + message)


def read(folder):
    """Contenu de vegetation.json, ou None pour une spéciale sans arbres."""
    path = os.path.join(folder, FICHIER)
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def foliage_stems(library):
    """{essence: nom de la texture de feuillage sans extension}, lu dans le registre commun species.json (comme VegetationField.cs)."""
    with open(os.path.join(library, REGISTRE), encoding="utf-8") as f:
        return {s["id"]: os.path.splitext(s.get("foliage", "leaves.png"))[0] for s in json.load(f)["species"]}


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    size = struct.unpack_from("<I", data, 12)[0]
    return json.loads(data[20:20 + size]), data[20 + size:]


def write_lod0(source, destination):
    """Copie du GLB réduite au nœud LOD0 et à son maillage, renommé comme la variante. Renvoie (nœud, document)."""
    doc, binary = read_glb(source)
    node = next(n for n in doc["nodes"] if n.get("name") == "LOD0")
    mesh = doc["meshes"][node["mesh"]]
    name = os.path.splitext(os.path.basename(destination))[0]
    mesh["name"] = name
    node["mesh"] = 0
    doc["meshes"], doc["nodes"] = [mesh], [node]
    doc["scenes"], doc["scene"] = [{"nodes": [0]}], 0
    text = json.dumps(doc, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    os.makedirs(os.path.dirname(destination), exist_ok=True)
    with open(destination, "wb") as f:
        f.write(struct.pack("<4sIIII", b"glTF", 2, 20 + len(text) + len(binary), len(text), 0x4E4F534A) + text + binary)
    return node, doc


class Textures:
    """Textures partagées du dossier d'une essence, importées une fois."""

    def __init__(self, library, destination):
        self.library = library
        self.destination = destination
        self.done = {}

    def get(self, species, stem, usage):
        key = (species, stem)
        if key not in self.done:
            couches = ground.CouchesTextures("", os.path.join(self.library, species))
            couches.destination = f"{self.destination}/{species}/Textures"
            texture = couches.get(f"{stem}.png", usage)
            if texture is not None:
                if usage == "normal":
                    texture.set_editor_property("flip_green_channel", True)  # convention glTF (+Y)
                elif stem != "bark":
                    # Équivalent de alpha_mip_scale de Vegetation.gdshader : la couverture du feuillage survit aux mipmaps.
                    texture.set_editor_property("do_scale_mips_for_alpha_coverage", True)
                    texture.set_editor_property("alpha_coverage_thresholds", unreal.Vector4(0.0, 0.0, 0.0, 0.5))
                unreal.EditorAssetLibrary.save_loaded_asset(texture)
            self.done[key] = texture
        return self.done[key]


def dress(instance, species, foliage, name, textures, masters, missing, height_m=10.0):
    """Instance d'une surface d'arbre : Bark opaque (M_RgBark), Leaves et Moss masqués (M_RgFoliage)."""
    bark = name == "Bark"
    stem = "bark" if bark else "moss" if name == "Moss" else foliage
    wanted = {"BaseColorTexture": textures.get(species, stem, "color")}
    if bark:
        wanted["NormalTexture"] = textures.get(species, "bark_n", "normal")
    absent = [p for p, t in wanted.items() if t is None]
    if absent or masters[bark] is None:
        missing.append(f"{species}:{name}:{'+'.join(absent) or 'maitre'}")
        return
    ground.reparent(instance, masters[bark], not bark)
    if not bark:
        overrides = instance.get_editor_property("base_property_overrides")
        overrides.set_editor_property("override_opacity_mask_clip_value", True)
        overrides.set_editor_property("opacity_mask_clip_value", 0.5)
        instance.set_editor_property("base_property_overrides", overrides)
    for param, texture in wanted.items():
        ground.set_texture(instance, param, texture)
    ground.set_scalar(instance, "VertexAO", 1.0)
    ground.set_scalar(instance, "TreeHeight", height_m)  # hauteur du modèle (m, échelle 1) : amplitude du vent (contrat-shader.md)
    ground.set_scalar(instance, "RoughnessFactor", 0.85 if name == "Moss" else 0.9)
    ground.set_scalar(instance, "Specular", 0.08)  # SPECULAR 0,2 de Godot : F0 = 0,16 s²
    MEL.update_material_instance(instance)
    unreal.EditorAssetLibrary.save_loaded_asset(instance)


def configure_mesh(mesh):
    nanite = mesh.get_editor_property("nanite_settings")
    nanite.set_editor_property("enabled", True)
    # Feuillage : la simplification Nanite garde la surface couverte au lieu d'éclaircir les couronnes lointaines.
    nanite.set_editor_property("shape_preservation", unreal.NaniteShapePreservation.PRESERVE_AREA)
    mesh.set_editor_property("nanite_settings", nanite)
    unreal.EditorAssetLibrary.save_loaded_asset(mesh)


def glb_wind_max(source):
    """bw maximal (u maximal de TEXCOORD_1) lu dans le GLB source, tous maillages."""
    doc, chunk = read_glb(source)
    binary = chunk[8:]  # en-tête du bloc BIN (longueur, type) écarté
    best = 0.0
    for mesh in doc["meshes"]:
        for primitive in mesh["primitives"]:
            index = primitive["attributes"].get("TEXCOORD_1")
            if index is None:
                continue
            accessor = doc["accessors"][index]
            view = doc["bufferViews"][accessor["bufferView"]]
            start = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
            stride = view.get("byteStride", 8)
            for i in range(accessor["count"]):
                best = max(best, struct.unpack_from("<f", binary, start + i * stride)[0])
    return best


def wind_layer(mesh, source):
    """(canaux UV du maillage importé, bw maximal) : bw = u de la couche `wind` (TEXCOORD_1, contrat-modele.md).
    bw lu sur le maillage importé (description de maillage) si l'API le donne, sinon dans le GLB source. Couche perdue : canaux < 2."""
    channels = unreal.StaticMeshEditorSubsystem().get_num_uv_channels(mesh, 0)
    best = 0.0
    try:
        for uv in mesh.get_static_mesh_description(0).get_vertex_instance_uvs(1):
            best = max(best, uv.x)
    except Exception:
        best = 0.0
    return (channels, best, "maillage") if best > 0.0 else (channels, glb_wind_max(source), "glb")


def import_models(stage, data, library, pipelines, importer):
    """Importe le LOD0 de chaque (essence, variante) utilisée ; renvoie {clé: (maillage, extras, écart de repère en cm)}."""
    foliage = foliage_stems(library)
    destination = f"/Game/Imported/Stages/{stage}/Vegetation"
    if unreal.EditorAssetLibrary.does_directory_exist(destination):
        unreal.EditorAssetLibrary.delete_directory(destination)
    temp = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_saved_dir()), "RgVegetation")
    textures = Textures(library, destination)
    masters = {bark: unreal.EditorAssetLibrary.load_asset(f"{ground.MAITRES}/{name}")
               for bark, name in ((True, "M_RgBark"), (False, "M_RgFoliage"))}
    models, missing, wind_log = {}, [], {}
    for species, variant in sorted({(t["species"], t["variant"]) for t in data["trees"]}):
        stem = f"{species}_v{variant}"
        source = os.path.join(library, species, stem + ".glb")
        if not os.path.exists(source):
            missing.append(f"glb:{stem}")
            continue
        node, doc = write_lod0(source, os.path.join(temp, stem + ".glb"))
        folder = f"{destination}/{species}/{stem}"
        paths = importer(os.path.join(temp, stem + ".glb"), folder, pipelines)
        meshes = [unreal.EditorAssetLibrary.load_asset(p) for p in paths]
        meshes = [m for m in meshes if isinstance(m, unreal.StaticMesh)]
        if len(meshes) != 1:
            missing.append(f"maillage:{stem}={len(meshes)}")
            continue
        mesh = meshes[0]
        names = {ground.nom_asset(m["name"]): m["name"] for m in doc["materials"]}
        for slot in mesh.get_editor_property("static_materials"):
            instance = slot.material_interface
            name = names.get(instance.get_name()) if instance is not None else None
            if name is None:
                missing.append(f"instance:{stem}:{slot.material_slot_name}")
                continue
            dress(instance, species, foliage.get(species, "leaves"), name, textures, masters, missing, float(node["extras"].get("heightM", 10.0)))
        configure_mesh(mesh)
        channels, bw, origin = wind_layer(mesh, source)
        old = wind_log.get(species, (99, 0.0, origin))
        wind_log[species] = (min(old[0], channels), max(old[1], bw), origin)
        # Repère attendu d'un maillage importé non cuit : point glTF (x, y, z) m -> (x, z, y) cm.
        acc = [doc["accessors"][p["attributes"]["POSITION"]] for p in doc["meshes"][0]["primitives"]]
        lo = [min(a["min"][i] for a in acc) for i in range(3)]
        hi = [max(a["max"][i] for a in acc) for i in range(3)]
        box = mesh.get_bounding_box()
        gap = max(abs(a - 100 * b) for a, b in zip((box.min.x, box.min.z, box.min.y, box.max.x, box.max.z, box.max.y), lo + hi))
        models[(species, variant)] = (mesh, node["extras"], gap)
    for species, (channels, bw, origin) in sorted(wind_log.items()):
        log(f"vegetation vent essence={species} canaux_uv={channels} bw_max={bw:.3f} source_bw={origin}")
    log(f"vegetation modeles={len(models)} ecart_repere_cm={max((m[2] for m in models.values()), default=-1):.3f} "
        f"manquants={','.join(missing) or 'aucun'}")
    return models


def scale_of(tree, extras):
    """Échelle de VegetationField.cs : hauteur voulue, couronne sous rMaxM ; 0 : arbre caché."""
    crown, limit = extras["crownRadiusM"], tree["rMaxM"]
    scale = max(ECHELLE_MIN, min(ECHELLE_MAX, min(tree["heightM"] / extras["heightM"], limit / crown)))
    if crown * scale > limit:
        scale = limit / crown if limit / crown >= ECHELLE_PLANCHER else 0.0
    return scale


def instance_transform(tree, scale, to_unreal):
    # Lacet Godot (+Y) de yawDeg sur le modèle : en repère Unreal, lacet 90 - yawDeg appliqué au maillage (x, z, y).
    return unreal.Transform(unreal.Vector(*to_unreal((tree["x"], tree["y"], tree["z"]))),
                            unreal.Rotator(0, 0, 90.0 - tree["yawDeg"]), unreal.Vector(scale, scale, scale))


def placement_gap(tree, scale, transform, to_unreal):
    """Écart (cm) entre l'instance et la formule de Godot appliquée au point modèle (3 ; 2 ; 1) m."""
    x, y, z = 3.0, 2.0, 1.0
    c, s = math.cos(math.radians(tree["yawDeg"])), math.sin(math.radians(tree["yawDeg"]))
    world = (tree["x"] + scale * (c * x + s * z), tree["y"] + scale * y, tree["z"] + scale * (-s * x + c * z))
    got = transform.transform_location(unreal.Vector(100 * x, 100 * z, 100 * y))
    return math.dist(to_unreal(world), (got.x, got.y, got.z))


def place(actors, data, models, to_unreal):
    """Acteur RgVegetation de la carte courante. arbres : arbres lus avec un modèle, cachés compris (compte de Godot)."""
    actor = actors.spawn_actor_from_class(unreal.RacingVegetation, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    actor.set_actor_label("RgVegetation")
    groups, total, hidden, worst = {}, 0, 0, 0.0
    for tree in data["trees"]:
        key = (tree["species"], tree["variant"])
        if key not in models:
            continue
        total += 1
        scale = scale_of(tree, models[key][1])
        if scale <= 0.0:
            hidden += 1
            continue
        transform = instance_transform(tree, scale, to_unreal)
        worst = max(worst, placement_gap(tree, scale, transform, to_unreal))
        groups.setdefault(key, []).append(transform)
    placed = sum(actor.add_species(f"{species}_v{variant}", models[(species, variant)][0], transforms)
                 for (species, variant), transforms in sorted(groups.items()))
    species = len({k[0] for k in groups})
    log(f"vegetation arbres={total} essences={species}")
    log(f"vegetation composants={len(groups)} instances={placed} caches={hidden} ecart_placement_cm={worst:.3f}")
    return {"trees": total, "species": species, "components": len(groups), "instances": placed, "hidden": hidden, "worstGapCm": worst}


def card_slots(mesh, replaced):
    """(emplacements remplacés par les arbres, emplacements du maillage)."""
    slots = mesh.get_editor_property("static_materials")
    hit = sum(1 for s in slots if s.material_interface is not None and s.material_interface.get_name() in replaced)
    return hit, len(slots)
