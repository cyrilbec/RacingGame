"""Fonctions de matériau des calques de surface (plan 80), une par SurfaceLayerKind. Journal : lignes RG_MATERIAL.

MF_RgStreaks et MF_RgWallBlocks : le client Godot (coulures, murs béton) ; MF_RgSlabTint : teinte par dalle
du client Godot ; MF_RgSoilDetail : le client Godot sans son parallax ; MF_RgRoadTone : le client Godot.
Chaque fonction est neutre quand Actif vaut 0 (qualité sous MinQuality). Position monde Unreal (cm) vers Godot (m) : (Y, Z, -X) / 100.
"""
import unreal

import rg_materials as rg

FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3
FLOAT4 = unreal.CustomMaterialOutputType.CMOT_FLOAT4

TYPES = {"s": "FUNCTION_INPUT_SCALAR", "v2": "FUNCTION_INPUT_VECTOR2", "v3": "FUNCTION_INPUT_VECTOR3",
         "v4": "FUNCTION_INPUT_VECTOR4", "t": "FUNCTION_INPUT_TEXTURE2D"}

NOISE_METHODS = """    float Hash(float2 p)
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
"""

STREAKS_HLSL = "struct FRgStreak\n{\n" + NOISE_METHODS + """} rgk;
if (Actif < 0.5 || Force <= 0.0) return Couleur;
float3 pos = float3(Position.y, Position.z, -Position.x) * 0.01;
float3 n = normalize(float3(Normale.y, Normale.z, -Normale.x));
float vertical = 1.0 - smoothstep(0.2, 0.6, abs(n.y));
float along = dot(pos.xz, float2(-n.z, n.x)) / max(length(n.xz), 1e-3);
float streak = rgk.Noise(float2(along * 3.0, pos.y * 0.35)) * 0.6 + rgk.Noise(float2(along * 11.0, pos.y * 0.9 + 7.0)) * 0.4;
streak = smoothstep(0.45, 0.85, streak);
float soil = 0.5 + 0.5 * rgk.Noise(float2(pos.y * 1.7, along * 0.8 + 3.1));
return Couleur * (1.0 - Force * vertical * (0.75 * streak + 0.25 * soil));"""

SLAB_HLSL = "struct FRgSlab\n{\n" + NOISE_METHODS + """} rgs;
if (Actif < 0.5 || Teinte <= 0.0 || Cellules.x <= 0.5) return Couleur;
float2 cell = floor(UV * Cellules);
float h1 = rgs.Hash(cell + float2(3.1, 7.7));
float h2 = rgs.Hash(cell + float2(19.3, 1.9));
return Couleur * (1.0 + Teinte * (h1 - 0.5) * 2.0) * float3(1.0 + 0.35 * Teinte * (h2 - 0.5), 1.0, 1.0 - 0.5 * Teinte * (h2 - 0.5));"""

