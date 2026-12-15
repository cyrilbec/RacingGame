"""Brins d'herbe (docs/plans/52-unreal-sols-vegetation/contrat-sols.md, « Herbe ») : portage du client Godot.

build_all (build_materials.py) génère le maillage d'une touffe et le matériau M_RgGrassBlade ; prepare et place
(import_content.py) lisent les triangles d'herbe de la spéciale dans son GLB et les posent dans l'acteur RgGrass.
Journaux : RG_MATERIAL et RG_IMPORT herbe.
"""
import array
import json
import math
import os
import random
import struct

import unreal

import rg_ground_import as ground
import rg_ground_materials as maitres
import rg_materials as rg
import rg_scene

MEL = unreal.MaterialEditingLibrary
MAILLAGES = "/Game/Generated/Grass"
TOUFFE = "SM_RgGrassTuft"
MATERIAU = "M_RgGrassBlade"
BRINS_PAR_TOUFFE = 8
FLOAT1 = unreal.CustomMaterialOutputType.CMOT_FLOAT1
FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3

# --- Maillage d'une touffe -------------------------------------------------------------------------------------------


def tuft_geometry():
    """GrassBlades.CreateTuft en repère glTF (m, Y vers le haut) : huit brins courbes de 4,5 à 9 cm, trois triangles chacun.

    uv0 = (tirage du brin, position le long du brin) ; uv1 = demi-largeur latérale du sommet, en cm dans le repère du
    maillage Unreal (Interchange place le point glTF (x, y, z) en (x, z, y)). Normales déjà redressées comme dans le shader."""
    draw = random.Random(31)
    positions, normals, uv0, uv1, indices = [], [], [], [], []
    for _ in range(BRINS_PAR_TOUFFE):
        around, spread = draw.uniform(0, 2 * math.pi), 0.095 * math.sqrt(draw.random())
        root = (math.cos(around) * spread, -0.005, math.sin(around) * spread)
        yaw, height, half = draw.uniform(0, 2 * math.pi), draw.uniform(0.045, 0.09), draw.uniform(0.004, 0.0062)
        side = (math.cos(yaw), 0.0, math.sin(yaw))
        bend = (-side[2], 0.0, side[0])
        lean, tone = height * draw.uniform(0.25, 0.95), draw.random()
        length = math.sqrt(0.45 * 0.45 + 1.0)
        normal = (0.45 * bend[0] / length, 1.0 / length, 0.45 * bend[2] / length)
        first = len(positions)
        middle = (root[0] + bend[0] * lean * 0.35, root[1] + height * 0.65, root[2] + bend[2] * lean * 0.35)
        tip = (root[0] + bend[0] * lean, root[1] + height, root[2] + bend[2] * lean)
        for centre, width, along in ((root, -half, 0.0), (root, half, 0.0), (middle, -half * 0.75, 0.6),
                                     (middle, half * 0.75, 0.6), (tip, 0.0, 1.0)):
            positions.append((centre[0] + side[0] * width, centre[1], centre[2] + side[2] * width))
            normals.append(normal)
            uv0.append((tone, along))
            uv1.append((100.0 * side[0] * width, 100.0 * side[2] * width))
        indices += [first + k for k in (0, 1, 2, 1, 3, 2, 2, 3, 4)]
    return positions, normals, uv0, uv1, indices


def write_tuft_glb(path):
    positions, normals, uv0, uv1, indices = tuft_geometry()
    blocks, views, accessors, offset = [], [], [], 0
    for values, kind, width in ((positions, "VEC3", 3), (normals, "VEC3", 3), (uv0, "VEC2", 2), (uv1, "VEC2", 2), (indices, "SCALAR", 1)):
        if width == 1:
            data = struct.pack(f"<{len(values)}H", *values)
        else:
            data = b"".join(struct.pack(f"<{width}f", *v) for v in values)
        data += b"\0" * (-len(data) % 4)
        views.append({"buffer": 0, "byteOffset": offset, "byteLength": len(data)})
        accessor = {"bufferView": len(views) - 1, "componentType": 5123 if width == 1 else 5126, "count": len(values), "type": kind}
        if not accessors:
            accessor["min"] = [min(v[i] for v in values) for i in range(3)]
            accessor["max"] = [max(v[i] for v in values) for i in range(3)]
        accessors.append(accessor)
        blocks.append(data)
        offset += len(data)
    binary = b"".join(blocks)
    doc = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"name": TOUFFE, "mesh": 0}],
           "materials": [{"name": "Brin"}],
           "meshes": [{"name": TOUFFE, "primitives": [{"attributes": {"POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2, "TEXCOORD_1": 3},
                                                      "indices": 4, "material": 0}]}],
           "buffers": [{"byteLength": len(binary)}], "bufferViews": views, "accessors": accessors}
    text = json.dumps(doc, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(binary), len(text), 0x4E4F534A) + text)
        f.write(struct.pack("<II", len(binary), 0x004E4942) + binary)


