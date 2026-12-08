"""Ciel de nuit Unreal (plan 89, prompt 10) : texture des étoiles (content/sky/stars_equatorial.exr), albédo lunaire (moon_albedo.png)
et matériau M_RgNightSky du dôme (RacingEnvironment.cpp). Appelé par build_materials.py. Journal : lignes RG_MATERIAL nuit.

M_RgNightSky : opaque (un matériau ciel doit l'être), sans éclairage, fond noir ; étoiles et lune s'additionnent dans l'émissif, deux faces, marqué ciel. Dôme centré sur la caméra : direction = position monde - origine de l'objet.
Étoiles : carte équatoriale lue par la rotation céleste (colonnes CelX/Y/Z, repère Unreal) ; lune : disque de 0,52 degré éclairé par SunDir
(phase), albédo / 0,12, lumière cendrée 0,002. Les facteurs StarScale et MoonScale (compensation d'exposition comprise) viennent de C++.
Mêmes formules que SkyShader.gdshader (Godot) ; la lune est orientée par le zénith, le sens droit/haut suit la main gauche d'Unreal.
"""
import os

import unreal

import rg_materials as rg

DESTINATION = "/Game/Generated/Sky"
SOURCES = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "content", "sky"))
ETOILES = ("stars_equatorial.exr", "T_RgStars", True)
LUNE = ("moon_albedo.png", "T_RgMoon", False)

HLSL = """float3 d = normalize(Dir);
float3 result = float3(0, 0, 0);
if (StarScale > 0.0)
{
    float3 eq = float3(dot(CelX, d), dot(CelY, d), dot(CelZ, d));
    float2 uv = float2(frac(1.0 - atan2(eq.y, eq.x) / 6.2831853), 0.5 - asin(clamp(eq.z, -1.0, 1.0)) / 3.14159265);
    result += Texture2DSampleLevel(StarsTex, StarsTexSampler, uv, 0).rgb * StarScale * smoothstep(-0.02, 0.02, d.z);
}
if (MoonScale > 0.0 && dot(d, MoonDir) > 0.99)
{
    float3 m = normalize(MoonDir);
    float3 up = float3(0, 0, 1) - m * m.z;
    up = dot(up, up) > 1e-6 ? normalize(up) : float3(1, 0, 0);
    float3 right = cross(up, m);
    float2 p = float2(dot(d, right), dot(d, up)) / 0.00454;
    float r = length(p);
    if (r < 1.0)
    {
        float nz = sqrt(1.0 - r * r);
        float3 n = right * p.x + up * p.y - m * nz;
        float lit = smoothstep(-0.03, 0.1, dot(n, normalize(SunDir)));
        float2 uv = float2(0.5 + atan2(p.x, nz) / 6.2831853, 0.5 - asin(clamp(p.y, -1.0, 1.0)) / 3.14159265);
        float3 albedo = Texture2DSampleLevel(MoonTex, MoonTexSampler, uv, 0).rgb / 0.12;
        float edge = 1.0 - smoothstep(0.93, 1.0, r);
        result += albedo * MoonColor * (lit + 0.002) * edge * MoonScale;
    }
}
return result;"""


def importer(source, asset, hdr):
    chemin = os.path.join(SOURCES, source)
    if not os.path.exists(chemin):
        rg.log(f"nuit erreur : {chemin} absent")
        return False
    task = unreal.AssetImportTask()
    task.set_editor_property("filename", chemin)
    task.set_editor_property("destination_path", DESTINATION)
    task.set_editor_property("destination_name", asset)
    task.set_editor_property("automated", True)
    task.set_editor_property("replace_existing", True)
    task.set_editor_property("save", False)
    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    texture = unreal.EditorAssetLibrary.load_asset(f"{DESTINATION}/{asset}")
    if not isinstance(texture, unreal.Texture2D):
        rg.log(f"nuit erreur : import de {asset} impossible")
        return False
    # Sans mips : lecture au niveau 0 comme Godot (une étoile = un texel). Étoiles en HDR linéaire, albédo en sRGB.
    texture.set_editor_property("mip_gen_settings", unreal.TextureMipGenSettings.TMGS_NO_MIPMAPS)
    texture.set_editor_property("filter", unreal.TextureFilter.TF_BILINEAR)
    texture.set_editor_property("never_stream", True)
    if hdr:
        texture.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_HDR)
        texture.set_editor_property("srgb", False)
    else:
        texture.set_editor_property("srgb", True)
    unreal.EditorAssetLibrary.save_loaded_asset(texture)
    rg.log(f"nuit texture {asset} ok")
    return True


def build_material():
    m = rg.create_material("M_RgNightSky", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_OPAQUE)
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("is_sky", True)
    stars = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -900, -300)
    stars.set_editor_property("parameter_name", "StarsTex")
    stars.set_editor_property("texture", unreal.load_asset(f"{DESTINATION}/T_RgStars"))
    moon = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -900, -100)
    moon.set_editor_property("parameter_name", "MoonTex")
    moon.set_editor_property("texture", unreal.load_asset(f"{DESTINATION}/T_RgMoon"))
    entrees = [("StarsTex", stars, ""), ("MoonTex", moon, "")]
    for nom, y, defaut in (("CelX", 0, (1, 0, 0)), ("CelY", 150, (0, 1, 0)), ("CelZ", 300, (0, 0, 1)), ("MoonDir", 450, (0, 0, 1)),
                           ("SunDir", 600, (0, 0, 1)), ("MoonColor", 750, (1, 1, 1))):
        v = rg.add(m, unreal.MaterialExpressionVectorParameter, -900, y)
        v.set_editor_property("parameter_name", nom)
        v.set_editor_property("default_value", unreal.LinearColor(defaut[0], defaut[1], defaut[2], 0))
        entrees.append((nom, v, ""))
    for nom, y in (("StarScale", 900), ("MoonScale", 1000)):
        s = rg.add(m, unreal.MaterialExpressionScalarParameter, -900, y)
        s.set_editor_property("parameter_name", nom)
        s.set_editor_property("default_value", 0.0)
        entrees.append((nom, s, ""))
    monde = rg.add(m, unreal.MaterialExpressionWorldPosition, -900, 1100)
    objet = rg.add(m, unreal.MaterialExpressionObjectPositionWS, -900, 1250)
    direction = rg.add(m, unreal.MaterialExpressionSubtract, -650, 1150)
    rg.connect(monde, "", direction, "A")
    rg.connect(objet, "", direction, "B")
    entrees.append(("Dir", direction, ""))
    code = rg.custom(m, HLSL, unreal.CustomMaterialOutputType.CMOT_FLOAT3, entrees, x=-300, y=400)
    rg.connect_property(code, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    return rg.finish(m)


def verify():
    m = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/M_RgNightSky")
    if m is None:
        rg.log("nuit M_RgNightSky erreur : introuvable au rechargement")
        return False
    noms = set()
    for liste in (unreal.MaterialEditingLibrary.get_texture_parameter_names(m), unreal.MaterialEditingLibrary.get_vector_parameter_names(m),
                  unreal.MaterialEditingLibrary.get_scalar_parameter_names(m)):
        noms.update(str(n) for n in liste)
    attendus = ["StarsTex", "MoonTex", "CelX", "CelY", "CelZ", "MoonDir", "SunDir", "MoonColor", "StarScale", "MoonScale"]
    rg.log("nuit M_RgNightSky parametres=" + ",".join(n for n in attendus if n in noms))
    return all(n in noms for n in attendus)


def build_all():
    return importer(*ETOILES) and importer(*LUNE) and build_material() and verify()