# Sol : altitude de la chaussée voisine (rg_wall_ground.py) en 16 bits R (fort) et V (faible), lue texel par texel puis interpolée ;
# SolFenetre = (X mini, Z mini, 1 / étendue X, 1 / étendue Z), SolAltitude = (altitude du code 0, plage). Fenêtre nulle : sans traces.
WALL_HLSL = "struct FRgWall\n{\n" + NOISE_METHODS + """    float Band(float x, float lo, float hi, float soft) { return smoothstep(lo - soft, lo + soft, x) * (1.0 - smoothstep(hi - soft, hi + soft, x)); }
    float Altitude(Texture2D T, int2 c, int2 size, float2 range)
    {
        float3 t = T.Load(int3(clamp(c, int2(0, 0), size - 1), 0)).rgb;
        return range.x + (floor(t.r * 255.0 + 0.5) * 256.0 + floor(t.g * 255.0 + 0.5)) / 65535.0 * range.y;
    }
} rgw;
float3 albedo = Couleur;
float rough = Rugosite;
if (Actif < 0.5) return float4(albedo, rough);
if (AlbedoMax > 0.0)
{
    float source = dot(albedo, float3(0.2126, 0.7152, 0.0722));
    if (source > 0.2) albedo *= (0.2 + (source - 0.2) * (AlbedoMax - 0.2) / 0.8) / source;
}
if (Joint <= 0.0) return float4(albedo, rough);
float3 pos = float3(Position.y, Position.z, -Position.x) * 0.01;
float3 face = cross(ddx(pos), ddy(pos));
face = dot(face, face) > 0.0 ? normalize(face) : normalize(float3(Normale.y, Normale.z, -Normale.x));
float vertical = 1.0 - smoothstep(0.3, 0.7, abs(face.y));
float along = abs(face.x) > abs(face.z) ? pos.z : pos.x;
float footprint = max(length(fwidth(pos)), 1e-4);
float closeUp = 1.0 - smoothstep(0.03, 0.12, footprint);
float cell = along / Joint;
float jointDist = abs(cell - floor(cell + 0.5)) * Joint;
float joint = (1.0 - smoothstep(0.008, 0.008 + footprint, jointDist)) * min(1.0, 0.016 / footprint);
albedo *= 1.0 + 0.14 * (rgw.Hash(float2(floor(cell), 3.7)) - 0.5);

bool grounded = SolFenetre.z > 0.0;
float h = 0.0;
if (grounded)
{
    uint width, height;
    Sol.GetDimensions(width, height);
    int2 size = int2(width, height);
    float2 t = (pos.xz - SolFenetre.xy) * SolFenetre.zw * float2(size) - 0.5;
    int2 i = int2(floor(t));
    float2 f = frac(t);
    float ground = lerp(lerp(rgw.Altitude(Sol, i, size, SolAltitude.xy), rgw.Altitude(Sol, i + int2(1, 0), size, SolAltitude.xy), f.x),
        lerp(rgw.Altitude(Sol, i + int2(0, 1), size, SolAltitude.xy), rgw.Altitude(Sol, i + int2(1, 1), size, SolAltitude.xy), f.x), f.y);
    h = pos.y - ground;
    grounded = h > -0.5 && h < 4.0;
}

float edge = 1.0 - smoothstep(0.01, 0.07, jointDist);
if (grounded) edge = max(edge, rgw.Band(h, Haut - 0.07, Haut + 0.03, 0.02));
float chipNoise = rgw.Noise(float2(along * 23.0, pos.y * 27.0)) * 0.65 + rgw.Noise(float2(along * 61.0 + 4.0, pos.y * 53.0)) * 0.35;
float chip = edge * smoothstep(0.58, 0.68, chipNoise) * closeUp * Usure;
albedo *= lerp(1.0, lerp(0.55, 1.25, smoothstep(0.68, 0.8, chipNoise)), chip);
rough = lerp(rough, 0.95, chip);
float drip = (1.0 - smoothstep(0.02, 0.2, jointDist)) * rgw.Noise(float2(along * 31.0, pos.y * 1.3));
albedo *= 1.0 - 0.35 * Usure * vertical * drip;
albedo *= 1.0 - 0.7 * joint;
if (!grounded) return float4(albedo, rough);

albedo *= 1.0 - 0.3 * Usure * vertical * (1.0 - smoothstep(0.0, 0.25, h));
float wavy = h + 0.12 * (rgw.Noise(float2(along * 0.45, 1.3)) - 0.5);
float blotch = smoothstep(0.52, 0.75, rgw.Noise(float2(along * 0.22, 9.0)));
float stripes = smoothstep(0.45, 0.8, rgw.Noise(float2(along * 0.9, wavy * 34.0)));
float tyre = rgw.Band(wavy, 0.2, 0.62, 0.06) * blotch * lerp(0.4, stripes, closeUp) * Usure * vertical;
albedo = lerp(albedo, float3(0.025, 0.025, 0.025), 0.85 * tyre);
rough = lerp(rough, 0.6, tyre);
float segment = floor(along / 7.0);
float pick = rgw.Hash(float2(segment, 17.0));
if (pick < 0.22)
{
    float u = frac(along / 7.0);
    float baseH = 0.3 + 0.35 * rgw.Hash(float2(segment, 5.0));
    float scrape = rgw.Band(h + 0.08 * (u - 0.5), baseH - 0.04, baseH + 0.04, 0.025) * rgw.Band(u, 0.2, 0.8, 0.18)
        * smoothstep(0.3, 0.7, rgw.Noise(float2(along * 2.5, h * 70.0)));
    float3 paint = pick < 0.07 ? float3(0.35, 0.02, 0.02) : (pick < 0.13 ? float3(0.02, 0.06, 0.3)
        : (pick < 0.18 ? float3(0.55, 0.35, 0.02) : float3(0.6, 0.6, 0.6)));
    albedo = lerp(albedo, paint, 0.8 * scrape * Usure * vertical * closeUp);
}
return float4(albedo, rough);"""