def find_tuft():
    for path in unreal.EditorAssetLibrary.list_assets(MAILLAGES, recursive=True, include_folder=False):
        asset = unreal.EditorAssetLibrary.load_asset(path.split(".")[0])
        if isinstance(asset, unreal.StaticMesh):
            return asset
    return None


def tuft_pipeline():
    """Pile d'import de la touffe. Les réglages de construction passent par le pipeline : en commandlet, le sous-système
    d'édition des maillages est absent (EditorStaticMeshLibrary sans effet)."""
    path = f"{MAILLAGES}/RgGrassPipeline"
    pipeline = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
        "RgGrassPipeline", MAILLAGES, unreal.InterchangeGenericAssetsPipeline, None)
    mesh = pipeline.get_editor_property("mesh_pipeline")
    mesh.set_editor_property("build_nanite", False)
    # Les UV de lumière écraseraient uv1 (largeurs) ; ni cartes Lumen ni champ de distance pour des brins.
    mesh.set_editor_property("generate_lightmap_u_vs", False)
    mesh.set_editor_property("max_lumen_mesh_cards", 0)
    mesh.set_editor_property("distance_field_resolution_scale", 0.0)
    mesh.set_editor_property("collision", False)
    common = pipeline.get_editor_property("common_meshes_properties")
    common.set_editor_property("recompute_normals", False)
    common.set_editor_property("use_full_precision_u_vs", True)
    common.set_editor_property("force_all_mesh_as_type", unreal.InterchangeForceMeshType.IFMT_STATIC_MESH)
    unreal.EditorAssetLibrary.save_loaded_asset(pipeline)
    return path


def build_tuft():
    if unreal.EditorAssetLibrary.does_directory_exist(MAILLAGES):
        unreal.EditorAssetLibrary.delete_directory(MAILLAGES)
    source = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_saved_dir()), "RgGrass", TOUFFE + ".glb")
    write_tuft_glb(source)
    manager = unreal.InterchangeManager.get_interchange_manager_scripted()
    params = unreal.ImportAssetParameters()
    params.set_editor_property("is_automated", True)
    params.set_editor_property("replace_existing", True)
    params.get_editor_property("override_pipelines").append(unreal.SoftObjectPath(tuft_pipeline()))
    manager.import_asset(MAILLAGES, manager.create_source_data(source), params)
    unreal.EditorAssetLibrary.save_directory(MAILLAGES, only_if_is_dirty=False)
    mesh = find_tuft()
    if mesh is None:
        rg.log(f"{TOUFFE} erreur : aucun maillage importé")
        return False
    box, triangles = mesh.get_bounding_box(), mesh.get_num_triangles(0)
    # uv1 relu dans la description source : la demi-largeur du premier sommet (0,4 à 0,62 cm).
    vertex = unreal.VertexInstanceID()
    vertex.set_editor_property("id_value", 0)
    width = mesh.get_static_mesh_description(0).get_vertex_instance_uv(vertex, 1).length()
    rg.log(f"{TOUFFE} triangles={triangles} demi_largeur_cm={width:.3f} hauteur_cm={box.max.z:.2f} rayon_cm={box.max.x:.2f}")
    return triangles == 3 * BRINS_PAR_TOUFFE and 0.39 < width < 0.63 and 4.0 < box.max.z < 9.5


# --- Matériau --------------------------------------------------------------------------------------------------------

