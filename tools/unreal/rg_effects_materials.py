"""Matériaux de l'eau, des drapeaux au vent et des jets d'eau (plan 80). build_all est appelé par build_materials.py, après
les particules (SM_RgQuad) et la fonction de sol. Journal : lignes RG_MATERIAL.

M_RgWater : le client Godot. M_RgFlag : shader du client Godot, sur le repère du drapeau posé à l'import (rg_look_effects.py).
M_RgFountain : gouttes et brume du client Godot en particules sans état bouclées. Position monde Unreal (cm) vers Godot (m) :
(Y, Z, -X) / 100.
"""
import unreal

import rg_constants
import rg_ground_materials as maitres
import rg_materials as rg
import rg_particles as particles

FLOAT1 = unreal.CustomMaterialOutputType.CMOT_FLOAT1
FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3
FLOAT4 = unreal.CustomMaterialOutputType.CMOT_FLOAT4

# --- Eau -------------------------------------------------------------------------------------------------------------

# Bruit à gradient et vagues du client Godot ; laisse n (normale monde Unreal), lost, footprint et p (plan Godot, m).
WAVES_HLSL = """struct FRgWater
{
    float Hash(float2 p)
    {
        float3 q = frac(p.xyx * 0.1031);
        q += dot(q, q.yzx + 33.33);
        return frac((q.x + q.y) * q.z);
    }
    float3 NoiseGradient(float2 p)
    {
        float2 i = floor(p);
        float2 f = frac(p);
        float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
        float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
        float a = Hash(i);
        float b = Hash(i + float2(1.0, 0.0));
        float c = Hash(i + float2(0.0, 1.0));
        float d = Hash(i + float2(1.0, 1.0));
        float k = a - b - c + d;
        return float3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y, du * (float2(b - a, c - a) + k * u.yx));
    }
} rgw;
float2 p = float2(Position.y, -Position.x) * 0.01;
float footprint = max(length(fwidth(p)), 1e-4);
float2 slope = float2(0.0, 0.0);
float lost = 0.0;
float lengthM = WaveLength;
float angle = 0.6;
for (int i = 0; i < 4; i++)
{
    float2 direction = float2(cos(angle), sin(angle));
    float visible = 1.0 - smoothstep(0.15, 0.55, footprint / lengthM);
    if (visible > 0.0)
    {
        float2 q = (p - direction * Time * WaveSpeed * 0.6 * sqrt(lengthM)) / lengthM;
        float2 local = float2(dot(q, direction), dot(q, float2(-direction.y, direction.x)) * 0.55);
        float2 g = rgw.NoiseGradient(local + float(i) * 17.3).yz;
        slope += (direction * g.x + float2(-direction.y, direction.x) * g.y * 0.55) * WaveSlope * visible;
    }
    lost += (1.0 - visible) * 0.25;
    lengthM *= 0.43;
    angle += 2.1;
}
float3 n = normalize(Normal + float3(slope.y, -slope.x, 0.0));
"""

WATER_COLOR_HLSL = WAVES_HLSL + """float patches = rgw.NoiseGradient(p / PatchSize).x * 0.65 + rgw.NoiseGradient(p / (PatchSize * 0.23) + 5.1).x * 0.35;
float facing = saturate(dot(n, View));
float3 color = lerp(Deep, Shallow, smoothstep(0.25, 0.8, patches) * (0.35 + 0.65 * facing));
float froth = 0.0;
if (Foam > 0.0)
{
    float cells = rgw.NoiseGradient(p * 3.1 + float2(Time * 1.7, -Time * 1.3)).x * rgw.NoiseGradient(p * 5.7 - float2(Time * 2.3, Time * 0.9)).x;
    froth = smoothstep(0.28, 0.6, cells) * Foam * (1.0 - smoothstep(0.1, 0.4, footprint));
    color = lerp(color, float3(0.72, 0.78, 0.8), froth);
}
return float4(color, lerp(Roughness + lost * 0.2, 0.7, froth));"""