SOIL_METHODS = "struct FRgSoil\n{\n" + NOISE_METHODS + """    float Fbm(float2 p)
    {
        float s = 0.0;
        float a = 0.5;
        for (int k = 0; k < 4; k++)
        {
            s += a * Noise(p);
            p = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 2.03 + 17.1;
            a *= 0.5;
        }
        return s / 0.9375;
    }
    float Height(float2 p, float relief, float pebble)
    {
        return (Fbm(p * 1.1) - 0.5) * relief + (Noise(p * 7.0) - 0.5) * relief * 0.4 + (Noise(p * 38.0) - 0.5) * pebble;
    }
} rgs;
float2 p = float2(Position.y, -Position.x) * 0.01;
"""

# TintScale arrive déjà en facteur linéaire (publié par le cœur, plan 124) : aucune puissance ici.
SOIL_COLOR_HLSL = SOIL_METHODS + """if (Actif < 0.5) return float4(Couleur, Rugosite);
float3 col = Texture2DSample(Grain, GrainSampler, p * Tuile).rgb * Teinte * max(TintScale, 0.0) * (0.9 + 0.2 * rgs.Fbm(p * 0.35));
col *= 0.84 + 0.16 * saturate(rgs.Height(p, Relief, Cailloux) / max(Relief, 1e-3) * 1.2 + 0.5);
return float4(col, 0.96);"""

# Pente du relief et des grains, en perturbation de la normale monde Unreal (même convention que les ornières du maître).
SOIL_SLOPE_HLSL = SOIL_METHODS + """if (Actif < 0.5) return float3(0.0, 0.0, 0.0);
float fw = length(fwidth(p));
float e = max(0.004, fw);
float hx = rgs.Height(p + float2(e, 0.0), Relief, Cailloux) - rgs.Height(p - float2(e, 0.0), Relief, Cailloux);
float hz = rgs.Height(p + float2(0.0, e), Relief, Cailloux) - rgs.Height(p - float2(0.0, e), Relief, Cailloux);
float2 g = float2(-hx / (2.0 * e), -hz / (2.0 * e));
g += (float2(rgs.Noise(p * 260.0), rgs.Noise(p * 260.0 + 51.7)) - 0.5) * 0.9 * (1.0 - smoothstep(0.002, 0.009, fw));
return float3(-g.y, g.x, 0.0);"""

# Matrice de couleur publiée par le cœur (contrat-couleur.md), une ligne par entrée : c' = max(M x c, 0) ; relève la rugosité du matériau (avant sa texture).
ROAD_TONE_HLSL = """if (Actif < 0.5) return float4(Couleur, Rugosite);
float3 ton = max(float3(dot(L0, Couleur), dot(L1, Couleur), dot(L2, Couleur)), 0.0);
return float4(ton, max(Rugosite, Plancher));"""