# Client Godot : bruits partagés par la couleur et le déplacement.
BRUIT_HLSL = """struct FRgGrass
{
    float Hash(float2 p)
    {
        float3 q = frac(p.xyx * 0.1031);
        q += dot(q, q.yzx + 33.33);
        return frac((q.x + q.y) * q.z);
    }
    float Noise(float2 p)
    {
        float2 i = floor(p);
        float2 f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(Hash(i), Hash(i + float2(1.0, 0.0)), f.x), lerp(Hash(i + float2(0.0, 1.0)), Hash(i + float2(1.0, 1.0)), f.x), f.y);
    }
    // Variation de l'herbe (plan 86, GrassVariation) : bruit de valeur lissé, même formule que le client Godot (gv_noise).
    float VHash(float2 i)
    {
        return frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453);
    }
    float VNoise(float2 q)
    {
        float2 i = floor(q);
        float2 f = frac(q);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(VHash(i), VHash(i + float2(1.0, 0.0)), f.x), lerp(VHash(i + float2(0.0, 1.0)), VHash(i + float2(1.0, 1.0)), f.x), f.y);
    }
    float Fbm(float2 p)
    {
        float s = 0.0;
        float a = 0.5;
        for (int i = 0; i < 4; i++)
        {
            s += a * Noise(p);
            p = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.03 + 17.1;
            a *= 0.5;
        }
        return s / 0.9375;
    }
} rg;
"""

# Couleur d'un sommet de brin (le client Godot, vertex). at : position Godot (m) de la racine.
COULEUR_HLSL = BRUIT_HLSL + maitres.FIELD_NOISE_HLSL + """float2 at = float2(RootY, -RootX) * 0.01;
float2 world = at;
float3 base = PlainColor;
if (UseTexture > 0.5)
{
    float2 st = float2(GroundU, GroundV) * T.xy + T.zw;
    float2 turned = float2(st.x * 0.8 - st.y * 0.6, st.x * 0.6 + st.y * 0.8) * 0.73 + float2(0.31, 0.57);
    float k = smoothstep(0.3, 0.7, rg.Noise(at * 0.17 + 9.0)) * 0.6;
    base = lerp(Texture2DSampleLevel(Ground, GroundSampler, st, 4.0).rgb, Texture2DSampleLevel(Ground, GroundSampler, turned, 4.0).rgb, k);
}
base *= Tint;
float wide = rg.Fbm(at * 0.045);
float patches = rg.Fbm(at * 0.37 + 31.0);
float dry = smoothstep(0.52, 0.74, wide * 0.7 + patches * 0.3);
float lush = smoothstep(0.52, 0.74, (1.0 - wide) * 0.7 + (1.0 - patches) * 0.3);
float luma = dot(base, float3(0.299, 0.587, 0.114));
float3 soil = lerp(base, float3(1.45, 1.12, 0.55) * luma, dry * 0.55);
soil = lerp(soil, base * float3(0.78, 1.04, 0.72), lush * 0.6);
soil *= 0.83 + 0.34 * (rg.Noise(at * 3.1 + 5.0) * 0.6 + rg.Noise(at * 8.7) * 0.4);
// grass.tint : plages de centaines de mètres ; sans effet sous le bord de piste, comme Godot.
if (GroundTint > 0.0 && VW.z <= 0.0)
{
    float k = (rg.Fbm(at * 0.0042 + 71.0) * 0.65 + rg.Fbm(at * 0.013 + 13.0) * 0.35 - 0.5) * 2.0;
    soil *= 1.0 + GroundTint * k * float3(0.55, 0.3, -0.2);
}
float3 tip = soil * (1.2 + 0.25 * Seed);
tip = lerp(tip, float3(1.35, 1.15, 0.65) * min(dot(soil, float3(0.299, 0.587, 0.114)), 0.22), step(0.88, frac(Seed * 7.31 + UV.x * 3.17)));
float3 col = lerp(soil * 0.85, tip, UV.y) * (0.9 + 0.2 * UV.x);
col *= min(1.0, 0.3 / max(dot(col, float3(0.299, 0.587, 0.114)), 1e-3));
// GrassVariation (plan 86) : teinte vers le paille par plages de 20 m, éclat par touffes de 2,5 m ; GV = 0 : inchangé.
col = lerp(col, lerp(col, float3(0.62, 0.55, 0.30), 0.35 * rg.VNoise(at * 0.05)) * (0.85 + 0.3 * rg.VNoise(at * 0.4)), GV);
""" + maitres.GRASS_DAMAGE_HLSL + """// Brin couché : plus clair et jauni (blade_color du client Godot).
float lay = damage.x * (0.8 + 0.2 * Seed);
float3 blade = lerp(col, col * float3(0.78, 0.72, 0.52), lay);
// Herbe selon la saison (plan 91, grass_season) : GrassGreen = 1 (mode 0, F+22 coupé) laisse la couleur d'origine.
float3 seasonal = lerp(float3(0.62, 0.55, 0.36), blade, saturate(GG));
// Matrice de couleur de l'herbe (contrat-couleur.md), après la saison et avant l'éclairage.
return max(float3(dot(GM0, seasonal), dot(GM1, seasonal), dot(GM2, seasonal)), 0.0);"""

