"""Arbres 3D d'une spéciale (contrat-sols.md, « Arbres ») : modèles importés en Nanite (LOD0 seul) et placés depuis la liste d'arbres de la description de scène.

Placement et échelle (limite de couronne comprise) : description de scène de la DLL (rg_scene.describe_stage, clé plants),
aucune règle recopiée ici. Journal : RG_IMPORT vegetation.
"""
import json
import math
import os
import struct
import zlib

import unreal

import rg_ground_import as ground
import rg_scene

MEL = unreal.MaterialEditingLibrary
# Variantes nues importées {(essence, variante) : maillage}, remplies par import_models, lues par place.
BARE = {}
# Rang de chaque essence dans la liste de l'hôte (ordre de speciesFoliage, comme SeasonView) et palettes d'automne importées {essence : texture}.
RANKS = {}
PALETTES = {}
# Couleur médiane (linéaire) de chaque palette d'automne {essence : LinearColor} : teinte du terrain lointain (plan 92).
MIDS = {}
# Atlas de feuillage fleuri importés {essence : texture} (phenology.json, bloomTexture) : posés sur les instances de feuillage à l'habillage.
BLOOMS = {}


def log(message):
    unreal.log("RG_IMPORT " + message)


def foliage_stems(scene):
    """{essence: nom de la texture de feuillage sans extension}, publié par l'hôte dans la description de scène (speciesFoliage)."""
    return rg_scene.species_foliage(scene)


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


    def bloom(self, species, relative):
        """Atlas de feuillage fleuri (plan 92, bloomTexture de phenology.json, relatif à vegetation/) ; même réglage que l'atlas feuillu ; None si absent."""
        key = (species, "bloom")
        if key not in self.done:
            couches = ground.CouchesTextures("", self.library)
            couches.destination = f"{self.destination}/{species}/Textures"
            texture = couches.get(relative.replace("\\", "/"), "color")
            if texture is not None:
                texture.set_editor_property("do_scale_mips_for_alpha_coverage", True)
                texture.set_editor_property("alpha_coverage_thresholds", unreal.Vector4(0.0, 0.0, 0.0, 0.5))
                unreal.EditorAssetLibrary.save_loaded_asset(texture)
            self.done[key] = texture
        return self.done[key]

    def palette(self, species):
        """Palette d'automne de l'essence (vegetation/palettes/<essence>.png, 256x1, plan 91) ; None si absente."""
        key = (species, "palette")
        if key not in self.done:
            couches = ground.CouchesTextures("", os.path.join(self.library, "palettes"))
            couches.destination = f"{self.destination}/Palettes"
            texture = couches.get(f"{species}.png", "color")
            if texture is not None:
                # Abscisse = luminance : bords tenus, sans mipmaps.
                texture.set_editor_property("address_x", unreal.TextureAddress.TA_CLAMP)
                texture.set_editor_property("address_y", unreal.TextureAddress.TA_CLAMP)
                texture.set_editor_property("mip_gen_settings", unreal.TextureMipGenSettings.TMGS_NO_MIPMAPS)
                unreal.EditorAssetLibrary.save_loaded_asset(texture)
            self.done[key] = texture
        return self.done[key]


