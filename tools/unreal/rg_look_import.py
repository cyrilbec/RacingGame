"""Vocabulaire générique de la description de spéciale (clé look de rg_scene.describe_stage, plan 80) appliqué à l'import Unreal.

Un gestionnaire par valeur d'énumération ou par champ : HANDLERS. Sémantique reprise de Godot : le mode opaque ne vise que les
matériaux mélangés ; un spéculaire nul annule aussi le métal ; ombres et détail complet valent pour le maillage entier ; un calque
de surface ne vise que les matériaux que Godot passe au shader qui le porte (les autres sont journalisés « ignores »).
Journal : RG_IMPORT applied <Enum>.<Valeur> <nombre> (matériaux, acteurs, maillages ou lumières), pour chaque valeur du contenu.
"""
import unreal

import rg_ground_import as ground
import rg_scene
import rg_vocab
import rg_wall_ground

MEL = unreal.MaterialEditingLibrary

# Familles de surface que Godot passe à TrackSurface (les autres gardent le matériau du glTF ou ont leur propre shader).
DETAILED_FAMILIES = ("beton", "metal", "pneus", "tole", "toile", "crepi")
SOIL_SPECULAR = 0.18   # SoilGround.gdshader : SPECULAR 0,3, même F0 en spéculaire Unreal (2 s²)
ROAD_SPECULAR = 0.5    # RoadSurface.gdshader : SPECULAR 0,5

FULL_DETAIL_CULL_CM = 20000.0   # Godot : maillages à détail complet dessinés jusqu'à 200 m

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
    if name not in look.roads or not look.surface(instance, name):
        return False
    ground.set_scalar(instance, "Specular", ROAD_SPECULAR)
    ground.set_scalar(instance, "RoadAlbedo", 1.0 if layer["albedo"] is None else layer["albedo"])
    ground.set_scalar(instance, "RoadRoughness", layer["roughness"] or 0.0)
    return True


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
    ("LightKind", "Point"): point_light,
    ("VegetationLook", "AlphaCutoffFloor"): alpha_cutoff_floor,
    ("HostRenderQuality", "Low"): min_quality(0),
    ("HostRenderQuality", "Medium"): min_quality(1),
    ("HostRenderQuality", "High"): min_quality(2),
    ("HostRenderQuality", "Ultra"): min_quality(3),
}


class StageLook:
    """Application du vocabulaire à une spéciale importée. root : dossier d'assets du GLB ; doc : GLB lu ;
    world_matrices et apply : transformations des nœuds glTF (import_content.py), pour l'altitude de chaussée des murs."""

    def __init__(self, scene, root, doc, stem, glb, world_matrices, apply):
        if "look" not in scene or "materials" not in scene["look"]:
            raise RuntimeError("description de la piste sans vocabulaire (look) : DLL de l'hôte périmée (tools/native/publish-host.ps1)")
        self.look = scene["look"]
        self.root, self.doc, self.stem = root, doc, stem
        self.glb, self.world_matrices, self.apply = glb, world_matrices, apply
        self.gltf = {m.get("name"): m for m in doc.get("materials", [])}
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
        for behavior in self.look["nodes"]:
            if behavior["kind"] == "KeepFullDetail":
                self.full_detail |= {ground.nom_asset(name) for name in behavior["nodes"]}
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
            self._wall_ground = rg_wall_ground.build(self.glb, self.doc, self.axis_roads, f"{self.root}/RgWallGround", self.stem,
                                                     self.world_matrices, self.apply)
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
                  ("doubleSided", "DoubleSided"), ("anisotropic", "Anisotropic"))
        for entry in self.look["materials"]:
            wanted = [("MaterialOverride", field, entry[key]) for key, field in fields if entry[key] is not None]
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
                    if HANDLERS[(enum, value)](instance, material, parameter):
                        self.count(enum, value)
                self.save(instance)

    def vegetation(self, models):
        """models : {clé : (maillage, extras, écart)} des arbres 3D importés."""
        floor = (self.look["vegetation"] or {}).get("alphaCutoffFloor")
        if floor is None:
            return
        key = ("VegetationLook", "AlphaCutoffFloor")
        self.count(*key, 0)
        instances = {}
        for mesh, _, _ in models.values():
            for slot in mesh.get_editor_property("static_materials"):
                if slot.material_interface is not None:
                    instances[slot.material_interface.get_path_name()] = slot.material_interface
        for instance in instances.values():
            if HANDLERS[key](instance, floor):
                self.count(*key)
                self.save(instance)

    def slot_names(self, mesh):
        return [s.material_interface.get_name() for s in mesh.get_editor_property("static_materials") if s.material_interface is not None]

    def finish_mesh(self, mesh):
        """Détail complet demandé : renvoie True (le maillage quitte Nanite)."""
        if not self.full_detail.intersection(self.slot_names(mesh)):
            return False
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

    def lights(self, actors, to_unreal):
        for index, light in enumerate(self.look["lights"]):
            key = ("LightKind", light["kind"])
            x, y, z = to_unreal(rg_scene.godot_position(light["position"]))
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