# Déplacement d'un sommet (cm) : éclaircissement avec la distance, élargissement des survivantes, vent.
DEPLACEMENT_HLSL = (BRUIT_HLSL + maitres.FIELD_NOISE_HLSL + maitres.WIND_HLSL + """float3 root = float3(RootX, RootY, RootZ);
float3 offset = P - root;
float2 at = float2(RootY, -RootX) * 0.01;
float d = distance(root.xy, Eye.xy) * 0.01;
// Densité = courbe publiée par l'hôte (grass.densityByDistance, DensityCount échantillons de 0 à Radius), interpolée linéairement.
float tableAt = saturate(d / Radius) * (DensityCount - 1.0);
float tableLow = floor(tableAt);
float tableHigh = min(tableLow + 1.0, DensityCount - 1.0);
float density = lerp(Texture2DSampleLevel(DT, DTSampler, float2((tableLow + 0.5) / DensityCount, 0.5), 0).r,
                     Texture2DSampleLevel(DT, DTSampler, float2((tableHigh + 0.5) / DensityCount, 0.5), 0).r, tableAt - tableLow);
float keep = saturate((density * DensityBoost - Rank) / 0.08);
float fade = 1.0 - smoothstep(Radius * 0.72, Radius, d);
float2 lateral = float2(CosS * Width.x - SinS * Width.y, SinS * Width.x + CosS * Width.y);
offset.xy += lateral * (1.0 / sqrt(density) - 1.0);
offset.z *= 0.65 + 0.7 * rg.Noise(at * 0.9 + 3.0);
offset.z *= lerp(1.0, 0.75 + 0.5 * rg.VNoise(at * 0.05), GV);   // GrassVariation (plan 86)
float2 world = at;
""" + maitres.GRASS_DAMAGE_HLSL + """// Brins arrachés avec la terre à nu ; couchés dans le sens du passage, sinon balancés.
float uprooted = smoothstep(0.1, 0.55 + 0.4 * Seed, bare);
float size = keep * fade * (1.0 - uprooted);
""" + maitres.VERGE_DISTANCE_HLSL + """if (VW.z > 0.0)
{
    // Bord de piste : aucune touffe dans la bande de terre, herbe rase et usée à côté, plus haute dans les zones vertes.
    size *= 1.0 - smoothstep(Seed * 0.5 + 0.1, Seed * 0.5 + 0.55, vergeSoil);
    size *= step(0.12, vd);
    offset.z *= lerp(0.4, 1.0, vergeWear) * (0.8 + 0.5 * rgf.Noise(at * 0.12 + 11.0));
}
offset *= size;
float lay = damage.x * (0.8 + 0.2 * Seed);
float2 dirGodot = damage.zw / max(length(damage.zw), 1e-3);
float2 dirUnreal = float2(-dirGodot.y, dirGodot.x);
float height = max(offset.z, 0.0);
offset.xy += dirUnreal * height * lay * 0.95;
offset.z = lerp(offset.z, offset.z * 0.12 + 0.4 * size, lay);
if (WindOn > 0.5)
{
    // Contrat-shader.md : (y/h)^2 q (0,02 + 0,10 r) (0,6 + 0,4 sin(2 pi 1,8 t + phi)) le long du vent publié.
    float2 foot = root.xy * 0.01;
    float r = rgw.R(foot, float2(SX, SY) * 0.01, U);
    float sway = saturate(U) * (0.02 + 0.10 * r) * (0.6 + 0.4 * sin(6.2831853 * 1.8 * Time + rgw.Phase(foot)));
    offset.xy += float2(DX, DY) * sway * Along * Along * size * (1.0 - lay) * 100.0;
}
else
{
    float2 wind = float2(0.83, 0.55);
    float gust = rg.Noise(at * 0.13 - wind * Time * 0.8);
    float flutter = sin(Time * (2.6 + Seed * 1.7) + Seed * 40.0 + dot(at, wind) * 1.3);
    float2 push = wind * (gust * gust * 0.04 + flutter * 0.006) * Along * Along * (1.0 - lay) * (1.0 - 0.6 * Wet) * size;
    offset.xy += float2(-push.y, push.x) * 100.0;
}
if (WakeOn > 0.5 && WakeCount > 0.5 && size > 0.0 && d < 60.0)
{
    // Contrat-souffle.md : poids (y/h)^2 ; pied de la touffe.
    float ww = Along * Along;
    float2 foot2 = root.xy * 0.01;
"""
+ maitres.WAKE_CORE_HLSL + """    offset.xy += total * size * 100.0;
}
return root + offset - P;""")


