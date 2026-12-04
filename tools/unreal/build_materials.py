"""Génère les matériaux du projet (exécuté par UnrealEditor-Cmd, pythonscript). Journal : lignes RG_MATERIAL."""
import os
import sys

import unreal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rg_car_materials as car  # noqa: E402
import rg_materials as rg  # noqa: E402

NOISE = "/Engine/EngineSky/VolumetricClouds/T_NoiseShape64"


ALT_OUT = "NormAltitudeInLayer"


def build_cloud():
    m = rg.create_material("M_RgCloud", unreal.MaterialDomain.MD_VOLUME)
    coverage = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -900, -300)
    coverage.set_editor_property("parameter_name", "Coverage")
    coverage.set_editor_property("texture", unreal.load_asset("/Engine/EngineResources/DefaultTexture"))
    noise = rg.add(m, unreal.MaterialExpressionTextureObject, -900, 0)
    noise.set_editor_property("texture", unreal.load_asset(NOISE))
    params = rg.add(m, unreal.MaterialExpressionVectorParameter, -900, 300)
    params.set_editor_property("parameter_name", "CloudParams")
    params.set_editor_property("default_value", unreal.LinearColor(0, 0, 0.5, 0))
    scale = rg.add(m, unreal.MaterialExpressionScalarParameter, -400, 500)
    scale.set_editor_property("parameter_name", "ExtinctionScale")
    scale.set_editor_property("default_value", 0.04)
    albedo = rg.add(m, unreal.MaterialExpressionVectorParameter, -400, 700)
    albedo.set_editor_property("parameter_name", "Albedo")
    albedo.set_editor_property("default_value", unreal.LinearColor(1, 1, 1, 1))
    pos = rg.add(m, unreal.MaterialExpressionWorldPosition, -900, 600)
    sample = rg.add(m, unreal.MaterialExpressionCloudSampleAttribute, -900, 800)
    # Un nœud Custom est déjà le corps d'une fonction : on y colle le corps de RgCloudDensity (RgCloud.ush) et ses #define,
    # sans définition de fonction imbriquée. Entrées nommées comme les paramètres de la fonction.
    ush = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                        "..", "..", "src", "clients", "RacingGame.Client.Unreal", "Shaders", "RgCloud.ush"))
    with open(ush, encoding="utf-8") as f:
        texte = f.read()
    defines = "".join(l + "\n" for l in texte.splitlines() if l.startswith("#define"))
    corps = texte[texte.index("{", texte.index("float RgCloudDensity")) + 1:texte.rindex("}")]
    code = defines + corps
    dens = rg.custom(m, code, unreal.CustomMaterialOutputType.CMOT_FLOAT1,
                     [("P", pos, ""), ("U", sample, ALT_OUT), ("CloudParams", params, ""),
                      ("Coverage", coverage, ""), ("Noise", noise, "")], x=-300, y=0)
    mult = rg.add(m, unreal.MaterialExpressionMultiply, 100, 300)
    rg.connect(dens, "", mult, "A")
    rg.connect(scale, "", mult, "B")
    rg.connect_property(albedo, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(mult, "", unreal.MaterialProperty.MP_SUBSURFACE_COLOR)
    return rg.finish(m)


def verify_cloud():
    m = unreal.EditorAssetLibrary.load_asset("/Game/Generated/Materials/M_RgCloud")
    if m is None:
        rg.log("M_RgCloud erreur : introuvable au rechargement")
        return False
    noms = set()
    for lst in (unreal.MaterialEditingLibrary.get_texture_parameter_names(m),
                unreal.MaterialEditingLibrary.get_vector_parameter_names(m),
                unreal.MaterialEditingLibrary.get_scalar_parameter_names(m)):
        noms.update(str(n) for n in lst)
    attendus = ["Coverage", "CloudParams", "ExtinctionScale", "Albedo"]
    rg.log("M_RgCloud parametres=" + ",".join(n for n in attendus if n in noms))
    return all(n in noms for n in attendus)


def build_heat_haze():
    m = rg.create_material("M_RgHeatHaze", unreal.MaterialDomain.MD_POST_PROCESS)
    m.set_editor_property("blendable_location", unreal.BlendableLocation.BL_SCENE_COLOR_AFTER_DOF)
    heat = rg.add(m, unreal.MaterialExpressionScalarParameter, -700, 0)
    heat.set_editor_property("parameter_name", "Heat")
    heat.set_editor_property("default_value", 0.0)
    road = rg.add(m, unreal.MaterialExpressionScalarParameter, -700, 200)
    road.set_editor_property("parameter_name", "RoadZ")
    road.set_editor_property("default_value", 0.0)
    time = rg.add(m, unreal.MaterialExpressionTime, -700, 400)
    ush = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                        "..", "..", "src", "clients", "RacingGame.Client.Unreal", "Shaders", "RgHeatHaze.ush"))
    with open(ush, encoding="utf-8") as f:
        texte = f.read()
    defines = "".join(l + "\n" for l in texte.splitlines() if l.startswith("#define"))
    corps = texte[texte.index("{", texte.index("float3 RgHeatHaze")) + 1:texte.rindex("}")]
    code = defines + corps
    # Les noeuds SceneTexture font declarer SceneTextureLookup (et CalcSceneDepth) par le compilateur de materiau ; leurs sorties
    # ne servent pas : le code relit la scene lui-meme avec ses propres coordonnees.
    color_in = rg.add(m, unreal.MaterialExpressionSceneTexture, -700, 600)
    color_in.set_editor_property("scene_texture_id", unreal.SceneTextureId.PPI_POST_PROCESS_INPUT0)
    depth_in = rg.add(m, unreal.MaterialExpressionSceneTexture, -700, 800)
    depth_in.set_editor_property("scene_texture_id", unreal.SceneTextureId.PPI_SCENE_DEPTH)
    node = rg.custom(m, code, unreal.CustomMaterialOutputType.CMOT_FLOAT3,
                     [("Heat", heat, ""), ("RoadZ", road, ""), ("Time", time, ""),
                      ("SceneColorUnused", color_in, "Color"), ("SceneDepthUnused", depth_in, "Color")], x=-200, y=0)
    rg.connect_property(node, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    return rg.finish(m)


def verify_heat_haze():
    m = unreal.EditorAssetLibrary.load_asset("/Game/Generated/Materials/M_RgHeatHaze")
    if m is None:
        rg.log("M_RgHeatHaze erreur : introuvable au rechargement")
        return False
    noms = {str(n) for n in unreal.MaterialEditingLibrary.get_scalar_parameter_names(m)}
    rg.log("M_RgHeatHaze parametres=" + ",".join(n for n in ("Heat", "RoadZ") if n in noms))
    return "Heat" in noms and "RoadZ" in noms


def build_road_debug():
    """Decalque de diagnostic du calque de route (contrat-calque.md) : bandes de 5 m, lignes de 1 m."""
    m = rg.create_material("M_RgRoadDebug", unreal.MaterialDomain.MD_DEFERRED_DECAL)
    # Les canaux DBuffer ecrits se deduisent des broches connectees (ici couleur et rugosite).
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("two_sided", True)
    base = rg.add(m, unreal.MaterialExpressionScalarParameter, -900, -200)
    base.set_editor_property("parameter_name", "BaseStation")
    base.set_editor_property("default_value", 0.0)
    base.set_editor_property("use_custom_primitive_data", True)
    base.set_editor_property("primitive_data_index", 0)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -900, 0)
    mode = rg.add(m, unreal.MaterialExpressionScalarParameter, -900, 300)
    mode.set_editor_property("parameter_name", "DebugMode")
    mode.set_editor_property("default_value", 0.0)
    couleur = rg.custom(m, """float station = BaseStation + UV.x;
float bande = fmod(floor(station / 5.0), 2.0);
float3 c = lerp(float3(0.9, 0.35, 0.1), float3(0.95, 0.9, 0.2), bande);
float ligne = step(abs(frac(UV.y + 0.5) - 0.5), 0.03);
return lerp(c, float3(0.02, 0.02, 0.02), ligne);""", unreal.CustomMaterialOutputType.CMOT_FLOAT3,
                        [("BaseStation", base, ""), ("UV", uv, ""), ], x=-400, y=-100)
    opacite = rg.custom(m, "return step(0.5, DebugMode);", unreal.CustomMaterialOutputType.CMOT_FLOAT1,
                        [("DebugMode", mode, "")], x=-400, y=300)
    rugosite = rg.add(m, unreal.MaterialExpressionConstant, -400, 500)
    rugosite.set_editor_property("r", 1.0)
    rg.connect_property(couleur, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(opacite, "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(rugosite, "", unreal.MaterialProperty.MP_ROUGHNESS)
    return rg.finish(m)


def verify_road_debug():
    m = unreal.EditorAssetLibrary.load_asset("/Game/Generated/Materials/M_RgRoadDebug")
    if m is None:
        rg.log("M_RgRoadDebug erreur : introuvable au rechargement")
        return False
    noms = {str(n) for n in unreal.MaterialEditingLibrary.get_scalar_parameter_names(m)}
    rg.log("M_RgRoadDebug parametres=" + ",".join(n for n in ("BaseStation", "DebugMode") if n in noms))
    return "BaseStation" in noms and "DebugMode" in noms


def build_skid():
    """Decalque des traces de pneus (contrat-traces.md), portage de SkidMark.gdshader."""
    m = rg.create_material("M_RgSkid", unreal.MaterialDomain.MD_DEFERRED_DECAL)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("two_sided", True)
    couleur_sommet = rg.add(m, unreal.MaterialExpressionVertexColor, -900, -200)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -900, 0)
    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -900, 200)
    camera = rg.add(m, unreal.MaterialExpressionCameraPositionWS, -900, 400)
    distance = rg.add(m, unreal.MaterialExpressionDistance, -650, 300)
    rg.connect(position, "", distance, "A")
    rg.connect(camera, "", distance, "B")
    opacite = rg.custom(m, """float stries = pow(abs(sin(UV.x * 3.0 * 3.14159265)), 12.0);
float bord = smoothstep(0.0, 0.08, UV.x) * (1.0 - smoothstep(0.92, 1.0, UV.x));
float dist = Distance / 100.0;
return Alpha * (1.0 - 0.18 * stries) * bord * (1.0 - smoothstep(150.0, 200.0, dist));""", unreal.CustomMaterialOutputType.CMOT_FLOAT1,
                        [("Alpha", couleur_sommet, "A"), ("UV", uv, ""), ("Distance", distance, "")], x=-350, y=100)
    couleur = rg.add(m, unreal.MaterialExpressionConstant, -350, -200)
    couleur.set_editor_property("r", 0.025)
    rugosite = rg.add(m, unreal.MaterialExpressionConstant, -350, 500)
    rugosite.set_editor_property("r", 0.7)
    rg.connect_property(couleur, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(opacite, "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(rugosite, "", unreal.MaterialProperty.MP_ROUGHNESS)
    return rg.finish(m)


def verify_skid():
    if unreal.EditorAssetLibrary.load_asset("/Game/Generated/Materials/M_RgSkid") is None:
        rg.log("M_RgSkid erreur : introuvable au rechargement")
        return False
    return True


ok = (build_cloud() and verify_cloud() and build_heat_haze() and verify_heat_haze()
      and build_road_debug() and verify_road_debug()
      and build_skid() and verify_skid()
      and car.build_all())
if not ok:
    raise SystemExit(1)
