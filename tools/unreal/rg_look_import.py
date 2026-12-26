"""Vocabulaire générique de la description de spéciale (clé look de rg_scene.describe_stage, plan 80) appliqué à l'import Unreal.

Un gestionnaire par valeur d'énumération ou par champ : HANDLERS. Sémantique reprise de Godot : le mode opaque ne vise que les
matériaux mélangés ; un spéculaire nul annule aussi le métal ; ombres et détail complet valent pour le maillage entier ; un calque
de surface ne vise que les matériaux que Godot passe au shader qui le porte (les autres sont journalisés « ignores »).
Journal : RG_IMPORT applied <Enum>.<Valeur> <nombre> (matériaux, acteurs, maillages ou lumières), pour chaque valeur du contenu.
"""
import json
import os
import re

import unreal

import rg_ground_import as ground
import rg_look_effects as effects
import rg_materials as rg
import rg_scene
import rg_vocab
import rg_wall_ground

MEL = unreal.MaterialEditingLibrary

# Familles de surface que Godot passe à TrackSurface (les autres gardent le matériau du glTF ou ont leur propre shader).
DETAILED_FAMILIES = ("beton", "metal", "pneus", "tole", "toile", "crepi")
SOIL_SPECULAR = 0.18   # le client Godot : SPECULAR 0,3, même F0 en spéculaire Unreal (2 s²)
ROAD_SPECULAR = 0.5    # le client Godot : SPECULAR 0,5

FULL_DETAIL_CULL_CM = 20000.0   # Godot : maillages à détail complet dessinés jusqu'à 200 m

# UrbanWater : (couleur profonde, claire (sRGB, comme Godot), longueur d'onde, pente, célérité, plages, rugosité, écume), par WaterKind.
WATERS = {
    "Sea": ((0.045, 0.16, 0.21), (0.10, 0.31, 0.33), 7.0, 0.16, 1.0, 45.0, 0.05, 0.0),
    "Pool": ((0.05, 0.38, 0.50), (0.30, 0.72, 0.76), 1.2, 0.07, 0.5, 6.0, 0.03, 0.0),
    "Fountain": ((0.07, 0.26, 0.31), (0.24, 0.50, 0.53), 0.9, 0.22, 1.4, 3.0, 0.06, 0.75),
}

# Godot : soleil d'énergie 1,4 ; Unreal : 100 000 lux (ARacingEnvironment). Une lampe Godot éclaire en d^-1,2 : même éclairement à 3 m.
LUX_PER_ENERGY = 100000.0 / 1.4
LIGHT_MATCH_METERS = 3.0
LIGHT_DROP_CM = 30.0            # la source est sous le luminaire, comme sous Godot


def log(message):
    unreal.log("RG_IMPORT " + message)


# --- matériaux : (instance, matériau glTF, valeur) -> True si posé ---

def base_override(instance, name, value):
    overrides = instance.get_editor_property("base_property_overrides")
    overrides.set_editor_property("override_" + name, True)
    overrides.set_editor_property(name, value)
    instance.set_editor_property("base_property_overrides", overrides)


def scalar_names(instance):
    return {str(n) for n in MEL.get_scalar_parameter_names(instance)}


def first_scalar(instance, candidates):
    """Pose le premier paramètre (nom, valeur) exposé par le parent de l'instance ; M_GLTF et les maîtres de sol ne les nomment pas pareil."""
    names = scalar_names(instance)
    for name, value in candidates:
        if name in names:
            ground.set_scalar(instance, name, value)
            return True
    return False


def alpha_opaque(instance, material, _):
    if material.get("alphaMode") != "BLEND":
        return False
    base_override(instance, "blend_mode", unreal.BlendMode.BLEND_OPAQUE)
    return True


def alpha_mask(instance, material, _):
    base_override(instance, "blend_mode", unreal.BlendMode.BLEND_MASKED)
    return True