# (nom, entrées (nom, type), corps (code, type de sortie, sorties (nom, canaux ou None))).
FUNCTIONS = (
    ("MF_RgStreaks", (("Couleur", "v3"), ("Position", "v3"), ("Normale", "v3"), ("Force", "s"), ("Actif", "s")),
     ((STREAKS_HLSL, FLOAT3, (("Couleur", None),)),)),
    ("MF_RgSlabTint", (("Couleur", "v3"), ("UV", "v2"), ("Cellules", "v2"), ("Teinte", "s"), ("Actif", "s")),
     ((SLAB_HLSL, FLOAT3, (("Couleur", None),)),)),
    ("MF_RgWallBlocks", (("Couleur", "v3"), ("Rugosite", "s"), ("Position", "v3"), ("Normale", "v3"), ("AlbedoMax", "s"), ("Joint", "s"),
                         ("Haut", "s"), ("Usure", "s"), ("Sol", "t"), ("SolFenetre", "v4"), ("SolAltitude", "v4"), ("Actif", "s")),
     ((WALL_HLSL, FLOAT4, (("Couleur", "rgb"), ("Rugosite", "a"))),)),
    ("MF_RgSoilDetail", (("Couleur", "v3"), ("Rugosite", "s"), ("Position", "v3"), ("Grain", "t"), ("Teinte", "v3"), ("Tuile", "s"),
                         ("Relief", "s"), ("Cailloux", "s"), ("TintScale", "s"), ("Actif", "s")),
     ((SOIL_COLOR_HLSL, FLOAT4, (("Couleur", "rgb"), ("Rugosite", "a"))), (SOIL_SLOPE_HLSL, FLOAT3, (("Pente", None),)))),
    ("MF_RgRoadTone", (("Couleur", "v3"), ("Rugosite", "s"), ("L0", "v3"), ("L1", "v3"), ("L2", "v3"), ("Plancher", "s"), ("Actif", "s")),
     ((ROAD_TONE_HLSL, FLOAT4, (("Couleur", "rgb"), ("Rugosite", "a"))),)),
)


def build_function(name, inputs, bodies):
    fn = rg.create_function(name)
    nodes = {}
    for i, (nom, kind) in enumerate(inputs):
        node = rg.add(fn, unreal.MaterialExpressionFunctionInput, -900, 150 * i)
        node.set_editor_property("input_name", nom)
        node.set_editor_property("input_type", rg.function_input_type(TYPES[kind]))
        node.set_editor_property("sort_priority", i)
        nodes[nom] = node
    sorties = 0
    for index, (code, output_type, outputs) in enumerate(bodies):
        # Seules les entrées citées par le code sont reliées à son nœud.
        used = [(nom, node, "") for nom, node in nodes.items() if nom in code]
        body = rg.custom(fn, code, output_type, used, x=-500, y=600 * index)
        for output_name, channels in outputs:
            source = body
            if channels:
                source = rg.add(fn, unreal.MaterialExpressionComponentMask, -300, 150 * sorties)
                for canal in "rgba":
                    source.set_editor_property(canal, canal in channels)
                rg.connect(body, "", source, "")
            output = rg.add(fn, unreal.MaterialExpressionFunctionOutput, -100, 150 * sorties)
            output.set_editor_property("output_name", output_name)
            output.set_editor_property("sort_priority", sorties)
            rg.connect(source, "", output, "")
            sorties += 1
    unreal.EditorAssetLibrary.save_loaded_asset(fn)
    rg.log(f"{name} ok")


def build_all():
    """À appeler avant les maîtres qui appellent ces fonctions (rg_ground_materials)."""
    for name, inputs, bodies in FUNCTIONS:
        build_function(name, inputs, bodies)
    absentes = [name for name, _, _ in FUNCTIONS if unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/{name}") is None]
    if absentes:
        rg.log("fonctions de calque erreur : introuvables " + ",".join(absentes))
    return not absentes