def build_blade(m):
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_TWO_SIDED_FOLIAGE)
    m.set_editor_property("two_sided", True)
    # Normale en repère monde : pas d'inversion sur les faces arrière, les deux faces s'éclairent comme le sol.
    m.set_editor_property("tangent_space_normal", False)

    def data(index):
        node = rg.add(m, unreal.MaterialExpressionPerInstanceCustomData, -1700, -1500 + 120 * index)
        node.set_editor_property("data_index", index)
        return node

    ground_u, ground_v, rank, seed, root_x, root_y, root_z, cos_s, sin_s = (data(i) for i in range(9))
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1700, -300)
    width = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1700, -200)
    width.set_editor_property("coordinate_index", 1)
    along = rg.add(m, unreal.MaterialExpressionComponentMask, -1500, -300)
    along.set_editor_property("r", False)
    along.set_editor_property("g", True)
    rg.connect(uv, "", along, "")
    wetness = maitres.offroad_wetness(m, 0)
    texture = maitres.texture_object(m, "GroundTexture", maitres.BLANC, 150)
    # Herbe écrasée de l'hôte (champ global rg_grass_damage côté Godot) ; fenêtre de taille 0 : brins intacts.
    damage_tex = maitres.field_texture(m, "DamageTex", 2600)
    damage_window = maitres.vector4(m, "DamageWindow", (0, 0, 0, 0.08), 2700)
    verge_tex = maitres.field_texture(m, "VergeTex", 2800)
    verge_window = maitres.vector4(m, "VergeWindow", (0, 0, 0, 5.0), 2900)

    # GrassVariation (0 uniforme, 1 variée), écrite par RacingRender::ApplyGrassVariation dans MPC_RgWind : un matériau ne référence que
    # deux collections et celui-ci lit déjà le vent et la météo, d'où l'écart au contrat (MPC_RgVegetation).
    variation = maitres.wind_param(m, "GrassVariation", 3100)

    color = rg.custom(m, COULEUR_HLSL, FLOAT3,
                      [("UV", uv, ""), ("GroundU", ground_u, ""), ("GroundV", ground_v, ""), ("Seed", seed, ""), ("RootX", root_x, ""),
                       ("RootY", root_y, ""), ("Ground", texture, ""), ("UseTexture", maitres.scalar(m, "UseTexture", 1.0, 300), ""),
                       ("T", maitres.vector4(m, "UvScaleOffset", (1, 1, 0, 0), 400), ""),
                       ("Tint", maitres.vector3(m, "Tint", (1, 1, 1, 1), 550), ""),
                       ("PlainColor", maitres.vector3(m, "PlainColor", (0.089, 0.133, 0.027, 1), 700), ""),
                       ("G", damage_tex, ""), ("GW", damage_window, ""), ("VW", verge_window, ""),
                       ("GroundTint", maitres.scalar(m, "GroundTint", 0.0, 3000), ""), ("GV", variation, ""),
                       ("GG", maitres.grass_green(m, 3200), ""),
                       ("GM0", maitres.vector3(m, "GrassMatrix0", (1, 0, 0, 1), 3300), ""), ("GM1", maitres.vector3(m, "GrassMatrix1", (0, 1, 0, 1), 3360), ""),
                       ("GM2", maitres.vector3(m, "GrassMatrix2", (0, 0, 1, 1), 3420), "")], x=-900, y=-900)
    interpolated = rg.add(m, unreal.MaterialExpressionVertexInterpolator, -600, -900)
    rg.connect(color, "", interpolated, "")

    rough = rg.custom(m, "return lerp(0.8, 0.35, W);", FLOAT1, [("W", wetness, "")], x=-600, y=0)
    wet = maitres.wet(m, interpolated, rough, wetness, -300)
    specular = rg.custom(m, "float s = 0.15 + 0.2 * W; return 2.0 * s * s;", FLOAT1, [("W", wetness, "")], x=-300, y=200)
    through = rg.custom(m, "return C * 0.4;", FLOAT3, [("C", wet, "CouleurHumide")], x=-100, y=-600)

    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -1700, 900)
    position.set_editor_property("world_position_shader_offset", unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    offset = rg.custom(m, DEPLACEMENT_HLSL, FLOAT3,
                       [("P", position, ""), ("RootX", root_x, ""), ("RootY", root_y, ""), ("RootZ", root_z, ""), ("Rank", rank, ""),
                        ("Seed", seed, ""), ("CosS", cos_s, ""), ("SinS", sin_s, ""), ("Width", width, ""), ("Along", along, ""),
                        ("Eye", maitres.vector3(m, "Eye", (0, 0, 0, 0), 1050), ""), ("Radius", maitres.scalar(m, "Radius", 45.0, 1200), ""),
                        ("DT", maitres.field_texture(m, "DensityTable", 1300), ""),
                        ("DensityCount", maitres.scalar(m, "DensityCount", 64.0, 1400), ""),
                        ("DensityBoost", maitres.scalar(m, "DensityBoost", 1.08, 1500), ""), ("Wet", wetness, ""),
                        ("Time", rg.add(m, unreal.MaterialExpressionTime, -1700, 1600), ""),
                        ("DX", maitres.wind_param(m, "WindDirX", 1700), ""), ("DY", maitres.wind_param(m, "WindDirY", 1800), ""),
                        ("U", maitres.wind_param(m, "WindU", 1900), ""), ("SX", maitres.wind_param(m, "WindScrollX", 2000), ""),
                        ("SY", maitres.wind_param(m, "WindScrollY", 2100), ""), ("WindOn", maitres.wind_param(m, "WindGrass", 2200), ""),
                        ("G", damage_tex, ""), ("GW", damage_window, ""), ("V", verge_tex, ""), ("VW", verge_window, ""), ("GV", variation, "")]
                       + maitres.wake_inputs(m, 2300), x=-900, y=900)

    rg.connect_property(wet, "CouleurHumide", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(rough, "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(specular, "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(through, "", unreal.MaterialProperty.MP_SUBSURFACE_COLOR)
    rg.connect_property(rg.add(m, unreal.MaterialExpressionVertexNormalWS, -300, 400), "", unreal.MaterialProperty.MP_NORMAL)
    rg.connect_property(offset, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)


def build_all():
    if not build_tuft():
        return False
    m = rg.create_material(MATERIAU, unreal.MaterialDomain.MD_SURFACE, maitres.DOSSIER)
    m.set_editor_property("used_with_instanced_static_meshes", True)
    build_blade(m)
    return rg.finish(m) and maitres.verify(MATERIAU, ("GroundTexture", "UvScaleOffset", "Tint", "Eye", "Radius", "DensityTable", "DensityCount", "DensityBoost", "DamageTex", "DamageWindow", "VergeTex", "VergeWindow", "GroundTint", "GrassMatrix0", "GrassMatrix1", "GrassMatrix2"))


# --- Import ----------------------------------------------------------------------------------------------------------


def grass_materials(doc, folder, scene):
    """Matériaux d'herbe comme StageMaterials.ApplyGrass : ceux que classe la description de scène (grassMaterials ; sol écarté), avec, pour un multicouche, sa première couche active.
    Renvoie {indice : (nom, indice de couche ou None, entrée multicouche ou None)}."""
    multilayer = rg_scene.multilayer_entries(scene)
    herbes, sols = set(scene["grassMaterials"]), set(scene["soilMaterials"])
    found = {}
    for index, material in enumerate(doc.get("materials", [])):
        name = material.get("name", "")
        entry = multilayer.get(name)
        if entry is not None:
            layers = entry.get("layers", [])
            first = next((i for i, on in enumerate(entry.get("layerEnabled", [1, 1, 1, 1])) if on > 0.5 and i < len(layers)), None)
            if first is not None and name in herbes:
                found[index] = (name, first, entry)
        elif name in herbes and name not in sols and material.get("alphaMode", "OPAQUE") == "OPAQUE":
            found[index] = (name, None, None)
    return found


class GlbBinary:
    """Accesseurs d'un GLB lus à la demande (le GLB de Sebring pèse près de 900 Mo)."""

    def __init__(self, path, doc):
        self.doc = doc
        self.file = open(path, "rb")
        self.file.seek(12)
        size = struct.unpack("<I", self.file.read(4))[0]
        self.start = 20 + size + 8

    def read(self, index):
        """Liste de n-uplets (VEC) ou de valeurs (SCALAR)."""
        accessor = self.doc["accessors"][index]
        view = self.doc["bufferViews"][accessor["bufferView"]]
        code = {5121: "B", 5123: "H", 5125: "I", 5126: "f"}[accessor["componentType"]]
        width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[accessor["type"]]
        size = array.array(code).itemsize * width
        stride = view.get("byteStride") or size
        count = accessor["count"]
        self.file.seek(self.start + view.get("byteOffset", 0) + accessor.get("byteOffset", 0))
        data = self.file.read(stride * (count - 1) + size)
        if stride != size:
            data = b"".join(data[i * stride:i * stride + size] for i in range(count))
        values = array.array(code)
        values.frombytes(data)
        if accessor.get("normalized"):
            scale = {"B": 255.0, "H": 65535.0}[code]
            values = [v / scale for v in values]
        return values if width == 1 else list(zip(*[iter(values)] * width))

    def close(self):
        self.file.close()


def collect(glb, doc, found, world_matrices, apply, to_unreal):
    """{indice de matériau : (coins Unreal, UV)} des triangles d'herbe proches de l'horizontale, nœuds appliqués."""
    triangles = {index: ([], []) for index in found}
    world = world_matrices(doc)
    binary = GlbBinary(glb, doc)
    try:
        for node_index, node in enumerate(doc["nodes"]):
            if "mesh" not in node:
                continue
            for primitive in doc["meshes"][node["mesh"]]["primitives"]:
                index = primitive.get("material")
                if index not in found or primitive.get("mode", 4) != 4:
                    continue
                matrix = world(node_index)
                points = [apply(matrix, p) for p in binary.read(primitive["attributes"]["POSITION"])]
                uv_accessor = primitive["attributes"].get("TEXCOORD_0")
                uvs = binary.read(uv_accessor) if uv_accessor is not None else [(0.0, 0.0)] * len(points)
                order = binary.read(primitive["indices"]) if "indices" in primitive else range(len(points))
                corners, coords = triangles[index]
                for t in range(0, len(order) - 2, 3):
                    ids = (order[t], order[t + 1], order[t + 2])
                    a, b, c = (points[i] for i in ids)
                    u, v = [b[k] - a[k] for k in range(3)], [c[k] - a[k] for k in range(3)]
                    n = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
                    length = math.sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2])
                    if length < 1e-6 or abs(n[1]) < 0.5 * length:
                        continue
                    corners.extend(unreal.Vector(*to_unreal(points[i])) for i in ids)
                    coords.extend(unreal.Vector2D(uvs[i][0], uvs[i][1]) for i in ids)
    finally:
        binary.close()
    return triangles


def blade_instance(stage, index, entry_of, doc, folder, glb, root):
    """Instance de M_RgGrassBlade d'un matériau d'herbe : texture, répétition et teinte du sol qui porte les brins."""
    name, layer, entry = entry_of
    destination = f"/Game/Imported/Stages/{stage}/Herbe"
    asset = f"MI_Herbe_{index}"
    path = f"{destination}/{asset}"
    master = unreal.EditorAssetLibrary.load_asset(f"{maitres.DOSSIER}/{MATERIAU}")
    if master is None:
        return None, f"maitre:{MATERIAU}"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        instance = unreal.EditorAssetLibrary.load_asset(path)
    else:
        instance = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            asset, destination, unreal.MaterialInstanceConstant, unreal.MaterialInstanceConstantFactoryNew())
    MEL.clear_all_material_instance_parameters(instance)
    instance.set_editor_property("parent", master)
    if entry is not None:
        texture = ground.CouchesTextures(stage, folder).get(entry["layers"][layer], "color")
        tile = entry.get("layerTile", [1, 1, 1, 1])[layer]
        scale_offset, tint, wanted = [tile, tile, 0, 0], [1, 1, 1, 1], True
    else:
        pbr = doc["materials"][index].get("pbrMetallicRoughness", {})
        ref = pbr.get("baseColorTexture")
        stem = os.path.splitext(os.path.basename(glb))[0]
        texture = ground.texture_gltf(doc, ground.textures_importees(root), stem, ref) if ref else None
        transform = (ref or {}).get("extensions", {}).get("KHR_texture_transform", {})
        scale, offset = transform.get("scale", [1, 1]), transform.get("offset", [0, 0])
        scale_offset, tint, wanted = [scale[0], scale[1], offset[0], offset[1]], pbr.get("baseColorFactor", [1, 1, 1, 1]), ref is not None
    if texture is not None:
        ground.set_texture(instance, "GroundTexture", texture)
    ground.set_scalar(instance, "UseTexture", 1 if texture is not None else 0)
    ground.set_vector(instance, "UvScaleOffset", scale_offset)
    ground.set_vector(instance, "Tint", tint)
    MEL.update_material_instance(instance)
    unreal.EditorAssetLibrary.save_loaded_asset(instance)
    return instance, f"{name}:texture" if wanted and texture is None else None


