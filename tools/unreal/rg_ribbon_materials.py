"""Rubans de chaussée (plan 71, prompt 07) : M_RgRibbon, portage de RoadRibbons.gdshader (client Godot) en décalque de maillage.

Un matériau pour les huit types (6 wallfoot et 7 wallbase : plan 94, UV2 = (graine, teinte), UV1.y = largeur ; q du mur = abscisse monde dominante, altitude) (paramètre RibbonKind posé à l'exécution par ARacingRibbons). Sommets : UV0 = (travers, long), UV1 = (longueur totale m,
largeur du maillage m), UV2 = (graine, largeur utile m), rouge de la couleur = opacité. Non portés : l'eau et le film d'humidité de la route sous le
ruban (UV2 de la route), la normale par pente en travers, le rapprochement le long du rayon de vue. Journal : lignes RG_MATERIAL.
"""
import unreal

import rg_materials as rg

MEL = unreal.MaterialEditingLibrary
NOM = "M_RgRibbon"
FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3
FLOAT4 = unreal.CustomMaterialOutputType.CMOT_FLOAT4

CORPS = """struct FRgRb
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
} rb;
float length_m = UV1.x;
float width_m = UV1.y;
float seed = UV2.x;
float useful = UV2.y;
float v_opacity = VC.r;
float a = UV0.x * 2.0 - 1.0;
float along = UV0.y * length_m;
float2 wxz = float2(P.y, -P.x) * 0.01;
float3 albedo = float3(0.1, 0.1, 0.1);
float roughness = 0.8;
float specular = 0.4;
float alpha = 0.0;
float metallic = 0.0;
int kind = (int)(Kind + 0.5);
if (kind == 0)
{
    float core = useful / max(width_m, 1e-4);
    float dist = abs(a);
    float n_edge = rb.Noise(float2(along * 9.0, seed)) * 0.6 + rb.Noise(float2(along * 31.0 + 7.0, seed * 1.7)) * 0.4;
    float chip = core * (1.4 + 3.2 * n_edge);
    float fine = rb.Noise(wxz * 140.0);
    float mastic = 1.0 - smoothstep(core * 0.8, core * 1.15, dist);
    float spall = (1.0 - smoothstep(core * 1.1, chip + 1e-4, dist)) * step(0.35, n_edge) * (0.55 + 0.45 * fine);
    albedo = lerp(float3(0.46, 0.45, 0.43), float3(0.075, 0.07, 0.065), mastic);
    roughness = lerp(0.92, 0.5, mastic);
    alpha = saturate(mastic * 0.95 + spall * 0.55) * v_opacity;
}
else if (kind == 1)
{
    float edge = min(min(along, length_m - along), (1.0 - abs(a)) * width_m * 0.5);
    float wobble = (rb.Noise(wxz * 7.0 + seed) - 0.5) * 0.05;
    float inside = smoothstep(0.0, 0.03, edge + wobble);
    float seam = (1.0 - smoothstep(0.0, 0.02, abs(edge + wobble - 0.03))) * 0.5;
    float grit = rb.Noise(wxz * 90.0) * 0.6 + rb.Noise(wxz * 250.0) * 0.4;
    albedo = float3(0.055, 0.056, 0.058) * (0.7 + 0.6 * grit);
    albedo = lerp(albedo, float3(0.02, 0.02, 0.02), seam);
    roughness = 0.82 - 0.1 * grit;
    alpha = inside * v_opacity;
}
else if (kind == 2)
{
    float2 q = float2(a, (UV0.y - 0.5) * 2.0);
    float r = length(q) + (rb.Noise(wxz * 6.0 + seed) - 0.5) * 0.45 + (rb.Noise(wxz * 25.0) - 0.5) * 0.12;
    float m = 1.0 - smoothstep(0.35, 0.95, r);
    albedo = float3(0.028, 0.025, 0.022);
    roughness = lerp(0.7, 0.3, m);
    specular = 0.55;
    alpha = m * 0.85 * v_opacity;
}
else if (kind == 4)
{
    float2 q = float2(a * width_m, (UV0.y * 2.0 - 1.0) * length_m) * 0.5;
    float grit = rb.Noise(wxz * 120.0);
    float rust = rb.Noise(wxz * 11.0 + seed);
    albedo = lerp(float3(0.07, 0.068, 0.066), float3(0.11, 0.075, 0.05), smoothstep(0.45, 0.85, rust)) * (0.75 + 0.5 * grit);
    metallic = 0.55;
    roughness = 0.5 + 0.25 * grit;
    float inside;
    if (length_m < width_m * 1.2)
    {
        float radius = width_m * 0.5;
        float r = length(q);
        inside = 1.0 - smoothstep(radius - 0.012, radius, r);
        float groove = 1.0 - smoothstep(0.004, 0.011, abs(r - radius * 0.8));
        float2 cell = abs(frac(q * 14.0 + 0.5) - 0.5);
        float studs = step(r, radius * 0.72) * smoothstep(0.14, 0.24, min(cell.x, cell.y));
        albedo *= lerp(1.0, 1.45, studs);
        albedo = lerp(albedo, float3(0.012, 0.012, 0.012), groove);
    }
    else
    {
        float2 edge = float2(width_m, length_m) * 0.5 - abs(q);
        inside = smoothstep(0.0, 0.01, min(edge.x, edge.y));
        float frame = 1.0 - smoothstep(0.035, 0.045, min(edge.x, edge.y));
        float slot = smoothstep(0.17, 0.24, abs(frac(q.y / 0.075) - 0.5)) * (1.0 - frame);
        albedo = lerp(albedo * 1.2, float3(0.004, 0.004, 0.004), slot);
        metallic *= 1.0 - slot;
        roughness = lerp(roughness, 0.95, slot);
        specular = lerp(specular, 0.05, slot);
    }
    alpha = inside * v_opacity;
}
else if (kind == 5)
{
    float edge = min(min(along, length_m - along), (1.0 - abs(a)) * width_m * 0.5);
    float wobble = (rb.Noise(wxz * 23.0 + seed) - 0.5) * 0.04;
    float wear = rb.Noise(wxz * 2.3 + seed) * 0.6 + rb.Noise(wxz * 9.0) * 0.4;
    float grain = rb.Noise(wxz * 110.0);
    float cover = smoothstep(0.18, 0.62, wear + (grain - 0.5) * 0.55);
    albedo = float3(0.55, 0.54, 0.5) * (0.8 + 0.3 * rb.Noise(wxz * 4.0));
    roughness = 0.65 + 0.2 * grain;
    alpha = smoothstep(0.0, 0.015, edge + wobble) * cover * v_opacity;
}
else if (kind == 6)
{
    float u = UV0.x;
    float W = max(width_m, 1e-4);
    float tone = UV2.y;
    float grain = rb.Noise(wxz * 90.0) * 0.6 + rb.Noise(wxz * 240.0) * 0.4;
    float patch = rb.Noise(wxz * 1.3) * 0.6 + rb.Noise(wxz * 4.5) * 0.4;
    float bord = 0.35 + 0.65 * patch;
    float tapis = 1.0 - smoothstep(0.35 * bord, bord, u);
    float lisere = 1.0 - smoothstep(0.0, 0.04 / W, u);
    albedo = lerp(float3(0.045, 0.043, 0.040), float3(0.170, 0.125, 0.075), tone) * (0.7 + 0.6 * grain);
    albedo = lerp(albedo, albedo * 0.35, lisere);
    roughness = 0.92;
    specular = 0.25;
    alpha = max(0.85 * lisere, 0.75 * tapis * (0.55 + 0.45 * grain)) * v_opacity;
}
else if (kind == 7)
{
    float u = UV0.x;
    float tone = UV2.y;
    float2 q = float2(abs(P.x) > abs(P.y) ? P.x : P.y, P.z) * 0.01;
    float haut = 0.25 + 0.75 * (0.7 * rb.Noise(float2(q.x * 1.7, 0.0)) + 0.3 * rb.Noise(float2(q.x * 9.0, 0.0)));
    float voile = 1.0 - smoothstep(0.15 * haut, haut, u);
    float eclab = step(0.78, rb.Noise(float2(q.x * 38.0, q.y * 45.0))) * (1.0 - u);
    albedo = lerp(float3(0.050, 0.047, 0.043), float3(0.150, 0.112, 0.070), tone);
    albedo *= (u < 0.12) ? 0.5 : 1.0;
    roughness = 0.9;
    alpha = saturate(0.70 * voile + 0.35 * eclab) * v_opacity;
}
else
{
    albedo = float3(0.02, 0.02, 0.02);
    roughness = 0.6;
    float streak = 0.55 + 0.45 * rb.Noise(float2(along * 1.3, seed)) + 0.25 * (rb.Noise(wxz * 60.0) - 0.5);
    float ends = smoothstep(0.0, 3.0, along) * smoothstep(0.0, 3.0, length_m - along);
    alpha = (1.0 - smoothstep(0.55, 1.0, abs(a))) * v_opacity * saturate(streak) * ends;
}
alpha *= 1.0 - smoothstep(Fade.x, Fade.y, length(Cam - P) * 0.01);
"""


