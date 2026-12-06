"""Maîtres des sols, du feuillage et de l'écorce (docs/plans/52-unreal-sols-vegetation/contrat-sols.md, « Maîtres de sol »). Journal : lignes RG_MATERIAL.

M_RgMultilayer porte AcMultilayer.gdshader (hors état de route, laissé au calque de route) ; M_RgGroundSimple garde couleur,
rugosité et normale du glTF ; M_RgFoliage porte la couleur de Foliage.gdshaderinc. Les sols finissent par MF_RgWetGround.
"""
import unreal

import rg_materials as rg

MEL = unreal.MaterialEditingLibrary
DOSSIER = "/Game/Generated/Materials/Ground"

BLANC = "/Engine/EngineResources/WhiteSquareTexture"
NOIR = "/Engine/EngineResources/Black"
NORMALE = "/Engine/EngineMaterials/DefaultNormal"

FLOAT1 = unreal.CustomMaterialOutputType.CMOT_FLOAT1
FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3
FLOAT4 = unreal.CustomMaterialOutputType.CMOT_FLOAT4


def sampler_type(path):
    if path == NORMALE:
        return unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL
    if unreal.load_asset(path).get_editor_property("srgb"):
        return unreal.MaterialSamplerType.SAMPLERTYPE_COLOR
    return unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR


def texture_object(m, name, path, y):
    node = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1700, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("texture", unreal.load_asset(path))
    node.set_editor_property("sampler_type", sampler_type(path))
    return node