def alpha_blend(instance, material, _):
    base_override(instance, "blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    return True


def alpha_cutoff(instance, material, value):
    base_override(instance, "opacity_mask_clip_value", value)
    first_scalar(instance, [("AlphaCutoff", value)])
    return True


def roughness_factor(instance, material, value):
    return first_scalar(instance, [("RoughnessFactor", value), ("RoughnessBase", value)])


def specular_factor(instance, material, value):
    applied = first_scalar(instance, [("SpecularFactor", value), ("Specular", 0.5 * min(1.0, value))])
    if value == 0:
        first_scalar(instance, [("MetallicFactor", 0.0)])
    return applied


def color_factor(instance, material, value):
    """Couleur du glTF fois le facteur linéaire du circuit ; sans paramètre BaseColor, le matériau est ignoré."""
    if "BaseColor" not in {str(n) for n in MEL.get_vector_parameter_names(instance)}:
        return False
    base = material.get("pbrMetallicRoughness", {}).get("baseColorFactor", [1, 1, 1, 1])
    ground.set_vector(instance, "BaseColor", [base[0] * value[0], base[1] * value[1], base[2] * value[2], base[3]])
    return True


def double_sided(instance, material, value):
    base_override(instance, "two_sided", bool(value))
    return True


def anisotropic(instance, material, textures):
    """textures : textures importées du matériau glTF ; filtre du groupe World, anisotrope."""
    for texture in textures:
        texture.set_editor_property("lod_group", unreal.TextureGroup.TEXTUREGROUP_WORLD)
        texture.set_editor_property("filter", unreal.TextureFilter.TF_DEFAULT)
        unreal.EditorAssetLibrary.save_loaded_asset(texture)
    return bool(textures)


# --- calques de surface : (StageLook, instance, nom glTF, entrée layers) -> True si posé ---

def parent_name(instance):
    parent = instance.get_editor_property("parent")
    return parent.get_name() if parent is not None else ""


def layer_streaks(look, instance, name, layer):
    if look.families.get(name) not in DETAILED_FAMILIES or not look.surface(instance, name):
        return False
    ground.set_scalar(instance, "StreakStrength", layer["strength"] or 0.0)
    return True


def layer_wall_blocks(look, instance, name, layer):
    if look.families.get(name) != "beton" or not look.surface(instance, name):
        return False
    for parameter, key in (("WallAlbedoMax", "albedoMax"), ("WallJointSpacing", "jointSpacing"), ("WallTop", "top"), ("WallWear", "wear")):
        ground.set_scalar(instance, parameter, layer[key])
    wall_ground = look.wall_ground()
    if wall_ground is not None:
        texture, rect, altitude = wall_ground
        ground.set_texture(instance, "WallGroundTex", texture)
        ground.set_vector(instance, "WallGroundRect", rect)
        ground.set_vector(instance, "WallGroundAltitude", altitude)
    return True


def layer_slab_tint(look, instance, name, layer):
    if parent_name(instance) != "M_RgMultilayer" or not layer["tint"] or MEL.get_material_instance_scalar_parameter_value(instance, "ReplaceBase") > 0.5:
        return False
    ground.set_scalar(instance, "SlabTint", layer["tint"])
    ground.set_vector(instance, "SlabCells", [layer["cells"][0], layer["cells"][1], 0.0, 0.0])
    return True


def layer_soil_detail(look, instance, name, layer):
    ref = look.gltf.get(name, {}).get("pbrMetallicRoughness", {}).get("baseColorTexture")
    texture = ground.texture_gltf(look.doc, look.textures, look.stem, ref) if ref else None
    if name not in look.soils or parent_name(instance) != "M_RgGroundSimple" or texture is None:
        return False
    ground.set_texture(instance, "SoilTexture", texture)
    ground.set_scalar(instance, "SoilDetail", 1.0)
    ground.set_scalar(instance, "Specular", SOIL_SPECULAR)
    for parameter, key in (("SoilTile", "tile"), ("SoilRelief", "relief"), ("SoilPebble", "pebble"), ("SoilTintScale", "tintScale")):
        if layer[key] is not None:   # absent : défaut du maître, celui de Godot
            ground.set_scalar(instance, parameter, layer[key])
    return True


def layer_road_tone(look, instance, name, layer):
    if parent_name(instance) == "M_RgMultilayer":   # asphalte multicouche (ac_ml_*) : matrice après SlabTint, le reste du matériau inchangé
        color = layer.get("color")
        return color is not None and set_matrix(instance, "Road", color)
    if name not in look.roads or not look.surface(instance, name):
        return False
    ground.set_scalar(instance, "Specular", ROAD_SPECULAR)
    color = layer.get("color")
    if color is not None:   # absente : identité du maître, image inchangée
        set_matrix(instance, "Road", color)
    ground.set_scalar(instance, "RoadRoughness", layer["roughness"] or 0.0)
    return True


def set_matrix(instance, prefix, matrix):
    """Matrice de couleur publiée (neuf nombres, ligne par ligne) en trois vecteurs <prefix>Matrix0-2 du matériau ; False si le maître ne les expose pas."""
    if f"{prefix}Matrix0" not in {str(n) for n in MEL.get_vector_parameter_names(instance)}:
        return False
    for row in range(3):
        ground.set_vector(instance, f"{prefix}Matrix{row}", [matrix[3 * row], matrix[3 * row + 1], matrix[3 * row + 2], 1.0])
    return True


def grass_matrix(instance, matrix):
    return set_matrix(instance, "Grass", matrix)


def foliage_matrix(instance, matrix):
    return set_matrix(instance, "Foliage", matrix)


# --- ombres : (composant du maillage) ---

def shadows_default(component):
    pass


def shadows_two_sided(component):
    component.set_editor_property("cast_shadow_as_two_sided", True)


def shadows_off(component):
    component.set_editor_property("cast_shadow", False)


# --- détail complet : (maillage) ---

def keep_full_detail(mesh):
    """Ni Nanite ni niveaux de détail automatiques ; la distance de dessin est posée sur l'acteur (finish_actor)."""
    nanite = mesh.get_editor_property("nanite_settings")
    nanite.set_editor_property("enabled", False)
    mesh.set_editor_property("nanite_settings", nanite)
    unreal.EditorStaticMeshLibrary.remove_lods(mesh)


# --- eau : (instance) ---

def linear(channel):
    return channel / 12.92 if channel <= 0.04045 else ((channel + 0.055) / 1.055) ** 2.4


def water(kind):
    """Matériau opaque re-parenté sur M_RgWater (les autres sont journalisés « ignores »)."""
    deep, shallow, length, slope, speed, patches, roughness, foam = WATERS[kind]
    def apply(instance):
        master = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/M_RgWater")
        if master is None or instance.get_blend_mode() != unreal.BlendMode.BLEND_OPAQUE:
            return False
        ground.reparent(instance, master, False)
        for parameter, color in (("DeepColor", deep), ("ShallowColor", shallow)):
            ground.set_vector(instance, parameter, [linear(c) for c in color] + [1.0])
        for parameter, value in (("WaveLength", length), ("WaveSlope", slope), ("WaveSpeed", speed), ("PatchSize", patches),
                                 ("Roughness", roughness), ("Foam", foam)):
            ground.set_scalar(instance, parameter, value)
        return True
    return apply


# --- sol herbeux : (instance de sol ou de brins, valeur) -> True si le parent l'expose ---

def ground_classic(instance, _):
    return True


def ground_varied(instance, _):
    """Bande de bord de piste : champ publié par l'hôte pour ce seul style, déjà lu par le sol et les brins."""
    return True


def ground_tint(instance, value):
    return first_scalar(instance, [("GroundTint", value)])


def ground_max_luma(instance, value):
    return first_scalar(instance, [("GroundMaxLuma", value)])


def ground_backlight(instance, value):
    return first_scalar(instance, [("GroundBacklight", value)])


# --- vent : (StageLook, composant, maillage, entrée nodes) -> True si posé ---

def wind_sway(look, component, mesh, behavior):
    frame = look.flag_frames().get(mesh.get_name())
    if frame is None:
        look.missing.append(f"drapeau:{mesh.get_name()}")
        return False
    posed = False
    for index, slot in enumerate(mesh.get_editor_property("static_materials")):
        if slot.material_interface is None:
            continue
        source = look.gltf_assets.get(slot.material_interface.get_name(), {})
        instance = effects.flag_instance(f"/Game/Imported/Stages/{look.stage}/Drapeaux", f"MI_{mesh.get_name()}_{index}",
                                         source, look.doc, look.textures, look.stem, look.missing)
        if instance is None:
            continue
        effects.set_flag_frame(instance, frame, behavior["amplitude"], behavior["frequency"], look.to_unreal)
        component.set_material(index, instance)
        posed = True
    return posed


# --- bord de piste : (maillage du modèle, identifiant, journal des manques) -> nombre de matériaux posés ---

def trackside_dress(mesh, asset, missing, master_name, setup, only=None):
    """Passe chaque emplacement du maillage (seul celui dont le nom contient only, s'il est donné) sur le maître en gardant sa texture et son facteur de couleur ; setup(instance) pose le reste."""
    master = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/{master_name}")
    if master is None:
        missing.append(f"maitre:{master_name}")
        return 0
    posed = 0
    for slot in mesh.get_editor_property("static_materials"):
        if only is not None and only not in str(slot.material_slot_name):
            continue
        instance = slot.material_interface
        if not isinstance(instance, unreal.MaterialInstanceConstant):
            missing.append(f"instance:{asset}:{slot.material_slot_name}")
            continue
        texture = MEL.get_material_instance_texture_parameter_value(instance, "BaseColorTexture")
        color = MEL.get_material_instance_vector_parameter_value(instance, "BaseColor")
        ground.reparent(instance, master, True)
        if texture is not None:
            ground.set_texture(instance, "BaseColorTexture", texture)
        ground.set_vector(instance, "BaseColor", [color.r, color.g, color.b, 1.0])
        setup(instance)
        MEL.update_material_instance(instance)
        unreal.EditorAssetLibrary.save_loaded_asset(instance)
        posed += 1
    return posed


def trackside_none(mesh, asset, missing):
    return 0


def trackside_person_sway(mesh, asset, missing):
    """Balancement des personnages : M_RgPersonSway, décalage de position (World Position Offset) selon la formule du contrat."""
    return trackside_dress(mesh, asset, missing, "M_RgPersonSway", lambda instance: None)


def trackside_flag_wave(mesh, asset, missing):
    """Drapeau du bord de piste : M_RgFlag (ondes de wind_sway) en repère d'instance (FlagLocal), sur le seul tissu du modèle."""
    def setup(instance):
        ground.set_scalar(instance, "FlagLocal", 1.0)
        ground.set_scalar(instance, "UseAlpha", 0.0)
    posed = trackside_dress(mesh, asset, missing, "M_RgFlag", setup, only=f"{asset}_flag")
    if posed == 0:
        missing.append(f"tissu:{asset}")
    return posed


# --- émetteurs : (acteur, tirage, entrée emitters, to_unreal) ---

def emitter_water_jet(actor, draw, emitter, to_unreal):
    return effects.water_jet(actor, draw, emitter, to_unreal)


# --- lumières ---

def point_light(actors, light, location):
    actor = actors.spawn_actor_from_class(unreal.PointLight, location, unreal.Rotator(0, 0, 0))
    if actor is None:
        return None
    component = actor.get_component_by_class(unreal.PointLightComponent)
    component.set_editor_property("mobility", unreal.ComponentMobility.MOVABLE)
    component.set_editor_property("intensity_units", unreal.LightUnits.CANDELAS)
    component.set_editor_property("intensity", light["energy"] * LUX_PER_ENERGY * LIGHT_MATCH_METERS ** -1.2 * LIGHT_MATCH_METERS ** 2)
    r, g, b = (int(round(255 * max(0.0, min(1.0, c)))) for c in light["color"])
    component.set_editor_property("light_color", unreal.Color(r=r, g=g, b=b, a=255))
    component.set_editor_property("attenuation_radius", 100.0 * light["range"])
    component.set_editor_property("cast_shadows", bool(light["castsShadows"]))
    component.set_editor_property("specular_scale", 0.4)
    component.set_editor_property("indirect_lighting_intensity", 0.3)
    component.set_editor_property("volumetric_scattering_intensity", 0.0)
    component.set_editor_property("max_draw_distance", 19000.0)
    component.set_editor_property("max_distance_fade_range", 4000.0)
    return actor


# --- végétation : (instance de feuillage d'un arbre 3D, seuil) ---

def alpha_cutoff_floor(instance, floor):
    """Seuil du masque relevé au moins au plancher (les arbres coupent déjà à 0,5, au-dessus des planchers admis : 0,45 au plus)."""
    overrides = instance.get_editor_property("base_property_overrides")
    if not overrides.get_editor_property("override_opacity_mask_clip_value"):
        return False
    base_override(instance, "opacity_mask_clip_value", max(float(overrides.get_editor_property("opacity_mask_clip_value")), floor))
    return True


# --- qualité : niveau de scalabilité Unreal (RG_QUALITY_*, 0 Bas à 3 Ultra) d'un calque ---

def min_quality(level):
    """Pose MinQuality sur les matériaux dont le maître l'expose ; il le compare à RenderQuality de MPC_RgWeather."""
    def apply(instance):
        return first_scalar(instance, [("MinQuality", level)])
    return apply


HANDLERS = {
    ("GltfAlphaMode", "Opaque"): alpha_opaque,
    ("GltfAlphaMode", "Mask"): alpha_mask,
    ("GltfAlphaMode", "Blend"): alpha_blend,
    ("MaterialOverride", "AlphaCutoff"): alpha_cutoff,
    ("MaterialOverride", "RoughnessFactor"): roughness_factor,
    ("MaterialOverride", "SpecularFactor"): specular_factor,
    ("MaterialOverride", "ColorFactor"): color_factor,
    ("MaterialOverride", "DoubleSided"): double_sided,
    ("MaterialOverride", "Anisotropic"): anisotropic,
    ("SurfaceLayerKind", "Streaks"): layer_streaks,
    ("SurfaceLayerKind", "SlabTint"): layer_slab_tint,
    ("SurfaceLayerKind", "WallBlocks"): layer_wall_blocks,
    ("SurfaceLayerKind", "SoilDetail"): layer_soil_detail,
    ("SurfaceLayerKind", "RoadTone"): layer_road_tone,
    ("ShadowMode", "Default"): shadows_default,
    ("ShadowMode", "TwoSided"): shadows_two_sided,
    ("ShadowMode", "Off"): shadows_off,
    ("NodeBehaviorKind", "KeepFullDetail"): keep_full_detail,
    ("NodeBehaviorKind", "WindSway"): wind_sway,
    ("TracksideBehaviorKind", "None"): trackside_none,
    ("TracksideBehaviorKind", "PersonSway"): trackside_person_sway,
    ("TracksideBehaviorKind", "FlagWave"): trackside_flag_wave,
    ("WaterKind", "Sea"): water("Sea"),
    ("WaterKind", "Pool"): water("Pool"),
    ("WaterKind", "Fountain"): water("Fountain"),
    ("GroundStyle", "Classic"): ground_classic,
    ("GroundStyle", "Varied"): ground_varied,
    ("GroundLook", "Tint"): ground_tint,
    ("GroundLook", "MaxLuma"): ground_max_luma,
    ("GroundLook", "Backlight"): ground_backlight,
    ("EmitterKind", "WaterJet"): emitter_water_jet,
    ("LightKind", "Point"): point_light,
    ("VegetationLook", "AlphaCutoffFloor"): alpha_cutoff_floor,
    ("VegetationLook", "Grass"): grass_matrix,
    ("VegetationLook", "Foliage"): foliage_matrix,
    ("HostRenderQuality", "Low"): min_quality(0),
    ("HostRenderQuality", "Medium"): min_quality(1),
    ("HostRenderQuality", "High"): min_quality(2),
    ("HostRenderQuality", "Ultra"): min_quality(3),
}


def verifier_gestionnaires():
    """Une valeur de chaque énumération de rg_vocab.py sans entrée HANDLERS arrête l'import, comme check-boundary.ps1."""
    manquants = [f"{enum}.{valeur}" for enum, valeurs in rg_vocab.VOCABULARY.items() for valeur in valeurs if (enum, valeur) not in HANDLERS]
    if manquants:
        raise RuntimeError("sans gestionnaire dans HANDLERS : " + ", ".join(manquants))


verifier_gestionnaires()


class StageLook:
    """Application du vocabulaire à une spéciale importée. root : dossier d'assets du GLB ; doc : GLB lu ;
    world_matrices et apply : transformations des nœuds glTF (import_content.py), pour l'altitude de chaussée des murs."""

    def __init__(self, scene, stage, root, doc, stem, glb, world_matrices, apply, to_unreal):
        if "look" not in scene or "materials" not in scene["look"]:
            raise RuntimeError("description de la piste sans vocabulaire (look) : DLL de l'hôte périmée (tools/native/publish-host.ps1)")
        self.look = scene["look"]
        self.description = scene
        self.stage, self.root, self.doc, self.stem = stage, root, doc, stem
        self.to_unreal = to_unreal
        self.glb, self.world_matrices, self.apply = glb, world_matrices, apply
        self.gltf = {m.get("name"): m for m in doc.get("materials", [])}
        self.gltf_assets = {ground.nom_asset(m.get("name", "")): m for m in doc.get("materials", [])}
        self.grass_names = scene["grassMaterials"]
        self.textures = ground.textures_importees(root)
        self.families = scene["families"]
        self.soils = set(scene["soilMaterials"]) | set(scene["roles"]["soilLook"])
        self.roads = rg_scene.road_names(scene) | set(scene["roles"]["road"])
        self.axis_roads = rg_scene.road_names(scene, ("road",)) | set(scene["roles"]["road"])
        self.grounds = set(rg_scene.multilayer_entries(scene)) | self.soils | set(scene["grassMaterials"])
        self.surfaces = set()
        self._wall_ground = False
        self.counts = {}
        self.missing = []
        self.shadows = {ground.nom_asset(name): entry["shadows"] for entry in self.look["materials"] if entry["shadows"]
                        for name in entry["match"]}
        self.full_detail = set()
        self.sway = {}
        self._flag_frames = None
        for behavior in self.look["nodes"]:
            if behavior["kind"] == "KeepFullDetail":
                self.full_detail |= {ground.nom_asset(name) for name in behavior["nodes"]}
            else:
                self.sway.update({ground.nom_asset(name): behavior for name in behavior["nodes"]})
        if self.sway:
            self.count("NodeBehaviorKind", "WindSway", 0)
        for shadow in self.shadows.values():
            self.count("ShadowMode", shadow, 0)
        if self.full_detail:
            self.count("NodeBehaviorKind", "KeepFullDetail", 0)

    def count(self, enum, value, step=1):
        if enum in rg_vocab.VOCABULARY and value not in rg_vocab.VOCABULARY[enum]:
            raise RuntimeError(f"{enum}.{value} hors vocabulaire : rg_vocab.py périmé")
        self.counts[(enum, value)] = self.counts.get((enum, value), 0) + step

    def instance(self, name):
        path = f"{self.root}/Materials/{ground.nom_asset(name)}"
        asset = unreal.EditorAssetLibrary.load_asset(path) if unreal.EditorAssetLibrary.does_asset_exist(path) else None
        if isinstance(asset, unreal.MaterialInstanceConstant):
            return asset
        self.missing.append(f"instance:{name}")
        return None

    def save(self, instance):
        MEL.update_material_instance(instance)
        unreal.EditorAssetLibrary.save_loaded_asset(instance)

    def material_textures(self, material):
        pbr = material.get("pbrMetallicRoughness", {})
        refs = (pbr.get("baseColorTexture"), pbr.get("metallicRoughnessTexture"), material.get("normalTexture"))
        return [t for t in (ground.texture_gltf(self.doc, self.textures, self.stem, ref) for ref in refs if ref) if t is not None]

    def surface(self, instance, name):
        """Matériau opaque hors sols : re-parenté une fois sur M_RgSurfaceLayers avec les valeurs du glTF. False : non éligible."""
        material = self.gltf.get(name, {})
        if name in self.grounds or material.get("alphaMode", "OPAQUE") != "OPAQUE":
            return False
        if name in self.surfaces:
            return True
        master = unreal.EditorAssetLibrary.load_asset(f"{ground.MAITRES}/M_RgSurfaceLayers")
        if master is None:
            self.missing.append("maitre:M_RgSurfaceLayers")
            return False
        fill = ground.fill_imported(instance, material, self.doc, self.textures, self.stem, "sol", self.missing, name)
        ground.reparent(instance, master, material.get("doubleSided", False))
        fill()
        ground.set_scalar(instance, "MetallicFactor", material.get("pbrMetallicRoughness", {}).get("metallicFactor", 1.0))
        self.surfaces.add(name)
        return True

    def wall_ground(self):
        """Texture d'altitude de la chaussée, construite au premier mur (None sans chaussée)."""
        if self._wall_ground is False:
            self._wall_ground = rg_wall_ground.build(self.description, f"{self.root}/RgWallGround", self.stem)
            if self._wall_ground is None:
                self.missing.append("altitude-chaussee")
        return self._wall_ground

    def layers(self):
        """Calques de surface, puis leur qualité minimale (un seul scalaire par matériau : la dernière entrée prime)."""
        ignored = []
        for layer in self.look["layers"]:
            key = ("SurfaceLayerKind", layer["kind"])
            quality = ("HostRenderQuality", layer["minQuality"])
            self.count(*key, 0)
            self.count(*quality, 0)
            for name in layer["match"]:
                instance = self.instance(name)
                if instance is None:
                    continue
                if not HANDLERS[key](self, instance, name, layer):
                    ignored.append(f"{layer['kind']}:{name}")
                    continue
                self.count(*key)
                if HANDLERS[quality](instance):
                    self.count(*quality)
                self.save(instance)
        if ignored:
            log(f"description look.layers ignores={','.join(ignored)}")

    def materials(self):
        """Après le re-parentage des sols et avant la carte : le mode de mélange décide de Nanite. Les calques d'abord :
        leur re-parentage efface les paramètres, les réglages materials viennent ensuite."""
        self.layers()
        fields = (("alphaCutoff", "AlphaCutoff"), ("roughnessFactor", "RoughnessFactor"), ("specularFactor", "SpecularFactor"),
                  ("colorFactor", "ColorFactor"), ("doubleSided", "DoubleSided"), ("anisotropic", "Anisotropic"))
        colors = {}  # facteurs cumulés : les entrées d'une même matière se multiplient, comme sous Godot
        for entry in self.look["materials"]:
            wanted = [("MaterialOverride", field, entry[key]) for key, field in fields if entry.get(key) is not None]
            if entry["alphaMode"]:
                wanted.insert(0, ("GltfAlphaMode", entry["alphaMode"], None))
            for enum, value, _ in wanted:
                self.count(enum, value, 0)
            for name in entry["match"] if wanted else []:
                instance = self.instance(name)
                if instance is None:
                    continue
                for enum, value, parameter in wanted:
                    material = self.gltf.get(name, {})
                    if value == "Anisotropic":
                        parameter = self.material_textures(material) if parameter else []
                    elif value == "ColorFactor":
                        parameter = colors[name] = [a * b for a, b in zip(colors.get(name, [1, 1, 1]), parameter)]
                    if HANDLERS[(enum, value)](instance, material, parameter):
                        self.count(enum, value)
                self.save(instance)
        self.water()

    def water(self):
        """En dernier : le re-parentage remplace tout, comme le shader d'eau de Godot."""
        ignored = []
        for entry in self.look["water"]:
            key = ("WaterKind", entry["kind"])
            self.count(*key, 0)
            for name in entry["match"]:
                instance = self.instance(name)
                if instance is None:
                    continue
                if not HANDLERS[key](instance):
                    ignored.append(f"{entry['kind']}:{name}")
                    continue
                self.count(*key)
                self.save(instance)
        if ignored:
            log(f"description look.water ignores={','.join(ignored)}")

    def ground(self, blades):
        """Après grass.prepare (qui efface les paramètres des brins). blades : surfaces (nom, instance, coins, UV) de l'herbe ;
        les sols visés sont les instances des matériaux d'herbe opaques."""
        entry = self.look["ground"]
        matrix = (self.look["vegetation"] or {}).get("grass")
        if not entry and not matrix:
            return
        instances = [surface[1] for surface in blades]
        for name in self.grass_names:
            instance = self.instance(name)
            if instance is not None and parent_name(instance) == "M_RgGroundSimple":
                instances.append(instance)
        wanted = []
        if entry:
            wanted = [(("GroundStyle", entry["style"]), None)]
            wanted += [(("GroundLook", field), entry[key]) for key, field in (("tint", "Tint"), ("maxLuma", "MaxLuma"), ("backlight", "Backlight"))
                       if entry[key]]
        if matrix:
            wanted.append((("VegetationLook", "Grass"), matrix))
        for key, _ in wanted:
            self.count(*key, 0)
        for instance in instances:
            for key, value in wanted:
                if HANDLERS[key](instance, value):
                    self.count(*key)
            self.save(instance)

    def grass_season(self):
        """Sols d'herbe selon la saison (plan 91) : GrassSurface = 1 sur les instances de sol des matériaux d'herbe (M_RgGroundSimple, ou M_RgMultilayer
        dont la base est remplacée) ; GrassGreen de MPC_RgWeather jaunit alors leur couleur. Sans exposition du maître (périmé) : ignoré et journalisé."""
        done, missing = 0, 0
        for name in self.grass_names:
            if name in self.soils:
                continue
            instance = self.instance(name)
            if instance is None:
                continue
            if first_scalar(instance, [("GrassSurface", 1.0)]):
                self.save(instance)
                done += 1
            else:
                missing += 1
        log(f"description saisons herbe sols={done} sans_parametre={missing}")

    def vegetation(self, models):
        """models : {clé : (maillage, extras, écart)} des arbres 3D importés."""
        vegetation = self.look["vegetation"] or {}
        floor, matrix = vegetation.get("alphaCutoffFloor"), vegetation.get("foliage")
        if floor is None and not matrix:
            return
        wanted = ([(("VegetationLook", "AlphaCutoffFloor"), floor)] if floor is not None else []) + ([(("VegetationLook", "Foliage"), matrix)] if matrix else [])
        for key, _ in wanted:
            self.count(*key, 0)
        instances = {}
        for mesh, _, _ in models.values():
            for slot in mesh.get_editor_property("static_materials"):
                if slot.material_interface is not None:
                    instances[slot.material_interface.get_path_name()] = slot.material_interface
        for instance in instances.values():
            done = False
            for key, value in wanted:
                if HANDLERS[key](instance, value):
                    self.count(*key)
                    done = True
            if done:
                self.save(instance)

    def slot_names(self, mesh):
        return [s.material_interface.get_name() for s in mesh.get_editor_property("static_materials") if s.material_interface is not None]

    def flag_frames(self):
        if self._flag_frames is None:
            self._flag_frames = effects.flag_frames(self.glb, self.doc, set(self.sway), self.world_matrices, self.apply)
        return self._flag_frames

    def finish_mesh(self, mesh):
        """Détail complet ou vent : renvoie True (le maillage quitte Nanite)."""
        swaying = mesh.get_name() in self.sway
        if swaying:
            nanite = mesh.get_editor_property("nanite_settings")
            nanite.set_editor_property("enabled", False)
            mesh.set_editor_property("nanite_settings", nanite)
            frame = self.flag_frames().get(mesh.get_name())
            if frame is not None:   # bornes élargies : le tissu déplacé n'est pas coupé au bord de l'écran (0,4 m pour 1,5 m)
                margin = 100.0 * 0.4 * frame[2] / 1.5
                extension = unreal.Vector(margin, margin, margin)
                mesh.set_editor_property("positive_bounds_extension", extension)
                mesh.set_editor_property("negative_bounds_extension", extension)
        if not self.full_detail.intersection(self.slot_names(mesh)):
            return swaying
        HANDLERS[("NodeBehaviorKind", "KeepFullDetail")](mesh)
        self.count("NodeBehaviorKind", "KeepFullDetail")
        return True

    def finish_actor(self, component, mesh):
        """Ombres du premier matériau nommé du maillage, distance de dessin des maillages à détail complet."""
        names = self.slot_names(mesh)
        shadow = next((self.shadows[n] for n in names if n in self.shadows), None)
        if shadow:
            HANDLERS[("ShadowMode", shadow)](component)
            self.count("ShadowMode", shadow)
        if self.full_detail.intersection(names):
            component.set_editor_property("ld_max_draw_distance", FULL_DETAIL_CULL_CM)
        behavior = self.sway.get(mesh.get_name())
        if behavior is not None and HANDLERS[("NodeBehaviorKind", behavior["kind"])](self, component, mesh, behavior):
            self.count("NodeBehaviorKind", behavior["kind"])

    def emitters(self, actors):
        jets = self.look["emitters"]
        if not jets:
            return
        for emitter in jets:
            self.count("EmitterKind", emitter["kind"], 0)
        actor = effects.fountain_actor(actors, self.missing)
        if actor is None:
            return
        draw = effects.new_draw()
        for emitter in jets:
            HANDLERS[("EmitterKind", emitter["kind"])](actor, draw, emitter, self.to_unreal)
            self.count("EmitterKind", emitter["kind"])
        effects.mist(actor, draw, jets, self.to_unreal)

    def lights(self, actors):
        for index, light in enumerate(self.look["lights"]):
            key = ("LightKind", light["kind"])
            x, y, z = self.to_unreal(rg_scene.godot_position(light["position"]))
            actor = HANDLERS[key](actors, light, unreal.Vector(x, y, z - LIGHT_DROP_CM))
            if actor is not None:
                actor.set_actor_label(f"RgLight{index}")
                self.count(*key)

    def report(self):
        for (enum, value), number in sorted(self.counts.items()):
            log(f"applied {enum}.{value} {number}")
        if self.missing:
            log(f"description look manquants={','.join(sorted(set(self.missing)))}")
        return {f"{enum}.{value}": number for (enum, value), number in sorted(self.counts.items())}