def build_water():
    m = rg.create_material("M_RgWater", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("used_with_nanite", True)
    m.set_editor_property("tangent_space_normal", False)
    position = maitres.world_position(m, 0)
    normal_ws = rg.add(m, unreal.MaterialExpressionVertexNormalWS, -1700, 100)
    time = rg.add(m, unreal.MaterialExpressionTime, -1700, 200)
    waves = [("Position", position, ""), ("Normal", normal_ws, ""), ("Time", time, ""),
             ("WaveLength", maitres.scalar(m, "WaveLength", 7.0, 300), ""), ("WaveSlope", maitres.scalar(m, "WaveSlope", 0.16, 400), ""),
             ("WaveSpeed", maitres.scalar(m, "WaveSpeed", 1.0, 500), "")]
    color = rg.custom(m, WATER_COLOR_HLSL, FLOAT4, waves + [
        ("View", rg.add(m, unreal.MaterialExpressionCameraVectorWS, -1700, 600), ""),
        ("Deep", maitres.vector3(m, "DeepColor", (0.0035, 0.022, 0.036, 1), 700), ""),
        ("Shallow", maitres.vector3(m, "ShallowColor", (0.01, 0.08, 0.089, 1), 800), ""),
        ("PatchSize", maitres.scalar(m, "PatchSize", 45.0, 900), ""), ("Roughness", maitres.scalar(m, "Roughness", 0.05, 1000), ""),
        ("Foam", maitres.scalar(m, "Foam", 0.0, 1100), "")], x=-700, y=0)
    normal = rg.custom(m, WAVES_HLSL + "return n;", FLOAT3, waves, x=-700, y=600)
    rg.connect_property(maitres_mask(m, color, "rgb", 0), "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(maitres_mask(m, color, "a", 200), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(maitres.constant(m, 0.25, 400), "", unreal.MaterialProperty.MP_SPECULAR)   # F0 = 0,02, celui de l'eau
    rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)
    return rg.finish(m) and maitres_check(m, ("DeepColor", "ShallowColor", "WaveLength", "WaveSlope", "WaveSpeed", "PatchSize", "Roughness", "Foam"))


def maitres_mask(m, source, channels, y):
    node = rg.add(m, unreal.MaterialExpressionComponentMask, -200, y)
    for channel in "rgba":
        node.set_editor_property(channel, channel in channels)
    rg.connect(source, "", node, "")
    return node


def maitres_check(m, expected):
    mel = unreal.MaterialEditingLibrary
    names = {str(n) for lst in (mel.get_texture_parameter_names(m), mel.get_vector_parameter_names(m), mel.get_scalar_parameter_names(m)) for n in lst}
    missing = [n for n in expected if n not in names]
    instructions = mel.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{m.get_name()} instructions={instructions} manquants={','.join(missing) or 'aucun'}")
    return not missing and instructions > 0


# --- Drapeaux --------------------------------------------------------------------------------------------------------

# Client Godot : ondes données pour un drapeau de 1,5 m, à l'échelle de sa longueur. Origin, Axis et Side (normale du tissu
# au repos) en repère monde Unreal, Length en cm ; x le long du tissu et y au-dessus de son bas, en mètres.
FLAG_HLSL = f"""float3 rel = (Position - Origin) * 0.01;
float len = max(Length * 0.01, 0.05);
float x = dot(rel, Axis);
float y = rel.z;
float size = len / {rg_constants.host_constant("RG_FLAG_WAVE_REFERENCE_LENGTH_METERS")};
float k = saturate(x / len);
float seed = Origin.y * 0.0073 - Origin.x * 0.0137;
float blow = saturate(WindU / {rg_constants.host_constant("RG_FLAG_WAVE_FULL_WIND_MPS")});
float g1 = sin(Time * 0.7 + seed);
float g2 = sin(Time * {rg_constants.host_constant("RG_FLAG_WAVE_GUST_SPEED")} + seed * 3.1);
float gust = (0.75 + 0.15 * g1 + 0.1 * g2) * lerp({rg_constants.host_constant("RG_FLAG_WAVE_CALM_SHARE")}, 1.0, blow);
float w1 = 6.2832 / ({rg_constants.host_constant("RG_FLAG_WAVE_FLAP_WAVELENGTH_METERS")} * size);
float w2 = 6.2832 / ({rg_constants.host_constant("RG_FLAG_WAVE_RIPPLE_WAVELENGTH_METERS")} * size);
float p1 = x * w1 - Time * Frequency + seed + 1.6 * g2;
float s1 = sin(p1);
float c1 = cos(p1);
float p2 = x * w2 - Time * {rg_constants.host_constant("RG_FLAG_WAVE_RIPPLE_SPEED")} + y / size * 1.3 + seed * 2.3 + 1.7 * s1 + 2.0 * g1;
float s2 = sin(p2);
float c2 = cos(p2);
float a1 = Amplitude * size * gust;
float a2 = {rg_constants.host_constant("RG_FLAG_WAVE_RIPPLE_METERS")} * size * gust;
float whip = 0.4 + 0.9 * k;
float z = a1 * s1 + a2 * whip * s2;
"""

# Tombé sans vent, nul au-delà de 6 m ; le tissu raccourcit d'autant.
FLAG_OFFSET_HLSL = FLAG_HLSL + f"""float droop = {rg_constants.host_constant("RG_FLAG_WAVE_CALM_DROOP")} * (1.0 - blow) * saturate(2.0 - len / 3.0);
float lift = (0.25 * a1 * (cos({rg_constants.host_constant("RG_FLAG_WAVE_LIFT_PHASE_RAD")}) * s1 + sin({rg_constants.host_constant("RG_FLAG_WAVE_LIFT_PHASE_RAD")}) * c1) - 0.04 * size * k - droop * len * k) * k;
float shrink = 0.67 * droop * droop * len * k * k * k;
return (Side * (z * k) - Axis * shrink + float3(0.0, 0.0, lift)) * 100.0;"""

FLAG_NORMAL_HLSL = FLAG_HLSL + """float dzdx = (z + a2 * 0.9 * k * s2) / len + k * (a1 * w1 * c1 + a2 * whip * (w2 + 1.7 * w1 * c1) * c2);
float dzdy = k * a2 * whip * 1.3 / size * c2;
float3 n = normalize(Side - Axis * dzdx - float3(0.0, 0.0, dzdy));
return dot(n, View) < 0.0 ? -n : n;"""


def local_direction(m, vector, y):
    """Direction locale de l'instance dans le monde (Unreal : x et y du maillage importé)."""
    constant = rg.add(m, unreal.MaterialExpressionConstant3Vector, -1900, y)
    constant.set_editor_property("constant", unreal.LinearColor(vector[0], vector[1], vector[2], 0))
    node = rg.add(m, unreal.MaterialExpressionTransform, -1700, y)
    node.set_editor_property("transform_source_type", unreal.MaterialVectorCoordTransformSource.TRANSFORMSOURCE_LOCAL)
    node.set_editor_property("transform_type", unreal.MaterialVectorCoordTransform.TRANSFORM_WORLD)
    rg.connect(constant, "", node, "")
    return node


def build_flag():
    m = rg.create_material("M_RgFlag", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_MASKED)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("tangent_space_normal", False)
    m.set_editor_property("opacity_mask_clip_value", 0.5)
    unused = []
    _, base, color = maitres.imported_inputs(m, unused)
    position = maitres.world_position(m, 200)
    # FlagLocal = 1 : drapeau du bord de piste (instance d'un maillage partagé), repère pris sur l'instance (pied, axe x et axe y locaux dans le
    # monde) au lieu des paramètres posés à l'import d'un drapeau de circuit.
    local = maitres.scalar(m, "FlagLocal", 0.0, 1200)
    frame = rg.custom(m, "return lerp(Imported, Instance, Local);", FLOAT3,
                      [("Imported", maitres.vector3(m, "FlagOrigin", (0, 0, 0, 0), 300), ""), ("Instance", rg.add(m, unreal.MaterialExpressionObjectPositionWS, -1700, 1300), ""),
                       ("Local", local, "")], x=-1000, y=300)
    axis = rg.custom(m, "return normalize(lerp(Imported, Instance, Local));", FLOAT3,
                     [("Imported", maitres.vector3(m, "FlagAxis", (1, 0, 0, 0), 400), ""), ("Instance", local_direction(m, (1, 0, 0), 1400), ""),
                      ("Local", local, "")], x=-1000, y=400)
    side = rg.custom(m, "return normalize(lerp(Imported, Instance, Local));", FLOAT3,
                     [("Imported", maitres.vector3(m, "FlagSide", (0, 1, 0, 0), 500), ""), ("Instance", local_direction(m, (0, 1, 0), 1500), ""),
                      ("Local", local, "")], x=-1000, y=500)
    waves = [("Position", position, ""), ("Origin", frame, ""), ("Axis", axis, ""), ("Side", side, ""),
             ("Length", maitres.scalar(m, "FlagLength", 150.0, 600), ""),
             ("Amplitude", maitres.scalar(m, "FlagAmplitude", rg_constants.host_constant("RG_FLAG_WAVE_FLAP_METERS"), 700), ""),
             ("Frequency", maitres.scalar(m, "FlagFrequency", rg_constants.host_constant("RG_FLAG_WAVE_FLAP_SPEED"), 800), ""),
             ("Time", rg.add(m, unreal.MaterialExpressionTime, -1700, 900), ""),
             ("WindU", maitres.wind_param(m, "WindU", 1600), "")]
    offset = rg.custom(m, FLAG_OFFSET_HLSL, FLOAT3, waves, x=-700, y=300)
    normal = rg.custom(m, FLAG_NORMAL_HLSL, FLOAT3, waves + [("View", rg.add(m, unreal.MaterialExpressionCameraVectorWS, -1700, 1000), "")], x=-700, y=700)
    opacity = rg.custom(m, "return lerp(1.0, A, UseAlpha);", FLOAT1,
                        [("A", base, "A"), ("UseAlpha", maitres.scalar(m, "UseAlpha", 0.0, 1100), "")], x=-300, y=-900)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(opacity, "", unreal.MaterialProperty.MP_OPACITY_MASK)
    rg.connect_property(maitres.constant(m, 0.8, 100), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)
    rg.connect_property(offset, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m) and maitres_check(m, ("BaseColorTexture", "BaseColor", "UvScaleOffset", "UseAlpha", "FlagOrigin", "FlagAxis", "FlagSide",
                                              "FlagLength", "FlagAmplitude", "FlagFrequency", "FlagLocal"))


# --- Personnages de bord de piste ----------------------------------------------------------------------------------------

# Client Godot : k = (hauteur / PersonSwayHeightMeters)^2, décalage = amplitude x k x sin(t x vitesse + id x phase) sur x puis, déphasé,
# sur z (0,5 x amplitude), en mètres Godot ; Unreal (x, y) = (-z, x) Godot, cm, mis à l'échelle de l'instance comme le sommet local de Godot.
# L'identifiant d'instance Godot devient l'aléa par instance (PerInstanceRandom, 0-1) étalé sur 256 pas de phase.
PERSON_HLSL = f"""float scale = max(Scale, 1e-3);
float h = max(P.z - Foot.z, 0.0) / scale * 0.01;
float k = saturate(h / {rg_constants.host_constant("RG_PERSON_SWAY_HEIGHT_METERS")});
k *= k;
float phase = Time * Speed + floor(Random * 256.0) * {rg_constants.host_constant("RG_PERSON_SWAY_PHASE_PER_INSTANCE")};
float dx = sin(phase) * Amplitude * k;
float dz = sin(phase * 0.7 + 1.3) * Amplitude * 0.5 * k;
return float3(-dz, dx, 0.0) * scale * 100.0;"""


def build_person_sway():
    m = rg.create_material("M_RgPersonSway", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("tangent_space_normal", True)
    unused = []
    _, _, color = maitres.imported_inputs(m, unused)
    position = maitres.world_position(m, 200)
    # Échelle de l'instance : longueur de l'axe Z local transformé dans le monde (comme le vent des arbres).
    axis = rg.add(m, unreal.MaterialExpressionConstant3Vector, -1300, 900)
    axis.set_editor_property("constant", unreal.LinearColor(0, 0, 1, 0))
    scaled = rg.add(m, unreal.MaterialExpressionTransform, -1100, 900)
    scaled.set_editor_property("transform_source_type", unreal.MaterialVectorCoordTransformSource.TRANSFORMSOURCE_LOCAL)
    scaled.set_editor_property("transform_type", unreal.MaterialVectorCoordTransform.TRANSFORM_WORLD)
    rg.connect(axis, "", scaled, "")
    scale = rg.add(m, unreal.MaterialExpressionLength, -900, 900)
    rg.connect(scaled, "", scale, "")
    inputs = [("P", position, ""), ("Foot", rg.add(m, unreal.MaterialExpressionObjectPositionWS, -1700, 300), ""), ("Scale", scale, ""),
              ("Random", rg.add(m, unreal.MaterialExpressionPerInstanceRandom, -1700, 400), ""),
              ("Time", rg.add(m, unreal.MaterialExpressionTime, -1700, 500), ""),
              ("Speed", maitres.scalar(m, "SwaySpeed", rg_constants.host_constant("RG_PERSON_SWAY_SPEED"), 600), ""),
              ("Amplitude", maitres.scalar(m, "SwayAmplitude", rg_constants.host_constant("RG_PERSON_SWAY_AMPLITUDE_METERS"), 700), "")]
    offset = rg.custom(m, PERSON_HLSL, FLOAT3, inputs, x=-650, y=500)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(maitres.constant(m, 0.8, 100), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(offset, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m) and maitres_check(m, ("BaseColorTexture", "BaseColor", "UvScaleOffset", "SwaySpeed", "SwayAmplitude"))


# --- Jets d'eau ------------------------------------------------------------------------------------------------------

def build_fountain():
    """Gouttes et brume bouclées. Données d'instance : origine (0-2, cm), vitesse (3-5, cm/s), phase 0-1 (6), durée (7, s),
    taille (8, cm), opacité (9), pesanteur verticale (10, cm/s²). Dessiné dès le préréglage Moyen, comme sous Godot."""
    m = particles.lit_puff_material("M_RgFountain")
    data = [particles.instance_data(m, k, 100 * k) for k in range(11)]
    quality = rg.add(m, unreal.MaterialExpressionCollectionParameter, -1400, 1200)
    quality.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWeather"))
    quality.set_editor_property("parameter_name", "RenderQuality")
    position = maitres.world_position(m, 1300)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1400, 1400)
    time = rg.add(m, unreal.MaterialExpressionTime, -1400, 1500)
    names = ("Ox", "Oy", "Oz", "Vx", "Vy", "Vz", "Phase", "Life", "Size")
    offset = rg.custom(m, """float3 origin = float3(Ox, Oy, Oz);
if (Quality < 0.5) return origin - PositionCm;
float age = frac(Time / max(Life, 1e-3) + Phase) * Life;
float3 p = origin + float3(Vx, Vy, Vz) * age + float3(0.0, 0.0, 0.5 * Gravity * age * age);
p += ResolvedView.ViewRight * ((UV.x - 0.5) * Size) + ResolvedView.ViewUp * ((0.5 - UV.y) * Size);
return p - PositionCm;""", FLOAT3, [(n, d, "") for n, d in zip(names, data)] + [
        ("Gravity", data[10], ""), ("Quality", quality, ""), ("PositionCm", position, ""), ("UV", uv, ""), ("Time", time, "")], x=-700, y=300)
    relative = rg.custom(m, "return frac(Time / max(Life, 1e-3) + Phase);", FLOAT1,
                         [("Time", time, ""), ("Life", data[7], ""), ("Phase", data[6], "")], x=-900, y=800)
    # Point doux (SoftDot) et fondu à la naissance et à la mort (ColorRamp de Spray).
    opacity = rg.custom(m, """float r = saturate(length(UV * 2.0 - 1.0));
float dotAlpha = r < 0.45 ? lerp(1.0, 0.7, r / 0.45) : lerp(0.7, 0.0, (r - 0.45) / 0.55);
float ramp = smoothstep(0.0, 0.12, Age) * (1.0 - smoothstep(0.75, 1.0, Age));
return Alpha * dotAlpha * ramp * step(0.5, Quality);""", FLOAT1,
                        [("UV", uv, ""), ("Age", particles.interpolated(m, relative, 800), ""),
                         ("Alpha", particles.interpolated(m, data[9], 900), ""), ("Quality", quality, "")], x=-400, y=100)
    # Un peu d'éclat propre : pas de gouttes noires à contre-jour (Backlight de SprayMaterial).
    exposure = rg.add(m, unreal.MaterialExpressionEyeAdaptation, -800, -500)
    glow = rg.custom(m, "return float3(0.07, 0.08, 0.09) / max(Exposure, 1e-8);", FLOAT3, [("Exposure", exposure, "")], x=-500, y=-500)
    rg.connect_property(glow, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    rg.connect_property(particles.depth_fade(m, opacity, 30.0, 100), "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(offset, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m)


# --- Air chaud des échappements (plan 85, prompt 07) -------------------------------------------------------------------

# Bruit de valeur animé (ExhaustHaze, Godot) : fréquence 18 par mètre, montée 1,2 m/s ; la normale de pixel perturbée par ce bruit fait réfracter
# le fond (refraction_method = RM_PIXEL_NORMAL_OFFSET), fondue sur les bords du quad (lissage 0,15). Position monde en cm.
HAZE_HLSL = """struct FRgHaze
{
    float Hash(float3 p)
    {
        p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
        p *= 17.0;
        return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
    }
    float Noise(float3 p)
    {
        float3 i = floor(p);
        float3 f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
    }
} rgh;
float3 p = Position * 0.01 * Frequency - float3(0.0, 0.0, Rise * Frequency * Time);
float2 n = float2(rgh.Noise(p), rgh.Noise(p + float3(37.1, 11.7, 5.3))) * 2.0 - 1.0;
float2 e = min(UV, 1.0 - UV);
float fade = smoothstep(0.0, 0.15, e.x) * smoothstep(0.0, 0.15, e.y);
return normalize(float3(n * Strength * fade, 1.0));"""


def build_exhaust_haze():
    m = rg.create_material("M_RgExhaustHaze", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("refraction_method", unreal.RefractionMode.RM_PIXEL_NORMAL_OFFSET)
    position = maitres.world_position(m, 0)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1700, 300)
    time = rg.add(m, unreal.MaterialExpressionTime, -1700, 400)
    normal = rg.custom(m, HAZE_HLSL, FLOAT3,
                       [("Position", position, ""), ("UV", uv, ""), ("Time", time, ""), ("Strength", maitres.scalar(m, "Strength", 0.0, 500), ""),
                        ("Frequency", maitres.constant(m, 18.0, 600), ""), ("Rise", maitres.constant(m, 1.2, 700), "")], x=-700, y=300)
    rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)
    rg.connect_property(maitres.constant(m, 1.04, 800), "", unreal.MaterialProperty.MP_REFRACTION)
    rg.connect_property(maitres.constant(m, 0.0, 900), "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(maitres.constant(m, 0.001, 1000), "", unreal.MaterialProperty.MP_OPACITY)
    return rg.finish(m) and maitres_check(m, ("Strength",))


def build_all():
    ok = build_water()
    ok = build_flag() and ok
    ok = build_person_sway() and ok
    ok = build_fountain() and ok
    return build_exhaust_haze() and ok