def coordonnees(m, index, y):
    node = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1200, y)
    node.set_editor_property("coordinate_index", index)
    return node


def masque(m, source, canaux, y):
    node = rg.add(m, unreal.MaterialExpressionComponentMask, 0, y)
    for canal in "rgba":
        node.set_editor_property(canal, canal in canaux)
    rg.connect(source, "", node, "")
    return node


def build():
    m = rg.create_material(NOM, unreal.MaterialDomain.MD_DEFERRED_DECAL)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("two_sided", True)
    kind = rg.add(m, unreal.MaterialExpressionScalarParameter, -1200, 400)
    kind.set_editor_property("parameter_name", "RibbonKind")
    kind.set_editor_property("default_value", 0.0)
    fade = rg.add(m, unreal.MaterialExpressionVectorParameter, -1200, 500)
    fade.set_editor_property("parameter_name", "RibbonFade")
    fade.set_editor_property("default_value", unreal.LinearColor(120, 150, 0, 0))
    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -1200, 600)
    camera = rg.add(m, unreal.MaterialExpressionCameraPositionWS, -1200, 700)
    couleur = rg.add(m, unreal.MaterialExpressionVertexColor, -1200, 800)
    entrees = [("UV0", coordonnees(m, 0, 0), ""), ("UV1", coordonnees(m, 1, 100), ""), ("UV2", coordonnees(m, 2, 200), ""),
               ("VC", couleur, ""), ("P", position, ""), ("Cam", camera, ""), ("Kind", kind, ""), ("Fade", fade, "")]
    color = rg.custom(m, CORPS + "return float4(albedo, alpha);", FLOAT4, entrees, x=-600, y=0)
    surface = rg.custom(m, CORPS + "return float3(roughness, metallic, 2.0 * specular * specular);", FLOAT3, entrees, x=-600, y=500)
    rg.connect_property(masque(m, color, "rgb", -100), "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(masque(m, color, "a", 100), "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(masque(m, surface, "r", 300), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(masque(m, surface, "g", 500), "", unreal.MaterialProperty.MP_METALLIC)
    rg.connect_property(masque(m, surface, "b", 700), "", unreal.MaterialProperty.MP_SPECULAR)
    return rg.finish(m)


def verify():
    m = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/{NOM}")
    if m is None:
        rg.log(f"{NOM} erreur : introuvable au rechargement")
        return False
    noms = {str(n) for lst in (MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)) for n in lst}
    manquants = [n for n in ("RibbonKind", "RibbonFade") if n not in noms]
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{NOM} instructions={instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants and instructions > 0


def build_all():
    return build() and verify()
