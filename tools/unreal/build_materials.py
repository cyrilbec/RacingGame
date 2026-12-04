"""Génère les matériaux du projet (exécuté par UnrealEditor-Cmd, pythonscript). Journal : lignes RG_MATERIAL."""
import os
import sys

import unreal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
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


ok = build_cloud() and verify_cloud() and build_heat_haze() and verify_heat_haze()
if not ok:
    raise SystemExit(1)