def scalar(m, name, value, y):
    node = rg.add(m, unreal.MaterialExpressionScalarParameter, -1700, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("default_value", value)
    return node


def vector3(m, name, value, y):
    node = rg.add(m, unreal.MaterialExpressionVectorParameter, -1700, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("default_value", unreal.LinearColor(*value))
    return node


def vector4(m, name, value, y):
    """Paramètre vectoriel et ses quatre composantes : la sortie par défaut ne rend que RGB."""
    node = vector3(m, name, value, y)
    append = rg.add(m, unreal.MaterialExpressionAppendVector, -1500, y)
    rg.connect(node, "", append, "A")
    rg.connect(node, "A", append, "B")
    return append


def wet(m, color, rough, w, y):
    """Appel de MF_RgWetGround ; renvoie le nœud (sorties CouleurHumide et RugositeHumide)."""
    call = rg.add(m, unreal.MaterialExpressionMaterialFunctionCall, -300, y)
    call.set_editor_property("material_function", unreal.load_asset(f"{rg.DOSSIER}/MF_RgWetGround"))
    rg.connect(color, "", call, "Couleur")
    rg.connect(rough, "", call, "Rugosite")
    rg.connect(w, "", call, "W")
    return call


def offroad_wetness(m, y):
    node = rg.add(m, unreal.MaterialExpressionCollectionParameter, -1700, y)
    node.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWeather"))
    node.set_editor_property("parameter_name", "OffRoadWetness")
    return node


def wind_param(m, name, y):
    """Paramètre scalaire de MPC_RgWind (contrat-shader.md), écrit à chaque image par ARacingEnvironment::Tick."""
    node = rg.add(m, unreal.MaterialExpressionCollectionParameter, -2000, y)
    node.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWind"))
    node.set_editor_property("parameter_name", name)
    return node


# Vent (contrat-shader.md) : unités du client Unreal en cm ; les formules du contrat sont en mètres.
WIND_HLSL = """struct FRgWind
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
        return lerp(lerp(Hash(i), Hash(i + float2(1.0, 0.0)), f.x), lerp(Hash(i + float2(0.0, 1.0)), Hash(i + float2(1.0, 1.0)), f.x), f.y) * 2.0 - 1.0;
    }
    float R(float2 foot, float2 scroll, float u)
    {
        return clamp(u * (1.0 + 0.35 * Noise((foot - scroll) / 35.0)) / 18.0, 0.0, 1.4);
    }
    float Phase(float2 foot) { return Hash(floor(foot / 6.0)) * 6.2831853; }
} rgw;
"""


def constant(m, value, y):
    node = rg.add(m, unreal.MaterialExpressionConstant, -300, y)
    node.set_editor_property("r", value)
    return node


# AcMultilayer.gdshader : hash, value_noise, detail_sample (deux lectures mélangées par un bruit large).
DETAIL_HLSL = """struct FRgDetail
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
    float3 Sample(Texture2D T, SamplerState S, float2 uv, float anti)
    {
        float3 a = Texture2DSample(T, S, uv).rgb;
        float2 rotated = float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.37 + float2(0.31, 0.57);
        float3 b = Texture2DSample(T, S, rotated).rgb;
        float k = smoothstep(0.3, 0.7, Noise(uv * 0.11));
        return lerp(a, b, k * 0.5 * anti);
    }
} rg;
float4 weight = Texture2DSample(Mask, MaskSampler, UV) * LayerEnabled;
float total = weight.x + weight.y + weight.z + weight.w;
float4 first = float4(0.0, 0.0, 0.0, 0.0);
if (LayerEnabled.x > 0.5) first.x = 1.0;
else if (LayerEnabled.y > 0.5) first.y = 1.0;
else if (LayerEnabled.z > 0.5) first.z = 1.0;
else first.w = 1.0;
weight += first * saturate(1.0 - total);
weight /= max(weight.x + weight.y + weight.z + weight.w, 1e-4);
float3 detail = weight.x * rg.Sample(LayerR, LayerRSampler, UV * LayerTile.x, AntiTiling)
    + weight.y * rg.Sample(LayerG, LayerGSampler, UV * LayerTile.y, AntiTiling)
    + weight.z * rg.Sample(LayerB, LayerBSampler, UV * LayerTile.z, AntiTiling)
    + weight.w * rg.Sample(LayerA, LayerASampler, UV * LayerTile.w, AntiTiling);
if (UseBase < 0.5 || ReplaceBase > 0.5) return detail;
float grain = dot(detail, float3(0.299, 0.587, 0.114)) / max(DetailMean, 0.02);
return Texture2DSample(BaseTex, BaseTexSampler, UV).rgb * lerp(1.0, clamp(grain, 0.5, 1.6), DetailStrength);"""


def build_multilayer(m):
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1700, -1400)
    textures = [(name, texture_object(m, name, path, -1200 + 150 * i)) for i, (name, path) in enumerate(
        (("Mask", NOIR), ("LayerR", BLANC), ("LayerG", BLANC), ("LayerB", BLANC), ("LayerA", BLANC), ("BaseTex", BLANC)))]
    enabled = vector4(m, "LayerEnabled", (1, 0, 0, 0), -200)
    tile = vector4(m, "LayerTile", (1, 1, 1, 1), 0)
    use_base = scalar(m, "UseBase", 0.0, 200)
    replace_base = scalar(m, "ReplaceBase", 1.0, 300)
    inputs = [("UV", uv, "")] + [(name, node, "") for name, node in textures]
    inputs += [("LayerEnabled", enabled, ""), ("LayerTile", tile, ""), ("UseBase", use_base, ""), ("ReplaceBase", replace_base, ""),
               ("DetailMean", scalar(m, "DetailMean", 0.5, 400), ""), ("DetailStrength", scalar(m, "DetailStrength", 0.8, 500), ""),
               ("AntiTiling", scalar(m, "AntiTiling", 1.0, 600), "")]
    albedo = rg.custom(m, DETAIL_HLSL, FLOAT3, inputs, x=-900, y=-900)

    # Sols teintés seulement : les surfaces en dur (base conservée) reçoivent la carte d'eau de la route.
    w = rg.custom(m, "return (UseBase > 0.5 && ReplaceBase < 0.5) ? 0.0 : Wetness;", FLOAT1,
                  [("UseBase", use_base, ""), ("ReplaceBase", replace_base, ""), ("Wetness", offroad_wetness(m, 700), "")], x=-900, y=0)
    normal_ws = rg.add(m, unreal.MaterialExpressionVertexNormalWS, -1700, 800)
    view = rg.add(m, unreal.MaterialExpressionCameraVectorWS, -1700, 900)
    rough = rg.custom(m, "return Base - FresnelC * pow(1.0 - saturate(dot(normalize(N), V)), FresnelExp);", FLOAT1,
                      [("Base", scalar(m, "RoughnessBase", 0.9, 1000), ""), ("FresnelC", scalar(m, "FresnelC", 0.0, 1100), ""),
                       ("FresnelExp", scalar(m, "FresnelExp", 6.0, 1200), ""), ("N", normal_ws, ""), ("V", view, "")], x=-900, y=300)
    humide = wet(m, albedo, rough, w, 0)
    # Même F0 que Godot (0,16 s²) : spéculaire Unreal (F0 = 0,08 s) = 2 s².
    specular = rg.custom(m, "float s = min(1.0, Level + 0.12 * W); return 2.0 * s * s;", FLOAT1,
                         [("Level", scalar(m, "SpecularLevel", 0.3, 1300), ""), ("W", w, "")], x=-300, y=400)
    normal = rg.custom(m, """if (UseNormal < 0.5) return float3(0.0, 0.0, 1.0);
float3 n = UnpackNormalMap(Texture2DSample(DetailNormal, DetailNormalSampler, UV * NormalTile));
n.xy *= NormalStrength;
return normalize(n);""", FLOAT3,
                       [("UV", uv, ""), ("DetailNormal", texture_object(m, "DetailNormal", NORMALE, 1400), ""),
                        ("UseNormal", scalar(m, "UseNormal", 0.0, 1500), ""), ("NormalTile", scalar(m, "NormalTile", 8.0, 1600), ""),
                        ("NormalStrength", scalar(m, "NormalStrength", 0.6, 1700), "")], x=-900, y=700)
    rg.connect_property(humide, "CouleurHumide", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(humide, "RugositeHumide", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(specular, "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)


def imported_inputs(m):
    """Paramètres communs repris du glTF : couleur (texture · facteur), normale et UV (KHR_texture_transform)."""
    coord = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1700, -1100)
    transform = vector4(m, "UvScaleOffset", (1, 1, 0, 0), -950)
    uv = rg.custom(m, "return UV * T.xy + T.zw;", unreal.CustomMaterialOutputType.CMOT_FLOAT2,
                   [("UV", coord, ""), ("T", transform, "")], x=-1300, y=-1000)

    def sample(name, path, y):
        node = rg.add(m, unreal.MaterialExpressionTextureSampleParameter2D, -1000, y)
        node.set_editor_property("parameter_name", name)
        node.set_editor_property("texture", unreal.load_asset(path))
        node.set_editor_property("sampler_type", sampler_type(path))
        rg.connect(uv, "", node, "UVs")
        return node

    base = sample("BaseColorTexture", BLANC, -800)
    color = rg.custom(m, "return T * F;", FLOAT3, [("T", base, "RGB"), ("F", vector3(m, "BaseColor", (1, 1, 1, 1), -600), "")], x=-650, y=-700)
    normal = rg.custom(m, "float3 n = N; n.xy *= S; return normalize(n);", FLOAT3,
                       [("N", sample("NormalTexture", NORMALE, -400), "RGB"), ("S", scalar(m, "NormalScale", 1.0, -300), "")], x=-650, y=-400)
    rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)
    return sample, base, color


def build_ground_simple(m):
    sample, _, color = imported_inputs(m)
    metal_rough = sample("MetallicRoughnessTexture", BLANC, 0)
    rough = rg.custom(m, "return T * F;", FLOAT1, [("T", metal_rough, "G"), ("F", scalar(m, "RoughnessFactor", 0.9, 200), "")], x=-650, y=0)
    humide = wet(m, color, rough, offroad_wetness(m, 400), 0)
    rg.connect_property(humide, "CouleurHumide", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(humide, "RugositeHumide", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(scalar(m, "Specular", 0.5, 500), "", unreal.MaterialProperty.MP_SPECULAR)


def vertex_occlusion(m, color):
    """Occlusion cuite dans la couleur de sommet des arbres 3D (ALBEDO · COLOR de Vegetation.gdshader) ; VertexAO = 0 : sans effet.
    Les couleurs de sommet du maillage construit sont codées en sRGB : décodées ici."""
    vertex = rg.add(m, unreal.MaterialExpressionVertexColor, -650, -1100)
    return rg.custom(m, "return C * lerp(float3(1.0, 1.0, 1.0), pow(saturate(V), 2.2), A);", FLOAT3,
                     [("C", color, ""), ("V", vertex, ""), ("A", scalar(m, "VertexAO", 0.0, -1000), "")], x=-300, y=-1000)


# Souffle des voitures (contrat-souffle.md), même formule que rgw_wake (Wind.gdshaderinc) : poids = feuillage à la hauteur y (écorce : 0),
# pieds à moins de 60 m de la caméra. Variables attendues : WP0-7, WD0-7 (MPC_RgWind), WakeCount, WakeOn, Time, P, Foot, Cam, y, Leaves, move.
WAKE_CORE_HLSL = """    float4 WP[8] = {WP0, WP1, WP2, WP3, WP4, WP5, WP6, WP7};
    float4 WD[8] = {WD0, WD1, WD2, WD3, WD4, WD5, WD6, WD7};
    float2 total = float2(0.0, 0.0);
    for (int i = 0; i < 8; i++)
    {
        if (i >= (int)(WakeCount + 0.5) || ww <= 0.0) break;
        float2 n = WD[i].xy;
        float nl = length(n);
        if (nl < 1e-3) continue;
        n /= nl;
        float v = WD[i].z;
        float2 rel = foot2 - WP[i].xy * 0.01;
        float s = -dot(rel, n);
        float reach = min(v, 40.0);
        if (s < -2.0 || s > reach) continue;
        float2 perp = rel - n * dot(rel, n);
        float l2 = dot(perp, perp);
        float qv = saturate(v / 70.0);
        float k = qv * qv * exp(-l2 / 18.0) * (1.0 - saturate(s / max(reach, 1e-3)));
        float2 lateral = perp / max(sqrt(l2), 1e-3);
        total += 0.25 * k * ww * (0.6 + 0.4 * sin(6.2831853 * 6.0 * Time + s)) * normalize(0.6 * n + 0.4 * lateral);
    }
    float tl = length(total);
    if (tl > 0.35) total *= 0.35 / tl;
"""
WAKE_HLSL = """if (WakeOn > 0.5 && WakeCount > 0.5 && Leaves > 0.5 && distance(Foot.xy, Cam.xy) < 6000.0)
{
    float ww = saturate(1.0 - y / 4.0) * saturate(y / 0.3);
    float2 foot2 = Foot.xy * 0.01;
""" + WAKE_CORE_HLSL + """    move.xy += total * 100.0;
}"""


def wake_inputs(m, y0):
    """Entrées de la boucle de souffle : WakeOn, WakeCount, WP0-7 et WD0-7 de MPC_RgWind."""
    entrees = [("WakeOn", wind_param(m, "WindWake", y0), ""), ("WakeCount", wind_param(m, "WakeCount", y0 + 100), "")]
    for i in range(8):
        entrees.append((f"WP{i}", wind_param(m, f"WakeP{i}", y0 + 200 + 100 * i), ""))
        entrees.append((f"WD{i}", wind_param(m, f"WakeD{i}", y0 + 1000 + 100 * i), ""))
    return entrees


# Tronc (A) et feuilles (contrat-shader.md). Pied = position de l'instance (pivot au pied de l'arbre) ; hauteur monde = TreeHeight · échelle.
TRONC_HLSL = WIND_HLSL + """float2 foot = Foot.xy * 0.01;
float2 scroll = float2(SX, SY) * 0.01;
float2 dir = float2(DX, DY);
float q = saturate(U);
float r = rgw.R(foot, scroll, U);
float phi = rgw.Phase(foot);
float3 move = float3(0.0, 0.0, 0.0);
float h = max(Height * Scale, 0.1);
float y = max(P.z - Foot.z, 0.0) * 0.01;
if (Trees > 0.5 && h >= 0.5)
{
    float a = saturate(y / h);
    a *= a;
    float f = clamp(1.6 / sqrt(h), 0.2, 1.2);
    float d = a * q * h * (0.035 * pow(r, 1.5) + 0.015 * (0.15 + r) * sin(6.2831853 * f * Time + phi));
    move.xy += dir * d * 100.0;
    move.z -= d * d / (2.0 * max(y, 1.0)) * 100.0;
}
if (Leaves > 0.5 && Trees > 0.5)
{
    float fade = 1.0 - smoothstep(40.0, 70.0, distance(P, Cam) * 0.01);
    float amp = fade * q * (0.004 + 0.035 * r) * sin(6.2831853 * 4.0 * Time + dot(P * 0.01, float3(7.1, 5.3, 6.7)));
    move += normalize(N) * amp * 100.0;
}
if (Branches > 0.5 && Trees > 0.5)
{
    // Branches (contrat-shader.md) : poids = UV2.x, phase = UV2.y ; Unreal inverse le v du glTF à l'import.
    float bw2 = UV2.x * UV2.x;
    float fadeB = 1.0 - smoothstep(120.0, 180.0, distance(P, Cam) * 0.01);
    float kB = fadeB * r * q * bw2;
    float pB = 1.0 - UV2.y;
    move.xy += dir * 0.18 * kB * sin(6.2831853 * 1.3 * Time + 6.2831853 * pB + phi) * 100.0;
    move.z += 0.08 * kB * sin(6.2831853 * 1.7 * Time + 12.566371 * pB + phi) * 100.0;
}
""" + WAKE_HLSL + """
return move;"""


def wind_offset(m, leaves):
    """Déplacement de sommet (cm, monde) : tronc, et feuilles si leaves."""
    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -1000, 400)
    position.set_editor_property("world_position_shader_offset", unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    pivot = rg.add(m, unreal.MaterialExpressionObjectPositionWS, -1000, 500)
    # Échelle de l'instance : longueur de l'axe Z local transformé dans le monde.
    axis = rg.add(m, unreal.MaterialExpressionConstant3Vector, -1300, 900)
    axis.set_editor_property("constant", unreal.LinearColor(0, 0, 1, 0))
    scaled = rg.add(m, unreal.MaterialExpressionTransform, -1100, 900)
    scaled.set_editor_property("transform_source_type", unreal.MaterialVectorCoordTransformSource.TRANSFORMSOURCE_LOCAL)
    scaled.set_editor_property("transform_type", unreal.MaterialVectorCoordTransform.TRANSFORM_WORLD)
    rg.connect(axis, "", scaled, "")
    scale = rg.add(m, unreal.MaterialExpressionLength, -900, 900)
    rg.connect(scaled, "", scale, "")
    uv2 = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1000, 1000)
    uv2.set_editor_property("coordinate_index", 1)
    entrees = [("P", position, ""), ("Foot", pivot, ""), ("Scale", scale, ""),
               ("N", rg.add(m, unreal.MaterialExpressionVertexNormalWS, -1000, 600), ""),
               ("Cam", rg.add(m, unreal.MaterialExpressionCameraPositionWS, -1000, 800), ""),
               ("Time", rg.add(m, unreal.MaterialExpressionTime, -1000, 700), ""),
               ("Height", scalar(m, "TreeHeight", 10.0, 1000), ""),
               ("Leaves", constant(m, 1.0 if leaves else 0.0, 1100), ""),
               ("UV2", uv2, "")]
    for nom, parametre, y in (("DX", "WindDirX", 1200), ("DY", "WindDirY", 1300), ("U", "WindU", 1400),
                              ("SX", "WindScrollX", 1500), ("SY", "WindScrollY", 1600), ("Trees", "WindTrees", 1700),
                              ("Branches", "WindBranches", 1800)):
        entrees.append((nom, wind_param(m, parametre, y), ""))
    entrees += wake_inputs(m, 1900)
    return rg.custom(m, TRONC_HLSL, FLOAT3, entrees, x=-650, y=500)


def build_bark(m):
    """Écorce des arbres 3D : opaque, couleur · occlusion, normale (Vegetation.gdshader, leaf = false)."""
    _, _, tint = imported_inputs(m)
    rg.connect_property(vertex_occlusion(m, tint), "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(scalar(m, "RoughnessFactor", 0.9, 100), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(scalar(m, "Specular", 0.08, 200), "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(wind_offset(m, leaves=False), "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)


def build_foliage(m):
    """Masqué, deux faces ; le modèle feuillage deux faces devient une surface fine à sous-surface sous Substrate."""
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_MASKED)
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_TWO_SIDED_FOLIAGE)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("opacity_mask_clip_value", 0.4)
    _, base, tint = imported_inputs(m)
    color = vertex_occlusion(m, tint)
    mask = rg.custom(m, "return A;", FLOAT1, [("A", base, "A")], x=-300, y=-800)
    # BACKLIGHT de Godot : base · 0,45.
    through = rg.custom(m, "return C * S;", FLOAT3, [("C", color, ""), ("S", scalar(m, "BacklightScale", 0.45, 0), "")], x=-300, y=-400)
    wind = wind_offset(m, leaves=True)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(mask, "", unreal.MaterialProperty.MP_OPACITY_MASK)
    rg.connect_property(through, "", unreal.MaterialProperty.MP_SUBSURFACE_COLOR)
    rg.connect_property(scalar(m, "RoughnessFactor", 0.9, 100), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(scalar(m, "Specular", 0.5, 200), "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(wind, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)


MAITRES = (
    ("M_RgMultilayer", build_multilayer, ("Mask", "LayerR", "LayerG", "LayerB", "LayerA", "BaseTex", "DetailNormal", "LayerEnabled", "LayerTile")),
    ("M_RgGroundSimple", build_ground_simple, ("BaseColorTexture", "NormalTexture", "BaseColor", "UvScaleOffset", "RoughnessFactor")),
    ("M_RgFoliage", build_foliage, ("BaseColorTexture", "NormalTexture", "BaseColor", "UvScaleOffset", "BacklightScale", "VertexAO", "TreeHeight")),
    ("M_RgBark", build_bark, ("BaseColorTexture", "NormalTexture", "BaseColor", "UvScaleOffset", "VertexAO", "TreeHeight")),
)


def verify(name, attendus):
    m = unreal.EditorAssetLibrary.load_asset(f"{DOSSIER}/{name}")
    if m is None:
        rg.log(f"{name} erreur : introuvable au rechargement")
        return False
    noms = set()
    for lst in (MEL.get_texture_parameter_names(m), MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)):
        noms.update(str(n) for n in lst)
    manquants = [n for n in attendus if n not in noms]
    # recompile_material ne lève pas d'exception : zéro instruction signale des shaders absents.
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{name} instructions={instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants and instructions > 0


def build_all():
    ok = True
    for name, build, attendus in MAITRES:
        m = rg.create_material(name, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
        m.set_editor_property("used_with_nanite", True)
        m.set_editor_property("used_with_instanced_static_meshes", True)
        build(m)
        ok = rg.finish(m) and verify(name, attendus) and ok
    return ok
