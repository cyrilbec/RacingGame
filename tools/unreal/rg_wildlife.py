"""Oiseaux d'une spéciale (plan 64, prompt 08) : modèles importés et acteur RgWildlife posé depuis la description de la DLL.

Espèces : objet birds de rg_scene.describe_stage (id, model relatif au contenu, paramètres de forme de BirdSpeciesInfo), aucun autre fichier de
contenu lu ici. Un GLB par espèce, nœuds ground_lod0, fly_lod0, ground_lod1 et fly_lod1 (axes des véhicules : Y haut, bec vers -Z, droite +X) ;
après import le maillage a l'envergure selon X et le bec vers -Y, l'acteur ajoute le lacet de 90 degrés (ARacingWildlife::MeshCorrection).
Matériaux : déformation des sommets de contrat-rendu.md (ailes des maillages vol, tête des maillages posés) avec les constantes RG_BIRD_* de
rg_host.h (rg_constants) et les paramètres de l'espèce ; données par instance : phase, amplitude, tête.
Liste d'espèces vide : rien n'est importé ni posé. GLB absent : avertissement, espèce ignorée. Journal : RG_IMPORT oiseaux.
"""
import os

import unreal

import rg_constants
import rg_ground_materials as maitres
import rg_materials as rg

FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3
NODES = {("ground", 0): "ground_lod0", ("ground", 1): "ground_lod1", ("fly", 0): "fly_lod0", ("fly", 1): "fly_lod1"}
MATERIALS = "/Game/Generated/Materials/Wildlife"
# Tolérance du contrôle d'envergure : l'écart toléré entre la demi-envergure de la description et celle du maillage importé.
SPAN_TOLERANCE = 0.2


def log(message):
    unreal.log("RG_IMPORT oiseaux " + message)


# --- Matériaux -------------------------------------------------------------------------------------------------------

def _c(name):
    return rg_constants.host_constant(name)


# Maillage vol : x et y du glTF sont le repère local Unreal (X, Z) ; sh, hs en mètres, décalage rendu en cm dans le repère local du maillage.
FLY_HLSL = f"""float x = P.x * 0.01;
float y = P.z * 0.01;
float d = abs(x) - Sh;
if (d <= 0.0) return float3(0.0, 0.0, 0.0);
float s = x < 0.0 ? -1.0 : 1.0;
float phase = 6.2831853 * Phase;
float a = radians({_c("RG_BIRD_WING_FLAP_DEG")}) * Amp * sin(phase);
float m = (Hs - Sh) * 0.5;
float nx;
float ny;
if (d > m)
{{
    float a2 = a + radians({_c("RG_BIRD_WING_TIP_FLAP_DEG")}) * Amp * sin(phase - {_c("RG_BIRD_WING_TIP_LAG_RAD")});
    nx = s * (Sh + m * cos(a) + (d - m) * cos(a2));
    ny = y + m * sin(a) + (d - m) * sin(a2);
}}
else
{{
    nx = s * (Sh + d * cos(a));
    ny = y + d * sin(a);
}}
return float3((nx - x) * 100.0, 0.0, (ny - y) * 100.0);"""

# Maillage posé : avant f = -z du glTF = -Y local, hauteur y = Z local ; rotation de (f, y) autour du cou, bec vers le bas.
GROUND_HLSL = f"""float f = -P.y * 0.01;
float y = P.z * 0.01;
if (y <= NeckH - {_c("RG_BIRD_NECK_MARGIN_METERS")}) return float3(0.0, 0.0, 0.0);
float t = saturate((f - NeckF) / {_c("RG_BIRD_NECK_BLEND_METERS")});
float w = t * t * (3.0 - 2.0 * t);
float angle = radians(Pitch) * Head * w;
float df = f - NeckF;
float dy = y - NeckH;
float nf = NeckF + df * cos(angle) + dy * sin(angle);
float ny = NeckH - df * sin(angle) + dy * cos(angle);
return float3(0.0, -(nf - f) * 100.0, (ny - y) * 100.0);"""


