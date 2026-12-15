"""Maîtres des sols, du feuillage et de l'écorce (docs/plans/52-unreal-sols-vegetation/contrat-sols.md, « Maîtres de sol »). Journal : lignes RG_MATERIAL.

M_RgMultilayer porte le client Godot (hors état de route, laissé au calque de route) ; M_RgGroundSimple garde couleur,
rugosité et normale du glTF ; M_RgFoliage porte la couleur du client Godot. Les sols finissent par MF_RgWetGround.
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


def function_call(m, name, inputs, y):
    """Appel de la fonction de matériau name ; inputs : (entrée, expression, sortie)."""
    call = rg.add(m, unreal.MaterialExpressionMaterialFunctionCall, -300, y)
    call.set_editor_property("material_function", unreal.load_asset(f"{rg.DOSSIER}/{name}"))
    for entree, expression, sortie in inputs:
        rg.connect(expression, sortie, call, entree)
    return call


def wet(m, color, rough, w, y, color_out=""):
    """Appel de MF_RgWetGround ; renvoie le nœud (sorties CouleurHumide et RugositeHumide)."""
    return function_call(m, "MF_RgWetGround", [("Couleur", color, color_out), ("Rugosite", rough, ""), ("W", w, "")], y)


def color_matrix(m, color, prefix, y, color_out=""):
    """Matrice de couleur du contrat (c' = max(M x c, 0)), cuite à l'import en trois vecteurs <prefix>Matrix0-2 ; identité par défaut."""
    rows = [(f"M{i}", vector3(m, f"{prefix}Matrix{i}", tuple(1.0 if i == j else 0.0 for j in range(3)) + (1.0,), y + 100 + 60 * i), "")
            for i in range(3)]
    return rg.custom(m, "return max(float3(dot(M0, C), dot(M1, C), dot(M2, C)), 0.0);", FLOAT3, [("C", color, color_out)] + rows, x=-100, y=y)


def layer_active(m, y, condition=None):
    """Actif d'un calque (plan 80) : qualité RenderQuality de MPC_RgWeather au moins égale à MinQuality, et condition (0 ou 1) du maître."""
    quality = rg.add(m, unreal.MaterialExpressionCollectionParameter, -1700, y)
    quality.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWeather"))
    quality.set_editor_property("parameter_name", "RenderQuality")
    inputs = [("Quality", quality, ""), ("MinQuality", scalar(m, "MinQuality", 0.0, y + 100), "")]
    code = "return step(MinQuality - 0.5, Quality)"
    if condition is not None:
        inputs.append(("C", condition, ""))
        code += " * C"
    return rg.custom(m, code + ";", FLOAT1, inputs, x=-900, y=y)


def two_components(m, source, y):
    node = rg.add(m, unreal.MaterialExpressionComponentMask, -1300, y)
    for canal in "rgba":
        node.set_editor_property(canal, canal in "rg")
    rg.connect(source, "", node, "")
    return node


def world_position(m, y):
    node = rg.add(m, unreal.MaterialExpressionWorldPosition, -1700, y)
    node.set_editor_property("world_position_shader_offset", unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    return node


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


def grass_green(m, y):
    """GrassGreen01 de la vue de saison (plan 91), écrit à chaque image dans MPC_RgWeather par ARacingEnvironment::Tick ; 1 : herbe d'origine."""
    node = rg.add(m, unreal.MaterialExpressionCollectionParameter, -1700, y)
    node.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWeather"))
    node.set_editor_property("parameter_name", "GrassGreen")
    return node


# Herbe selon la saison (contrat-contenu-saisons.md) : couleur = mix(teinte jaunie, teinte actuelle, GrassGreen01), même formule que le client Godot.
GRASS_SEASON_HLSL = "lerp(float3(0.62, 0.55, 0.36), C, saturate(G))"


def grass_season(m, color, condition, x, y, color_out=""):
    """Teinte jaunie des sols d'herbe : condition (0 ou 1, paramètre GrassSurface du matériau) × GrassGreen ; sans effet à GrassGreen = 1."""
    return rg.custom(m, f"return lerp(C, {GRASS_SEASON_HLSL}, S);", FLOAT3,
                     [("C", color, color_out), ("G", grass_green(m, y + 100), ""), ("S", condition, "")], x=x, y=y)


# Terrain lointain (plan 92, contrat-contenu-autres.md), même formule que season_far du client Godot : Far = (teinte linéaire, poids w) de
# MPC_RgWeather (SeasonFar, posé par ARacingVegetation) ; masque des pixels à dominante verte ; S = 1 hors herbe et hors surfaces en dur ; w = 0 : rien ne change.
SEASON_FAR_HLSL = """if (Far.a <= 0.0 || S < 0.5) return C;
float m = smoothstep(0.05, 0.15, C.g - max(C.r, C.b));
return lerp(C, Far.rgb, saturate(Far.a) * m);"""


def season_far(m, color, grass, paved, x, y):
    """Teinte du vert résiduel du terrain lointain (multicouches non remplacés, hors calque d'herbe déjà piloté par GrassGreen) ; sans effet à w = 0."""
    far = rg.add(m, unreal.MaterialExpressionCollectionParameter, -1700, y + 100)
    far.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWeather"))
    far.set_editor_property("parameter_name", "SeasonFar")
    free = rg.custom(m, "return (G < 0.5 && P < 0.5) ? 1.0 : 0.0;", FLOAT1, [("G", grass, ""), ("P", paved, "")], x=x - 200, y=y + 200)
    return rg.custom(m, SEASON_FAR_HLSL, FLOAT3, [("C", color, ""), ("Far", far, ""), ("S", free, "")], x=x, y=y)


# Saisons des arbres (contrat-contenu-saisons.md), même formules que le client Godot : h = hachage de la position du pied de l'arbre.
SEASON_HLSL = """struct FRgSeason
{
    float Hash(float3 p)
    {
        p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
        p *= 17.0;
        return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
    }
};
FRgSeason rgs;
"""
SEASON_COLOR_HLSL = SEASON_HLSL + """if (On * Leaves < 0.5) return C;
float h = rgs.Hash(Foot * 0.01);
float autumn = saturate(Autumn + 0.2 * (h - 0.5));
// Floraison (plan 92) : atlas fleuri mélangé à l'atlas feuillu selon Bloom (essences à SeasonBloomTexOn), comme rgs_summer du client Godot.
float3 summer = BloomTexOn > 0.5 ? lerp(C, B, saturate(Bloom)) : C;
float3 c = summer;
if (PaletteOn > 0.5)
{
    float lum = saturate(dot(summer, float3(0.2126, 0.7152, 0.0722)));
    c = lerp(summer, Texture2DSampleLevel(Pal, PalSampler, float2(lum, 0.5), 0).rgb, autumn);
}
return lerp(c, float3(0.75, 0.85, 0.45), 0.5 * Flush);"""
# Carte gardée si son hachage reste sous le feuillage restant ; la carte est approchée par une cellule de 25 cm du repère de l'arbre (pas de varying plat en Unreal).
SEASON_MASK_HLSL = SEASON_HLSL + """if (On * Leaves < 0.5) return A;
float h = rgs.Hash(Foot * 0.01);
float leaf = saturate(Leaf + 0.15 * (h - 0.5));
float card = rgs.Hash(floor((P - Foot) * 0.04) + 7.3);
return card >= leaf ? 0.0 : A;"""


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


# Client Godot : hash, value_noise, detail_sample (deux lectures mélangées par un bruit large).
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
    # Calque SlabTint (surfaces en dur seulement, comme Godot) ; teinte 0 : sans effet.
    paved = rg.custom(m, "return (UseBase > 0.5 && ReplaceBase < 0.5) ? 1.0 : 0.0;", FLOAT1,
                      [("UseBase", use_base, ""), ("ReplaceBase", replace_base, "")], x=-1300, y=1900)
    # Sol d'herbe des textures AC (classe herbe, base remplacée) : teinte jaunie selon la saison (le client Godot, grass_surface).
    grass = rg.custom(m, "return (G > 0.5 && R > 0.5) ? 1.0 : 0.0;", FLOAT1,
                      [("G", scalar(m, "GrassSurface", 0.0, 2300), ""), ("R", replace_base, "")], x=-1300, y=2300)
    seasonal = grass_season(m, albedo, grass, -1100, 2400)
    seasonal = season_far(m, seasonal, grass, paved, -900, 2500)   # plan 92 : vert résiduel du terrain lointain
    slab = function_call(m, "MF_RgSlabTint", [("Couleur", seasonal, ""), ("UV", uv, ""),
                                              ("Cellules", two_components(m, vector3(m, "SlabCells", (0, 0, 0, 0), 2000), 2000), ""),
                                              ("Teinte", scalar(m, "SlabTint", 0.0, 2100), ""),
                                              ("Actif", layer_active(m, 2200, paved), "")], -300)
    # Calque RoadTone (surfaces en dur) : matrice du contrat sur la couleur après SlabTint ; identité par défaut.
    toned = color_matrix(m, slab, "Road", 2600, color_out="Couleur")
    humide = wet(m, toned, rough, w, 0)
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


def imported_inputs(m, normal_out=None):
    """Paramètres communs repris du glTF : couleur (texture · facteur), normale et UV (KHR_texture_transform).
    normal_out : liste qui reçoit le nœud de normale (non connecté) quand l'appelant la complète lui-même."""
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
    if normal_out is None:
        rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)
    else:
        normal_out.append(normal)
    return sample, base, color


# Champs de sol publiés par l'hôte  : herbe écrasée (RGBA : couchée, arrachée, direction X et Z, 128 = 0)
# et ornières (R, 191 = sol intact, 0,2 m par unité). Fenêtre (origine X, origine Z, taille, texel) en mètres Godot ; taille 0 : champ absent.
# Position monde Unreal (cm) vers le plan Godot : (Y, -X) / 100.
FIELD_NOISE_HLSL = """struct FRgField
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
    float Fbm(float2 p)
    {
        float s = 0.0;
        float a = 0.5;
        for (int k = 0; k < 3; k++)
        {
            s += a * Noise(p);
            p = float2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6) + 17.1;
            a *= 0.5;
        }
        return s / 0.875;
    }
} rgf;
"""

# Client Godot : distance au bitume et aux vibreurs (carte V, fenêtre VW = origine X, origine Z, taille, distance maximale codée) ;
# entrées : world (plan Godot, m). Sorties : vd (m, 99 hors carte), vergeSoil (poids de la bande de terre), vergeWear (usure de l'herbe, 0 près de la piste).
# Fenêtre de taille 0 (circuit sans bord de piste) : vd = 99, vergeSoil = 0, vergeWear = 1.
VERGE_DISTANCE_HLSL = """float vd = 99.0;
float vergeSoil = 0.0;
float vergeWear = 1.0;
if (VW.z > 0.0)
{
    float2 uvv = (world - VW.xy) / VW.z;
    if (uvv.x >= 0.0 && uvv.y >= 0.0 && uvv.x <= 1.0 && uvv.y <= 1.0) vd = Texture2DSampleLevel(V, VSampler, uvv, 0).r * VW.w;
    float reach = 0.2 + 0.75 * rgf.Noise(world * 0.8 + 5.0) + 0.3 * rgf.Noise(world * 3.7);
    vergeSoil = vd > 2.4 ? 0.0 : 1.0 - smoothstep(reach * 0.3, reach * 1.2 + 0.12, vd);
    vergeWear = smoothstep(0.3, 2.2 + 3.0 * rgf.Noise(world * 0.8), vd);
}
"""

# verge_ground : macro-variations, usure puis bande de terre sur la couleur col (linéaire ; les teintes de Godot converties).
VERGE_GROUND_HLSL = """if (VW.z > 0.0)
{
    float wide = rgf.Fbm(world * 0.035);
    float patches = rgf.Noise(world * 0.22 + 31.0) * 0.65 + rgf.Noise(world * 0.51 + 7.0) * 0.35;
    float dry = smoothstep(0.46, 0.66, wide * 0.7 + patches * 0.3);
    float lush = smoothstep(0.46, 0.66, (1.0 - wide) * 0.7 + (1.0 - patches) * 0.3);
    float luma0 = dot(col, float3(0.299, 0.587, 0.114));
    col = lerp(col, float3(1.55, 1.2, 0.55) * luma0, dry * 0.75);
    col = lerp(col, col * float3(0.7, 1.1, 0.62), lush * 0.7);
    col *= 0.8 + 0.4 * (rgf.Noise(world * 2.7 + 5.0) * 0.6 + rgf.Noise(world * 7.9) * 0.4);
    float luma1 = dot(col, float3(0.299, 0.587, 0.114));
    col = lerp(float3(1.4, 1.15, 0.6) * luma1 * 0.95, col, vergeWear * 0.5 + 0.5);
    if (vergeSoil > 0.0)
    {
        float vgrain = rgf.Noise(world * 38.0);
        float vfine = rgf.Noise(world * 120.0);
        float3 vsoil = float3(0.0546, 0.0331, 0.0168) * (0.62 + 0.7 * vgrain) * (0.8 + 0.4 * vfine);
        float pebble = smoothstep(0.7, 0.85, rgf.Noise(world * 62.0 + 3.0));
        vsoil = lerp(vsoil, float3(0.214, 0.18, 0.133) * (0.7 + 0.5 * vfine), pebble * 0.65);
        col = lerp(col, vsoil, vergeSoil * 0.95);
    }
}
"""

# Client Godot : grass_damage et grass_bare ; renvoie (couchée, arrachée, directionX, directionZ) en repère Godot.
GRASS_DAMAGE_HLSL = """float4 damage = float4(0.0, 0.0, 0.0, 0.0);
if (GW.z > 0.0)
{
    float2 uvd = (world - GW.xy) / GW.z;
    if (uvd.x >= 0.0 && uvd.y >= 0.0 && uvd.x <= 1.0 && uvd.y <= 1.0)
    {
        float4 sd = Texture2DSampleLevel(G, GSampler, uvd, 0);
        damage = float4(sd.r, sd.g, sd.ba * (255.0 / 127.0) - float2(128.0 / 127.0, 128.0 / 127.0));
    }
}
float ragged = rgf.Noise(world * 6.5) * 0.45 + rgf.Noise(world * 23.0) * 0.35 + rgf.Noise(world * 71.0) * 0.2;
float bare = smoothstep(0.0, 0.45, damage.y * 1.5 - 0.03 - ragged * 0.65);
"""

def field_texture(m, name, y):
    """Texture de champ (linéaire, noire par défaut) : le sol et les brins la reçoivent à l'exécution (RacingGroundFields)."""
    node = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1700, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("texture", unreal.load_asset(NOIR))
    node.set_editor_property("sampler_type", unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR)
    return node


# grass.tint (le client Godot, même bruit à quatre octaves que les brins) ; entrée world (plan Godot, m), colore col.
# Le bord de piste (VW.z > 0) remplace cette variation, comme sous Godot.
GROUND_TINT_HLSL = """struct FRgTint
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
    float Fbm(float2 p)
    {
        float s = 0.0;
        float a = 0.5;
        for (int k = 0; k < 4; k++)
        {
            s += a * Noise(p);
            p = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.03 + 17.1;
            a *= 0.5;
        }
        return s / 0.9375;
    }
} rgt;
if (GroundTint > 0.0 && VW.z <= 0.0)
{
    float k = (rgt.Fbm(world * 0.0042 + 71.0) * 0.65 + rgt.Fbm(world * 0.013 + 13.0) * 0.35 - 0.5) * 2.0;
    col *= 1.0 + GroundTint * k * float3(0.55, 0.3, -0.2);
}
"""


# Matériaux scannés du sol (plan 86, contrat-sol.md) : textures du rôle projetées en monde (mètres Godot), à l'échelle du tableau et à 0,27 fois
# cette échelle, mélangées par un bruit de 25 m. ScanBlend 0 : la branche est sautée (aucun échantillonnage) et le glTF reste tel quel.
SCAN_NOISE_HLSL = """struct FRgScan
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
} rgs;
float2 world = float2(P.y, -P.x) * 0.01;
float2 uv1 = world / max(Tile, 0.1);
float2 uv2 = uv1 / 0.27;
float mixw = smoothstep(0.25, 0.75, rgs.Noise(world / 25.0));
"""


def scan_texture(m, name, path, sampler, y):
    node = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1700, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("texture", unreal.load_asset(path))
    node.set_editor_property("sampler_type", sampler)
    return node


def scan_layers(m, position, color, rough, normal):
    """(couleur, rugosité, normale) après le mélange avec le scan ; renvoie les trois nœuds d'entrée si ScanBlend vaut 0 (branche sautée)."""
    blend = scalar(m, "ScanBlend", 0.0, 5000)
    tile = scalar(m, "ScanTile", 3.0, 5100)
    color_tex = scan_texture(m, "ScanColorTex", BLANC, unreal.MaterialSamplerType.SAMPLERTYPE_COLOR, 5200)
    normal_tex = scan_texture(m, "ScanNormalTex", NORMALE, unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL, 5300)
    rough_tex = scan_texture(m, "ScanRoughTex", NOIR, unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR, 5400)
    sample = "Texture2DSampleGrad(T, TSampler, {0}, ddx({0}), ddy({0}))"
    scanned_color = rg.custom(m, SCAN_NOISE_HLSL + """if (Blend <= 0.0) return C;
float3 s = lerp(""" + sample.format("uv1") + ".rgb, " + sample.format("uv2") + """.rgb, mixw);
float luma = dot(s, float3(0.299, 0.587, 0.114));
float3 scanned = Keep > 0.5 ? C * clamp(luma / max(MeanLuma, 1e-3), 0.5, 1.5) : s * Ratio;
return lerp(C, scanned, saturate(Blend));""", FLOAT3,
                              [("C", color, ""), ("P", position, ""), ("T", color_tex, ""), ("Tile", tile, ""), ("Blend", blend, ""),
                               ("Keep", scalar(m, "ScanKeepColor", 0.0, 5500), ""), ("Ratio", vector3(m, "ScanColorRatio", (1, 1, 1, 1), 5600), ""),
                               ("MeanLuma", scalar(m, "ScanMeanLuma", 0.5, 5700), "")], x=-300, y=5000)
    scanned_rough = rg.custom(m, SCAN_NOISE_HLSL + """if (Blend <= 0.0) return R;
float r = lerp(""" + sample.format("uv1") + ".r, " + sample.format("uv2") + """.r, mixw);
return lerp(R, saturate(r), saturate(Blend));""", FLOAT1,
                              [("R", rough, ""), ("P", position, ""), ("T", rough_tex, ""), ("Tile", tile, ""), ("Blend", blend, "")], x=-300, y=5300)
    # Normale DirectX de Poly Haven (convention d'Unreal) : xy relus à la main (z recalculé), ajoutés à la normale du glTF.
    scanned_normal = rg.custom(m, SCAN_NOISE_HLSL + """if (Blend <= 0.0) return N;
float2 xy = lerp(""" + sample.format("uv1") + ".xy, " + sample.format("uv2") + """.xy, mixw) * 2.0 - 1.0;
return normalize(float3(N.xy + xy * saturate(Blend), N.z));""", FLOAT3,
                               [("N", normal, ""), ("P", position, ""), ("T", normal_tex, ""), ("Tile", tile, ""), ("Blend", blend, "")], x=-300, y=5600)
    return scanned_color, scanned_rough, scanned_normal


def build_ground_simple(m):
    """Couleur, rugosité et normale du glTF, plus l'herbe écrasée (couchée, terre à nu) et les ornières des champs de l'hôte
    (le client Godot, sans leur relief procédural ni les bas-côtés). Fenêtres de taille 0 : sol inchangé."""
    normal_nodes = []
    sample, _, color = imported_inputs(m, normal_nodes)
    metal_rough = sample("MetallicRoughnessTexture", BLANC, 0)
    rough = rg.custom(m, "return T * F;", FLOAT1, [("T", metal_rough, "G"), ("F", scalar(m, "RoughnessFactor", 0.9, 200), "")], x=-650, y=0)
    wetness = offroad_wetness(m, 400)

    grass_tex = field_texture(m, "GroundGrassTex", 2000)
    grass_window = vector4(m, "GroundGrassWindow", (0, 0, 0, 0.08), 2100)
    rut_tex = field_texture(m, "GroundRutTex", 2300)
    rut_window = vector4(m, "GroundRutWindow", (0, 0, 0, 0.04), 2400)
    verge_tex = field_texture(m, "GroundVergeTex", 2700)
    verge_window = vector4(m, "GroundVergeWindow", (0, 0, 0, 5.0), 2800)
    position = world_position(m, 2600)
    color, rough, scanned_normal = scan_layers(m, position, color, rough, normal_nodes[0])

    # Calque SoilDetail (relief, cailloux, texture projetée en monde) avant les champs ; SoilDetail 0 : couleur et rugosité du glTF.
    soil = function_call(m, "MF_RgSoilDetail", [
        ("Couleur", color, ""), ("Rugosite", rough, ""), ("Position", position, ""),
        ("Grain", texture_object(m, "SoilTexture", BLANC, 3100), ""), ("Teinte", vector3(m, "BaseColor", (1, 1, 1, 1), 3200), ""),
        ("Tuile", scalar(m, "SoilTile", 0.5, 3300), ""), ("Relief", scalar(m, "SoilRelief", 0.03, 3400), ""),
        ("Cailloux", scalar(m, "SoilPebble", 0.012, 3500), ""), ("TintScale", scalar(m, "SoilTintScale", 1.0, 3600), ""),
        ("Actif", layer_active(m, 3700, scalar(m, "SoilDetail", 0.0, 3900)), "")], 3100)

    # Sol : (couleur, poids de terre à nu ou remuée) ; herbe couchée plus claire et jaunie, terre brune granuleuse, sol remué plus sombre.
    fields = rg.custom(m, FIELD_NOISE_HLSL + """float2 world = float2(P.y, -P.x) * 0.01;
""" + GRASS_DAMAGE_HLSL + """float crush = damage.x * (1.0 - bare);
float3 col = C;
""" + GROUND_TINT_HLSL + VERGE_DISTANCE_HLSL + VERGE_GROUND_HLSL + """col = lerp(col, col * float3(1.08, 1.0, 0.72), crush);
col *= 1.0 - crush * 0.24;
float grain = rgf.Noise(world * 35.0);
float3 soil = float3(0.0646, 0.0409, 0.0225) * (0.65 + 0.7 * grain) * (0.82 + 0.36 * rgf.Noise(world * 110.0));
soil = lerp(soil, col * 0.7, smoothstep(0.78, 0.9, rgf.Noise(world * 52.0 + 7.0)) * 0.7);
soil *= 1.0 - 0.3 * Wet;
col = lerp(col, soil, bare * 0.92);
float rut = 0.0;
if (RW.z > 0.0)
{
    float2 uvr = (world - RW.xy) / RW.z;
    if (uvr.x >= 0.0 && uvr.y >= 0.0 && uvr.x <= 1.0 && uvr.y <= 1.0)
        rut = (Texture2DSampleLevel(R, RSampler, uvr, 0).r - 191.0 / 255.0) * 0.2;
}
float disturbed = saturate(-rut * 25.0);
col = lerp(col, col * float3(0.736, 0.704, 0.678), disturbed);
// grass.maxLuma : plafond doux de luminance du sol ; 0 : aucun.
if (MaxLuma > 0.0)
{
    float lum = dot(col, float3(0.299, 0.587, 0.114));
    col *= lerp(1.0, MaxLuma / max(lum, 1e-3), smoothstep(MaxLuma * 0.85, MaxLuma * 1.3, lum));
}
return float4(col, max(max(bare * 0.92, disturbed), vergeSoil * 0.8));""", FLOAT4,
                     [("C", soil, "Couleur"), ("P", position, ""), ("G", grass_tex, ""), ("GW", grass_window, ""), ("R", rut_tex, ""),
                      ("RW", rut_window, ""), ("Wet", wetness, ""), ("V", verge_tex, ""), ("VW", verge_window, ""),
                      ("GroundTint", scalar(m, "GroundTint", 0.0, 4000), ""), ("MaxLuma", scalar(m, "GroundMaxLuma", 0.0, 4100), "")], x=-300, y=2000)
    rgb = rg.add(m, unreal.MaterialExpressionComponentMask, -100, 2000)
    for canal, valeur in (("r", True), ("g", True), ("b", True), ("a", False)):
        rgb.set_editor_property(canal, valeur)
    rg.connect(fields, "", rgb, "")
    weight = rg.add(m, unreal.MaterialExpressionComponentMask, -100, 2200)
    for canal, valeur in (("r", False), ("g", False), ("b", False), ("a", True)):
        weight.set_editor_property(canal, valeur)
    rg.connect(fields, "", weight, "")
    scuffed = rg.custom(m, "return lerp(R, 0.95, saturate(K));", FLOAT1, [("R", soil, "Rugosite"), ("K", weight, "")], x=-300, y=2300)

    # Ornières : pente de la hauteur (différences centrées au pas d'un texel) en perturbation de la normale, repère tangent.
    slope = rg.custom(m, """float2 world = float2(P.y, -P.x) * 0.01;
if (RW.z <= 0.0) return float3(0.0, 0.0, 0.0);
float er = max(RW.w, 0.01);
float rx = 0.0, rz = 0.0;
float2 u0 = (world + float2(er, 0.0) - RW.xy) / RW.z;
float2 u1 = (world - float2(er, 0.0) - RW.xy) / RW.z;
float2 u2 = (world + float2(0.0, er) - RW.xy) / RW.z;
float2 u3 = (world - float2(0.0, er) - RW.xy) / RW.z;
float inside = step(0.0, min(min(u0.x, u1.x), min(u2.x, u3.x))) * step(0.0, min(min(u0.y, u1.y), min(u2.y, u3.y)))
    * step(max(max(u0.x, u1.x), max(u2.x, u3.x)), 1.0) * step(max(max(u0.y, u1.y), max(u2.y, u3.y)), 1.0);
rx = Texture2DSampleLevel(R, RSampler, u0, 0).r - Texture2DSampleLevel(R, RSampler, u1, 0).r;
rz = Texture2DSampleLevel(R, RSampler, u2, 0).r - Texture2DSampleLevel(R, RSampler, u3, 0).r;
rx *= 0.2 * inside;
rz *= 0.2 * inside;
return float3(rz / (2.0 * er), -rx / (2.0 * er), 0.0);""", FLOAT3,
                       [("P", position, ""), ("R", rut_tex, ""), ("RW", rut_window, "")], x=-300, y=2500)
    tangent = rg.add(m, unreal.MaterialExpressionTransform, -100, 2500)
    tangent.set_editor_property("transform_source_type", unreal.MaterialVectorCoordTransformSource.TRANSFORMSOURCE_WORLD)
    tangent.set_editor_property("transform_type", unreal.MaterialVectorCoordTransform.TRANSFORM_TANGENT)
    slopes = rg.add(m, unreal.MaterialExpressionAdd, -200, 2500)
    rg.connect(slope, "", slopes, "A")
    rg.connect(soil, "Pente", slopes, "B")
    rg.connect(slopes, "", tangent, "")
    normal = rg.custom(m, "return normalize(N + float3(D.xy, 0.0));", FLOAT3, [("N", scanned_normal, ""), ("D", tangent, "")], x=100, y=2500)
    rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)

    # Herbe selon la saison : GrassSurface = 1 sur les matériaux d'herbe, posé à l'import (rg_look_import.grass_season).
    seasonal = grass_season(m, rgb, scalar(m, "GrassSurface", 0.0, 4100), -300, 4100)
    toned = color_matrix(m, seasonal, "Grass", 4600)
    humide = wet(m, toned, scuffed, wetness, 0)
    # grass.backlight : reflet éteint aux angles rasants ; 0 : rugosité et spéculaire inchangés.
    backlight = scalar(m, "GroundBacklight", 0.0, 4200)
    graze = rg.custom(m, "return pow(1.0 - saturate(dot(normalize(N), V)), 2.0) * K;", FLOAT1,
                      [("N", rg.add(m, unreal.MaterialExpressionVertexNormalWS, -1700, 4300), ""),
                       ("V", rg.add(m, unreal.MaterialExpressionCameraVectorWS, -1700, 4400), ""), ("K", backlight, "")], x=-300, y=4200)
    veiled = rg.custom(m, "return lerp(R, 1.0, G);", FLOAT1, [("R", humide, "RugositeHumide"), ("G", graze, "")], x=-100, y=4200)
    specular = rg.custom(m, "return S * (1.0 - G);", FLOAT1, [("S", scalar(m, "Specular", 0.5, 500), ""), ("G", graze, "")], x=-100, y=4400)
    rg.connect_property(humide, "CouleurHumide", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(veiled, "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(specular, "", unreal.MaterialProperty.MP_SPECULAR)


def build_surface_layers(m):
    """Surface opaque du glTF sous les calques RoadTone, WallBlocks et Streaks (plan 80) ; paramètres par défaut : calques sans effet."""
    sample, _, color = imported_inputs(m)
    metal_rough = sample("MetallicRoughnessTexture", BLANC, 0)
    position = world_position(m, 600)
    normal_ws = rg.add(m, unreal.MaterialExpressionVertexNormalWS, -1700, 700)
    actif = layer_active(m, 800)
    tone = function_call(m, "MF_RgRoadTone", [
        ("Couleur", color, ""), ("Rugosite", scalar(m, "RoughnessFactor", 1.0, 100), ""),
        ("L0", vector3(m, "RoadMatrix0", (1, 0, 0, 1), 1000), ""), ("L1", vector3(m, "RoadMatrix1", (0, 1, 0, 1), 1020), ""),
        ("L2", vector3(m, "RoadMatrix2", (0, 0, 1, 1), 1040), ""), ("Plancher", scalar(m, "RoadRoughness", 0.0, 1100), ""), ("Actif", actif, "")], 0)
    rough = rg.custom(m, "return T * F;", FLOAT1, [("T", metal_rough, "G"), ("F", tone, "Rugosite")], x=-100, y=100)
    wall = function_call(m, "MF_RgWallBlocks", [
        ("Couleur", tone, "Couleur"), ("Rugosite", rough, ""), ("Position", position, ""), ("Normale", normal_ws, ""),
        ("AlbedoMax", scalar(m, "WallAlbedoMax", 0.0, 1200), ""), ("Joint", scalar(m, "WallJointSpacing", 0.0, 1300), ""),
        ("Haut", scalar(m, "WallTop", 1.05, 1400), ""), ("Usure", scalar(m, "WallWear", 0.0, 1500), ""),
        ("Sol", field_texture(m, "WallGroundTex", 1600), ""), ("SolFenetre", vector4(m, "WallGroundRect", (0, 0, 0, 0), 1700), ""),
        ("SolAltitude", vector4(m, "WallGroundAltitude", (0, 0, 0, 0), 1800), ""), ("Actif", actif, "")], 400)
    streaks = function_call(m, "MF_RgStreaks", [
        ("Couleur", wall, "Couleur"), ("Position", position, ""), ("Normale", normal_ws, ""),
        ("Force", scalar(m, "StreakStrength", 0.0, 1900), ""), ("Actif", actif, "")], 800)
    metallic = rg.custom(m, "return T * F;", FLOAT1, [("T", metal_rough, "B"), ("F", scalar(m, "MetallicFactor", 0.0, 200), "")], x=-100, y=200)
    rg.connect_property(streaks, "Couleur", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(wall, "Rugosite", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(metallic, "", unreal.MaterialProperty.MP_METALLIC)
    rg.connect_property(scalar(m, "Specular", 0.5, 300), "", unreal.MaterialProperty.MP_SPECULAR)


def vertex_occlusion(m, color):
    """Occlusion cuite dans la couleur de sommet des arbres 3D (ALBEDO · COLOR du client Godot) ; VertexAO = 0 : sans effet.
    Les couleurs de sommet du maillage construit sont codées en sRGB : décodées ici."""
    vertex = rg.add(m, unreal.MaterialExpressionVertexColor, -650, -1100)
    return rg.custom(m, "return C * lerp(float3(1.0, 1.0, 1.0), pow(saturate(V), 2.2), A);", FLOAT3,
                     [("C", color, ""), ("V", vertex, ""), ("A", scalar(m, "VertexAO", 0.0, -1000), "")], x=-300, y=-1000)


# Souffle des voitures (contrat-souffle.md), même formule que rgw_wake : poids = feuillage à la hauteur y (écorce : 0),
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
    """Écorce des arbres 3D : opaque, couleur · occlusion, normale (le client Godot, leaf = false)."""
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
    sample, base, tint = imported_inputs(m)
    # Saisons (plan 91) : paramètres par instance dynamique (RacingVegetation) ; SeasonOn = 0 : rendu d'origine.
    foot = rg.add(m, unreal.MaterialExpressionObjectPositionWS, -1700, 3000)
    on = scalar(m, "SeasonOn", 0.0, 3100)
    leaves = scalar(m, "SeasonLeaves", 0.0, 3200)
    seasonal = rg.custom(m, SEASON_COLOR_HLSL, FLOAT3,
                         [("C", tint, ""), ("Foot", foot, ""), ("On", on, ""), ("Leaves", leaves, ""), ("Autumn", scalar(m, "SeasonAutumn", 0.0, 3300), ""),
                          ("Flush", scalar(m, "SeasonFlush", 0.0, 3400), ""), ("PaletteOn", scalar(m, "SeasonPaletteOn", 0.0, 3500), ""),
                          ("Pal", texture_object(m, "SeasonPalette", BLANC, 3600), ""), ("Bloom", scalar(m, "SeasonBloom", 0.0, 3900), ""),
                          ("BloomTexOn", scalar(m, "SeasonBloomTexOn", 0.0, 4000), ""), ("B", sample("SeasonBloomTex", BLANC, 3950), "RGB")], x=-500, y=-1000)
    color = vertex_occlusion(m, color_matrix(m, seasonal, "Foliage", -1300))
    mask = rg.custom(m, SEASON_MASK_HLSL, FLOAT1,
                     [("A", base, "A"), ("Foot", foot, ""), ("P", world_position(m, 3700), ""), ("On", on, ""), ("Leaves", leaves, ""),
                      ("Leaf", scalar(m, "SeasonLeaf", 1.0, 3800), "")], x=-300, y=-800)
    # BACKLIGHT de Godot : base · 0,45 ; contre-jour (plan 86, UnrealLeafTransmission) : transmission = base · (1,2 ; 1,35 ; 0,8) bornée à 1,
    # épaisseur 0,5 mm, poids multiplié par LeafTransmission de MPC_RgVegetation (0 coupée, 1 active).
    leaf = rg.add(m, unreal.MaterialExpressionCollectionParameter, -1700, 2100)
    leaf.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgVegetation"))
    leaf.set_editor_property("parameter_name", "LeafTransmission")
    through = rg.custom(m, "return saturate(C * float3(1.2, 1.35, 0.8)) * S * T;", FLOAT3,
                        [("C", color, ""), ("S", scalar(m, "BacklightScale", 0.45, 0), ""), ("T", leaf, "")], x=-300, y=-400)
    wind = wind_offset(m, leaves=True)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(mask, "", unreal.MaterialProperty.MP_OPACITY_MASK)
    rg.connect_property(through, "", unreal.MaterialProperty.MP_SUBSURFACE_COLOR)
    rg.connect_property(scalar(m, "RoughnessFactor", 0.9, 100), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(scalar(m, "Specular", 0.5, 200), "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(wind, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)


MAITRES = (
    ("M_RgMultilayer", build_multilayer, ("Mask", "LayerR", "LayerG", "LayerB", "LayerA", "BaseTex", "DetailNormal", "LayerEnabled", "LayerTile",
                                          "SlabCells", "SlabTint", "MinQuality", "GrassSurface", "RoadMatrix0", "RoadMatrix1", "RoadMatrix2")),
    ("M_RgGroundSimple", build_ground_simple, ("BaseColorTexture", "NormalTexture", "BaseColor", "UvScaleOffset", "RoughnessFactor",
                                              "GroundGrassTex", "GroundGrassWindow", "GroundRutTex", "GroundRutWindow", "GroundVergeTex", "GroundVergeWindow",
                                              "SoilTexture", "SoilDetail", "SoilTile", "SoilRelief", "SoilPebble", "SoilTintScale", "MinQuality",
                                              "GroundTint", "GroundMaxLuma", "GroundBacklight",
                                              "ScanBlend", "ScanTile", "ScanKeepColor", "ScanColorRatio", "ScanMeanLuma",
                                              "ScanColorTex", "ScanNormalTex", "ScanRoughTex", "GrassSurface", "GrassMatrix0", "GrassMatrix1", "GrassMatrix2")),
    ("M_RgSurfaceLayers", build_surface_layers, ("BaseColorTexture", "NormalTexture", "MetallicRoughnessTexture", "BaseColor", "UvScaleOffset",
                                                "RoughnessFactor", "MetallicFactor", "Specular", "StreakStrength", "WallAlbedoMax",
                                                "WallJointSpacing", "WallTop", "WallWear", "WallGroundTex", "WallGroundRect",
                                                "WallGroundAltitude", "RoadMatrix0", "RoadMatrix1", "RoadMatrix2", "RoadRoughness", "MinQuality")),
    ("M_RgFoliage", build_foliage, ("BaseColorTexture", "NormalTexture", "BaseColor", "UvScaleOffset", "BacklightScale", "VertexAO", "TreeHeight",
                                   "SeasonOn", "SeasonLeaves", "SeasonLeaf", "SeasonAutumn", "SeasonFlush", "SeasonPaletteOn", "SeasonPalette",
                                   "SeasonBloom", "SeasonBloomTexOn", "SeasonBloomTex", "FoliageMatrix0", "FoliageMatrix1", "FoliageMatrix2")),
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