def prepare(stage, folder, glb, doc, root, world_matrices, apply, to_unreal, scene):
    """Avant la carte : (surfaces, manquants, disposition), une surface (nom, instance, coins, UV) par matériau d'herbe.
    scene : description de la spéciale ; sa clé grass (rayon, densités) est posée sur l'acteur par place."""
    layout = scene["grass"]
    found = grass_materials(doc, folder, scene)
    triangles = collect(glb, doc, found, world_matrices, apply, to_unreal)
    surfaces, missing = [], []
    for index in sorted(found):
        corners, uvs = triangles[index]
        if not corners:
            continue
        instance, absent = blade_instance(stage, index, found[index], doc, folder, glb, root)
        if absent:
            missing.append(absent)
        if instance is not None:
            surfaces.append((found[index][0], instance, corners, uvs))
    return surfaces, missing, layout


def place(actors, surfaces, missing, layout):
    """Acteur RgGrass de la carte courante, rayon et densités de la description (GrassLayout)."""
    total, tuft = 0, find_tuft()
    if tuft is None:
        missing = missing + [f"maillage:{TOUFFE}"]
    if surfaces and tuft is not None:
        actor = actors.spawn_actor_from_class(unreal.RacingGrass, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
        actor.set_actor_label("RgGrass")
        actor.set_tuft(tuft)
        actor.set_layout(layout["radiusMeters"], layout["densityByDistance"])
        # Placement décrit par l'hôte (les tirages de chaque pavé viennent de lui en jeu) : le client n'en recopie aucune constante.
        actor.set_placement(layout["chunkMeters"], layout["marginMeters"], layout["shadowMeters"], layout["pointsPerSide"], layout["minUpNormal"],
                            layout["pointOrder"])
        for _, instance, corners, uvs in surfaces:
            total += actor.add_surface(instance, corners, uvs)
    ground.log(f"herbe materiaux={len(surfaces)} triangles={total} rayon_m={layout['radiusMeters']} echantillons_densite={len(layout['densityByDistance'])} "
               f"manquants={','.join(missing) or 'aucun'}")
    ground.log(f"herbe noms : {','.join(s[0] for s in surfaces) or 'aucun'}")
    return {"materials": len(surfaces), "triangles": total, "missing": missing}