def palette_mid(path):
    """Couleur du pixel central d'une palette PNG 8 bits RVB ou RVBA non entrelacée (comme SeasonLook.PaletteMedian côté Godot), sRGB vers linéaire ; None si illisible."""
    try:
        with open(path, "rb") as f:
            data = f.read()
        width, height, depth, kind, _, _, interlace = struct.unpack(">IIBBBBB", data[16:29])
        channels = {2: 3, 6: 4}.get(kind)
        if channels is None or depth != 8 or interlace:
            return None
        pos, chunks = 8, []
        while pos < len(data):
            size, tag = struct.unpack(">I4s", data[pos:pos + 8])
            if tag == b"IDAT":
                chunks.append(data[pos + 8:pos + 8 + size])
            pos += 12 + size
        raw = zlib.decompress(b"".join(chunks))
        stride, rows, previous = width * channels, [], bytearray(width * channels)
        for y in range(height):
            filt, line = raw[y * (stride + 1)], bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
            for i in range(stride):
                a = line[i - channels] if i >= channels else 0
                b = previous[i]
                c = previous[i - channels] if i >= channels else 0
                if filt == 1:
                    line[i] = (line[i] + a) & 255
                elif filt == 2:
                    line[i] = (line[i] + b) & 255
                elif filt == 3:
                    line[i] = (line[i] + (a + b) // 2) & 255
                elif filt == 4:
                    p = a + b - c
                    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                    line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
            rows.append(line)
            previous = line
        row, x = rows[height // 2], (width // 2) * channels
        srgb = [row[x + k] / 255.0 for k in range(3)]
        lin = [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in srgb]
        return unreal.LinearColor(lin[0], lin[1], lin[2], 1.0)
    except (OSError, ValueError, KeyError, struct.error, zlib.error, IndexError):
        return None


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
    if not bark:
        ground.set_scalar(instance, "SeasonLeaves", 0.0 if name == "Moss" else 1.0)  # saisons (plan 91) : feuillage seul, ni écorce ni mousse
        if name != "Moss" and BLOOMS.get(species) is not None:
            # Floraison (plan 92) : atlas fleuri mélangé à l'atlas feuillu avec le poids SeasonBloom (même découpe, mêmes UV).
            ground.set_texture(instance, "SeasonBloomTex", BLOOMS[species])
            ground.set_scalar(instance, "SeasonBloomTexOn", 1.0)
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


def import_models(stage, plants, library, pipelines, importer, scene):
    """Importe le LOD0 de chaque (essence, variante) utilisée ; renvoie {clé: (maillage, extras, écart de repère en cm)}."""
    foliage = foliage_stems(scene)
    destination = f"/Game/Imported/Stages/{stage}/Vegetation"
    if unreal.EditorAssetLibrary.does_directory_exist(destination):
        unreal.EditorAssetLibrary.delete_directory(destination)
    temp = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_saved_dir()), "RgVegetation")
    textures = Textures(library, destination)
    masters = {bark: unreal.EditorAssetLibrary.load_asset(f"{ground.MAITRES}/{name}")
               for bark, name in ((True, "M_RgBark"), (False, "M_RgFoliage"))}
    models, missing, wind_log = {}, [], {}
    BARE.clear()
    RANKS.clear()
    PALETTES.clear()
    MIDS.clear()
    BLOOMS.clear()
    RANKS.update({name: rank for rank, name in enumerate(foliage)})
    # Atlas fleuris : clé bloomTexture (relative à vegetation/) des speciesLooks de la description de scène, importés avant l'habillage.
    for species in sorted({p["species"] for p in plants}):
        relative = (scene.get("speciesLooks", {}).get(species) or {}).get("bloomTexture")
        if relative:
            BLOOMS[species] = textures.bloom(species, relative)

    def import_variant(species, variant, stem, source, temp, textures, masters, foliage, destination, importer, pipelines, missing):
        """Importe le LOD0 d'un GLB (feuillu ou nu) et habille ses surfaces ; renvoie (maillage, nœud, document) ou None."""
        node, doc = write_lod0(source, os.path.join(temp, stem + ".glb"))
        folder = f"{destination}/{species}/{stem}"
        paths = importer(os.path.join(temp, stem + ".glb"), folder, pipelines)
        meshes = [unreal.EditorAssetLibrary.load_asset(p) for p in paths]
        meshes = [m for m in meshes if isinstance(m, unreal.StaticMesh)]
        if len(meshes) != 1:
            missing.append(f"maillage:{stem}={len(meshes)}")
            return None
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
        return mesh, node, doc

    for species, variant in sorted({(p["species"], p["variant"]) for p in plants}):
        stem = f"{species}_v{variant}"
        source = os.path.join(library, species, stem + ".glb")
        if not os.path.exists(source):
            missing.append(f"glb:{stem}")
            continue
        imported = import_variant(species, variant, stem, source, temp, textures, masters, foliage, destination, importer, pipelines, missing)
        if imported is None:
            continue
        mesh, node, doc = imported
        # Variante nue (saisons, plan 91) : importée si le GLB existe ; absente (cuisson Blender à faire), l'essence garde ses cartes seules.
        bare_source = os.path.join(library, species, stem + "_bare.glb")
        if os.path.exists(bare_source):
            bare = import_variant(species, variant, stem + "_bare", bare_source, temp, textures, masters, foliage, destination, importer, pipelines, missing)
            if bare is not None:
                BARE[(species, variant)] = bare[0]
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
    for species in sorted({k[0] for k in models}):
        if os.path.exists(os.path.join(library, "palettes", species + ".png")):
            PALETTES[species] = textures.palette(species)
            MIDS[species] = palette_mid(os.path.join(library, "palettes", species + ".png"))
    for species, (channels, bw, origin) in sorted(wind_log.items()):
        log(f"vegetation vent essence={species} canaux_uv={channels} bw_max={bw:.3f} source_bw={origin}")
    log(f"vegetation modeles={len(models)} ecart_repere_cm={max((m[2] for m in models.values()), default=-1):.3f} "
        f"manquants={','.join(missing) or 'aucun'}")
    log(f"vegetation saisons nues={len(BARE)} palettes={len(PALETTES)} fleuris={sum(1 for t in BLOOMS.values() if t is not None)}")
    return models