def _build_master(kind):
    m = rg.create_material(f"M_RgBird_{kind}", unreal.MaterialDomain.MD_SURFACE, MATERIALS)
    m.set_editor_property("used_with_instanced_static_meshes", True)
    sample = rg.add(m, unreal.MaterialExpressionTextureSampleParameter2D, -900, -300)
    sample.set_editor_property("parameter_name", "BaseColorTexture")
    sample.set_editor_property("texture", unreal.load_asset(maitres.BLANC))
    sample.set_editor_property("sampler_type", unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)

    def data(index):
        node = rg.add(m, unreal.MaterialExpressionPerInstanceCustomData, -1500, 100 * index)
        node.set_editor_property("data_index", index)
        return node

    position = rg.add(m, unreal.MaterialExpressionLocalPosition, -1500, 400)
    position.set_editor_property("include_offsets", unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    if kind == "Fly":
        inputs = [("P", position, ""), ("Phase", data(0), ""), ("Amp", data(1), ""),
                  ("Sh", maitres.scalar(m, "ShoulderHalfWidth", 0.1, 500), ""), ("Hs", maitres.scalar(m, "HalfSpan", 0.3, 600), "")]
        code = FLY_HLSL
    else:
        inputs = [("P", position, ""), ("Head", data(2), ""),
                  ("NeckF", maitres.scalar(m, "NeckForward", 0.1, 500), ""), ("NeckH", maitres.scalar(m, "NeckHeight", 0.2, 600), ""),
                  ("Pitch", maitres.scalar(m, "HeadPitchDown", 60.0, 700), "")]
        code = GROUND_HLSL
    local = rg.custom(m, code, FLOAT3, inputs, x=-700, y=400)
    # Décalage local (cm) en décalage monde : orientation et échelle de l'instance.
    world = rg.add(m, unreal.MaterialExpressionTransform, -400, 400)
    world.set_editor_property("transform_source_type", unreal.MaterialVectorCoordTransformSource.TRANSFORMSOURCE_LOCAL)
    world.set_editor_property("transform_type", unreal.MaterialVectorCoordTransform.TRANSFORM_WORLD)
    rg.connect(local, "", world, "")
    rg.connect_property(sample, "RGB", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(maitres.constant(m, 0.85, 100), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(world, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m)


def build_masters():
    """M_RgBird_Fly et M_RgBird_Ground ; faux si l'un des deux ne compile pas."""
    unreal.EditorAssetLibrary.make_directory(MATERIALS)
    return all([_build_master("Fly"), _build_master("Ground")])


def _instance(name, kind, texture, values):
    path = f"{MATERIALS}/{name}"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        unreal.EditorAssetLibrary.delete_asset(path)
    instance = unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, MATERIALS, unreal.MaterialInstanceConstant,
                                                                      unreal.MaterialInstanceConstantFactoryNew())
    mel = unreal.MaterialEditingLibrary
    mel.set_material_instance_parent(instance, unreal.load_asset(f"{MATERIALS}/M_RgBird_{kind}"))
    for parameter, value in values.items():
        mel.set_material_instance_scalar_parameter_value(instance, parameter, value)
    if texture is not None:
        mel.set_material_instance_texture_parameter_value(instance, "BaseColorTexture", texture)
    unreal.EditorAssetLibrary.save_loaded_asset(instance)
    return instance


# --- Import ----------------------------------------------------------------------------------------------------------

def check_axes(info, meshes):
    """Contrôle d'import : envergure selon X (maillage vol), bec vers -Y (maillage posé) avant la correction de lacet. Lève RuntimeError sinon."""
    fly = meshes.get(("fly", 0))
    if fly is not None:
        box = fly.get_bounds().box_extent
        half = info["halfSpanMeters"] * 100.0
        if box.y > box.x or abs(box.x - half) > SPAN_TOLERANCE * half:
            raise RuntimeError(f"{info['id']} : envergure attendue selon X sur {half:.1f} cm, mesuré X={box.x:.1f} Y={box.y:.1f} (axes du GLB)")
    ground = meshes.get(("ground", 0))
    if ground is not None:
        bounds = ground.get_bounds()
        forward = -(bounds.origin.y - bounds.box_extent.y)
        reach = info["neckForwardMeters"] * 100.0
        if forward < 0.9 * reach:
            raise RuntimeError(f"{info['id']} : bec attendu vers -Y (avant {reach:.1f} cm au moins), mesuré {forward:.1f} cm (axes du GLB)")


def import_species(stage, birds, content, pipelines, importer):
    """Importe le GLB de chaque espèce et pose ses matériaux. Renvoie [(indice, {(maillage, niveau): StaticMesh})] des espèces importées ;
    birds : espèces de la description ; importer : import_with_pipeline."""
    if not birds:
        return []
    if not build_masters():
        raise RuntimeError("matériaux d'oiseaux non générés (M_RgBird_Fly, M_RgBird_Ground)")
    destination = f"/Game/Imported/Stages/{stage}/Wildlife"
    if unreal.EditorAssetLibrary.does_directory_exist(destination):
        unreal.EditorAssetLibrary.delete_directory(destination)
    result, missing = [], []
    for index, info in enumerate(birds):
        glb = os.path.join(content, info["model"])
        if not os.path.isfile(glb):
            unreal.log_warning(f"RG_IMPORT oiseaux modèle absent, espèce ignorée : {info['id']} ({info['model']})")
            missing.append(info["id"])
            continue
        folder = f"{destination}/{info['id']}"
        paths = importer(glb, folder, pipelines)
        assets = [unreal.EditorAssetLibrary.load_asset(p.split(".")[0]) for p in paths]
        meshes = {key: next((a for a in assets if isinstance(a, unreal.StaticMesh) and node in a.get_name().lower()), None) for key, node in NODES.items()}
        meshes = {key: mesh for key, mesh in meshes.items() if mesh is not None}
        textures = [a for a in assets if isinstance(a, unreal.Texture2D)]
        texture = textures[0] if textures else None
        if not meshes:
            unreal.log_warning(f"RG_IMPORT oiseaux aucun maillage ground_lod*/fly_lod* dans {info['model']}, espèce ignorée")
            missing.append(info["id"])
            continue
        check_axes(info, meshes)
        fly = _instance(f"MI_{info['id']}_fly", "Fly", texture,
                        {"ShoulderHalfWidth": info["shoulderHalfWidthMeters"], "HalfSpan": info["halfSpanMeters"]})
        ground = _instance(f"MI_{info['id']}_ground", "Ground", texture,
                           {"NeckForward": info["neckForwardMeters"], "NeckHeight": info["neckHeightMeters"], "HeadPitchDown": info["headPitchDownDeg"]})
        for (kind, _), mesh in meshes.items():
            mesh.set_material(0, fly if kind == "fly" else ground)
            unreal.EditorAssetLibrary.save_loaded_asset(mesh)
        result.append((index, meshes))
        log(f"{info['id']} maillages={len(meshes)}")
    log(f"especes={len(result)} sur={len(birds)} manquantes={','.join(missing) or 'aucune'}")
    return result


def place(actors, imported):
    """Acteur RgWildlife de la carte courante ; aucun si aucune espèce importée."""
    if not imported:
        log("acteur=0 (aucune espece)")
        return {"species": 0, "components": 0}
    actor = actors.spawn_actor_from_class(unreal.RacingWildlife, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    actor.set_actor_label("RgWildlife")
    components = sum(actor.add_species(index, meshes.get(("ground", 0)), meshes.get(("ground", 1)), meshes.get(("fly", 0)), meshes.get(("fly", 1)))
                     for index, meshes in imported)
    log(f"acteur=1 especes={len(imported)} composants={components}")
    return {"species": len(imported), "components": components}