def godot_tree(plant):
    """Arbre de la description (mètres ISO, lacet en radians) : pied en repère glTF/Godot de to_unreal, lacet Godot en degrés."""
    return {"at": rg_scene.godot_position(plant["position"]), "yawDeg": math.degrees(plant["yawRad"])}


def instance_transform(tree, scale, to_unreal):
    # Lacet Godot (+Y) de yawDeg sur le modèle : en repère Unreal, lacet 90 - yawDeg appliqué au maillage (x, z, y).
    return unreal.Transform(unreal.Vector(*to_unreal(tree["at"])),
                            unreal.Rotator(0, 0, 90.0 - tree["yawDeg"]), unreal.Vector(scale, scale, scale))


def placement_gap(tree, scale, transform, to_unreal):
    """Écart (cm) entre l'instance et la formule de Godot appliquée au point modèle (3 ; 2 ; 1) m."""
    x, y, z = 3.0, 2.0, 1.0
    c, s = math.cos(math.radians(tree["yawDeg"])), math.sin(math.radians(tree["yawDeg"]))
    at = tree["at"]
    world = (at[0] + scale * (c * x + s * z), at[1] + scale * y, at[2] + scale * (-s * x + c * z))
    got = transform.transform_location(unreal.Vector(100 * x, 100 * z, 100 * y))
    return math.dist(to_unreal(world), (got.x, got.y, got.z))


def place(actors, plants, models, to_unreal):
    """Acteur RgVegetation de la carte courante. arbres : arbres de la description avec un modèle, cachés compris (compte de Godot)."""
    actor = actors.spawn_actor_from_class(unreal.RacingVegetation, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    actor.set_actor_label("RgVegetation")
    groups, total, hidden, worst = {}, 0, 0, 0.0
    for plant in plants:
        key = (plant["species"], plant["variant"])
        if key not in models:
            continue
        total += 1
        scale = plant["scale"]
        if scale <= 0.0:
            hidden += 1
            continue
        tree = godot_tree(plant)
        transform = instance_transform(tree, scale, to_unreal)
        worst = max(worst, placement_gap(tree, scale, transform, to_unreal))
        groups.setdefault(key, []).append(transform)
    placed = sum(actor.add_species(f"{species}_v{variant}", models[(species, variant)][0], transforms, species, RANKS.get(species, -1),
                                   BARE.get((species, variant)), PALETTES.get(species),
                                   MIDS.get(species) or unreal.LinearColor(0.5, 0.4, 0.25, 1.0))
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
