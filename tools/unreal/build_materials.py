"""Génère les matériaux du projet (exécuté par UnrealEditor-Cmd, pythonscript). Journal : lignes RG_MATERIAL."""
import os
import sys

import unreal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rg_car_materials as car  # noqa: E402
import rg_effects_materials as effects  # noqa: E402
import rg_grass as grass  # noqa: E402
import rg_ground_materials as ground  # noqa: E402
import rg_layer_materials as layers  # noqa: E402
import rg_lut_import as luts  # noqa: E402
import rg_materials as rg  # noqa: E402
import rg_night_sky as night  # noqa: E402
import rg_particles as particles  # noqa: E402
import rg_ribbon_materials as ribbons  # noqa: E402

NOISE = "/Engine/EngineSky/VolumetricClouds/T_NoiseShape64"


ALT_OUT = "NormAltitudeInLayer"
ROAD_VECTORS = ("RubberGrid", "WaterGrid", "WaterLook", "Flags")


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


def build_weather():
    """MPC_RgWeather : scalaires OffRoadWetness (contrat-sols.md), RenderQuality (RG_QUALITY_*, comparé au MinQuality des calques)
    et ParticleSoftFade (réglage fin, 0 sans fondu de proximité des particules, 1 fondu), GrassGreen (plan 91, 1 = herbe d'origine), vecteur SeasonFar (plan 92, terrain lointain),
    écrits à chaque image par ARacingEnvironment::Tick."""
    chemin = f"{rg.DOSSIER}/MPC_RgWeather"
    if unreal.EditorAssetLibrary.does_asset_exist(chemin):
        collection = unreal.EditorAssetLibrary.load_asset(chemin)
    else:
        collection = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            "MPC_RgWeather", rg.DOSSIER, unreal.MaterialParameterCollection, unreal.MaterialParameterCollectionFactoryNew())
    mouillage = unreal.CollectionScalarParameter()
    mouillage.set_editor_property("parameter_name", "OffRoadWetness")
    mouillage.set_editor_property("default_value", 0.0)
    qualite = unreal.CollectionScalarParameter()
    qualite.set_editor_property("parameter_name", "RenderQuality")
    qualite.set_editor_property("default_value", 2.0)
    fondu = unreal.CollectionScalarParameter()
    fondu.set_editor_property("parameter_name", "ParticleSoftFade")
    fondu.set_editor_property("default_value", 1.0)
    verdure = unreal.CollectionScalarParameter()   # plan 91 : GrassGreen01 de la vue de saison, 1 = herbe d'origine
    verdure.set_editor_property("parameter_name", "GrassGreen")
    verdure.set_editor_property("default_value", 1.0)
    fumee = []   # fumée des pneus : réglages « texture » et « éclairage » (M_RgNiagaraTireSmoke)
    for nom, defaut in (("SmokeDetail", 1.0), ("SmokeShading", 1.0)):
        p = unreal.CollectionScalarParameter()
        p.set_editor_property("parameter_name", nom)
        p.set_editor_property("default_value", defaut)
        fumee.append(p)
    collection.set_editor_property("scalar_parameters", [mouillage, qualite, fondu, verdure, *fumee])
    lointain = unreal.CollectionVectorParameter()   # plan 92 : teinte (linéaire) et poids du terrain lointain, w = 0 : rien ne change
    lointain.set_editor_property("parameter_name", "SeasonFar")
    lointain.set_editor_property("default_value", unreal.LinearColor(0.0, 0.0, 0.0, 0.0))
    collection.set_editor_property("vector_parameters", [lointain])
    unreal.EditorAssetLibrary.save_loaded_asset(collection)
    return True


def verify_weather():
    collection = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MPC_RgWeather")
    if collection is None:
        rg.log("MPC_RgWeather erreur : introuvable au rechargement")
        return False
    noms = [str(p.get_editor_property("parameter_name")) for p in collection.get_editor_property("scalar_parameters")]
    rg.log("MPC_RgWeather parametres=" + ",".join(noms))
    vecteurs = [str(p.get_editor_property("parameter_name")) for p in collection.get_editor_property("vector_parameters")]
    return "OffRoadWetness" in noms and "RenderQuality" in noms and "ParticleSoftFade" in noms and "GrassGreen" in noms and "SmokeDetail" in noms and "SmokeShading" in noms and "SeasonFar" in vecteurs


VEGETATION_PARAMETRES = (("LeafTransmission", 1.0),)


def build_vegetation():
    """MPC_RgVegetation (plan 86) : LeafTransmission (prompt 07), 0 coupé, 1 actif ;
    écrite par RacingRender::ApplyVegetationLook."""
    chemin = f"{rg.DOSSIER}/MPC_RgVegetation"
    if unreal.EditorAssetLibrary.does_asset_exist(chemin):
        collection = unreal.EditorAssetLibrary.load_asset(chemin)
    else:
        collection = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            "MPC_RgVegetation", rg.DOSSIER, unreal.MaterialParameterCollection, unreal.MaterialParameterCollectionFactoryNew())
    liste = []
    for nom, defaut in VEGETATION_PARAMETRES:
        p = unreal.CollectionScalarParameter()
        p.set_editor_property("parameter_name", nom)
        p.set_editor_property("default_value", defaut)
        liste.append(p)
    collection.set_editor_property("scalar_parameters", liste)
    unreal.EditorAssetLibrary.save_loaded_asset(collection)
    return True


def verify_vegetation():
    collection = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MPC_RgVegetation")
    if collection is None:
        rg.log("MPC_RgVegetation erreur : introuvable au rechargement")
        return False
    noms = [str(p.get_editor_property("parameter_name")) for p in collection.get_editor_property("scalar_parameters")]
    rg.log("MPC_RgVegetation parametres=" + ",".join(noms))
    return all(n in noms for n, _ in VEGETATION_PARAMETRES)


VENT_PARAMETRES = (("WindDirX", 0.0), ("WindDirY", 0.0), ("WindU", 0.0), ("WindUm", 0.0), ("WindScrollX", 0.0), ("WindScrollY", 0.0),
                   ("WindTrees", 1.0), ("WindGrass", 1.0), ("WindBranches", 1.0), ("WindWake", 1.0), ("WakeCount", 0.0),
                   ("GrassVariation", 1.0))  # plan 86 : 0 uniforme, 1 variée ; ici et non dans MPC_RgVegetation (un matériau ne référence que 2 collections : vent et météo y sont déjà)
# Souffle des voitures (contrat-souffle.md) : 8 voitures ; WakeP = position (cm), WakeD = (direction x, direction y, V en m/s).
SOUFFLE_VECTEURS = tuple(f"Wake{k}{i}" for k in "PD" for i in range(8))


def build_wind():
    """MPC_RgWind (contrat-shader.md) : direction horizontale unitaire (x, y), U (m/s, rafales), Um, défilement des rafales (cm),
    interrupteurs WindTrees et WindGrass ; écrite à chaque image par ARacingEnvironment::Tick."""
    chemin = f"{rg.DOSSIER}/MPC_RgWind"
    if unreal.EditorAssetLibrary.does_asset_exist(chemin):
        collection = unreal.EditorAssetLibrary.load_asset(chemin)
    else:
        collection = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            "MPC_RgWind", rg.DOSSIER, unreal.MaterialParameterCollection, unreal.MaterialParameterCollectionFactoryNew())
    liste = []
    for nom, defaut in VENT_PARAMETRES:
        p = unreal.CollectionScalarParameter()
        p.set_editor_property("parameter_name", nom)
        p.set_editor_property("default_value", defaut)
        liste.append(p)
    collection.set_editor_property("scalar_parameters", liste)
    vecteurs = []
    for nom in SOUFFLE_VECTEURS:
        v = unreal.CollectionVectorParameter()
        v.set_editor_property("parameter_name", nom)
        v.set_editor_property("default_value", unreal.LinearColor(0, 0, 0, 0))
        vecteurs.append(v)
    collection.set_editor_property("vector_parameters", vecteurs)
    unreal.EditorAssetLibrary.save_loaded_asset(collection)
    return True


def verify_wind():
    collection = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MPC_RgWind")
    if collection is None:
        rg.log("MPC_RgWind erreur : introuvable au rechargement")
        return False
    noms = [str(p.get_editor_property("parameter_name")) for p in collection.get_editor_property("scalar_parameters")]
    vecteurs = [str(p.get_editor_property("parameter_name")) for p in collection.get_editor_property("vector_parameters")]
    rg.log("MPC_RgWind parametres=" + ",".join(noms) + " vecteurs=" + str(len(vecteurs)))
    return all(n in noms for n, _ in VENT_PARAMETRES) and all(n in vecteurs for n in SOUFFLE_VECTEURS)


def build_wet_ground():
    """MF_RgWetGround(Couleur, Rugosite, W) : portage de WetGround.gdshaderinc (l.3-6) et de la rugosité d'AcMultilayer.gdshader (l.111)."""
    fn = rg.create_function("MF_RgWetGround")
    couleur = rg.add(fn, unreal.MaterialExpressionFunctionInput, -900, -200)
    couleur.set_editor_property("input_name", "Couleur")
    couleur.set_editor_property("input_type", rg.function_input_type("FUNCTION_INPUT_VECTOR3"))
    rugosite = rg.add(fn, unreal.MaterialExpressionFunctionInput, -900, 100)
    rugosite.set_editor_property("input_name", "Rugosite")
    rugosite.set_editor_property("input_type", rg.function_input_type("FUNCTION_INPUT_SCALAR"))
    w = rg.add(fn, unreal.MaterialExpressionFunctionInput, -900, 400)
    w.set_editor_property("input_name", "W")
    w.set_editor_property("input_type", rg.function_input_type("FUNCTION_INPUT_SCALAR"))
    # Couleur : luminance, mélange vers la couleur saturée (1 + 0,25 w), puis assombrissement (1 - 0,5 w), comme WetGround.gdshaderinc.
    couleur_humide = rg.custom(fn, """float luma = dot(Couleur, float3(0.299, 0.587, 0.114));
return max(lerp(float3(luma, luma, luma), Couleur, 1.0 + 0.25 * W), float3(0.0, 0.0, 0.0)) * (1.0 - 0.5 * W);""",
                               unreal.CustomMaterialOutputType.CMOT_FLOAT3,
                               [("Couleur", couleur, ""), ("W", w, "")], x=-500, y=-200)
    # Rugosité : (1 - 0,4 w), bornée à [0,12 ; 1] (contrat-sols.md).
    rugosite_humide = rg.custom(fn, "return clamp(Rugosite * (1.0 - 0.4 * W), 0.12, 1.0);",
                                unreal.CustomMaterialOutputType.CMOT_FLOAT1,
                                [("Rugosite", rugosite, ""), ("W", w, "")], x=-500, y=100)
    sortie_couleur = rg.add(fn, unreal.MaterialExpressionFunctionOutput, -200, -200)
    sortie_couleur.set_editor_property("output_name", "CouleurHumide")
    rg.connect(couleur_humide, "", sortie_couleur, "")
    sortie_rugosite = rg.add(fn, unreal.MaterialExpressionFunctionOutput, -200, 100)
    sortie_rugosite.set_editor_property("output_name", "RugositeHumide")
    rg.connect(rugosite_humide, "", sortie_rugosite, "")
    unreal.EditorAssetLibrary.save_loaded_asset(fn)
    rg.log("MF_RgWetGround ok")
    return True


def verify_wet_ground():
    if unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MF_RgWetGround") is None:
        rg.log("MF_RgWetGround erreur : introuvable au rechargement")
        return False
    return True



def road_inputs(m):
    """Entrees communes des decalques de gomme et d'eau (contrat-route.md, « Parametres des materiaux »)."""
    entrees = []
    for nom, y in (("RubberTex", -600), ("WaterTex", -400)):
        tex = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -900, y)
        tex.set_editor_property("parameter_name", nom)
        tex.set_editor_property("texture", unreal.load_asset("/Engine/EngineResources/DefaultTexture"))
        entrees.append((nom, tex, ""))
    base = rg.add(m, unreal.MaterialExpressionScalarParameter, -900, -200)
    base.set_editor_property("parameter_name", "BaseStation")
    base.set_editor_property("default_value", 0.0)
    base.set_editor_property("use_custom_primitive_data", True)
    base.set_editor_property("primitive_data_index", 0)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -900, 0)
    longueur = rg.add(m, unreal.MaterialExpressionScalarParameter, -900, 100)
    longueur.set_editor_property("parameter_name", "RoadLength")
    longueur.set_editor_property("default_value", 0.0)
    entrees += [("BaseStation", base, ""), ("UV", uv, ""), ("RoadLength", longueur, "")]
    for i, nom in enumerate(ROAD_VECTORS):
        param = rg.add(m, unreal.MaterialExpressionVectorParameter, -900, 250 + 250 * i)
        param.set_editor_property("parameter_name", nom)
        param.set_editor_property("default_value", unreal.LinearColor(0, 0, 0, 0))
        # La sortie par defaut d'un parametre vectoriel est RVB : l'alpha est recolle pour passer quatre composantes.
        quatre = rg.add(m, unreal.MaterialExpressionAppendVector, -650, 250 + 250 * i)
        rg.connect(param, "", quatre, "A")
        rg.connect(param, "A", quatre, "B")
        entrees.append((nom, quatre, ""))
    return entrees


def road_code(fonction, suite=""):
    # Le noeud Custom est un corps de fonction : RgRoad.ush (structure a methodes) y est colle en entier, puis appele.
    ush = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                        "..", "..", "src", "clients", "RacingGame.Client.Unreal", "Shaders", "RgRoad.ush"))
    with open(ush, encoding="utf-8") as f:
        texte = f.read()
    return (texte + "\nFRgRoad R;\nreturn R." + fonction
            + "(RubberTex, WaterTex, float2(BaseStation + UV.x, UV.y), RoadLength, RubberGrid, WaterGrid, WaterLook, Flags"
            + suite + ");\n")


def mask(m, source, canaux, y):
    node = rg.add(m, unreal.MaterialExpressionComponentMask, 0, y)
    for canal in "rgba":
        node.set_editor_property(canal, canal in canaux)
    rg.connect(source, "", node, "")
    return node


def create_road_decal(name):
    # Les canaux DBuffer ecrits se deduisent des broches connectees.
    m = rg.create_material(name, unreal.MaterialDomain.MD_DEFERRED_DECAL)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("two_sided", True)
    return m


def build_road_color():
    m = create_road_decal("M_RgRoadColor")
    node = rg.custom(m, road_code("Color"), unreal.CustomMaterialOutputType.CMOT_FLOAT4, road_inputs(m), x=-300, y=0)
    rg.connect_property(mask(m, node, "rgb", -100), "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(mask(m, node, "a", 100), "", unreal.MaterialProperty.MP_OPACITY)
    return rg.finish(m)


def build_road_surface():
    m = create_road_decal("M_RgRoadSurface")
    node = rg.custom(m, road_code("Surface"), unreal.CustomMaterialOutputType.CMOT_FLOAT3, road_inputs(m), x=-300, y=0)
    rg.connect_property(mask(m, node, "r", -100), "", unreal.MaterialProperty.MP_ROUGHNESS)
    rg.connect_property(mask(m, node, "g", 100), "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(mask(m, node, "b", 300), "", unreal.MaterialProperty.MP_OPACITY)
    return rg.finish(m)


def build_road_normal():
    """Normale seule, en espace monde : pluie vivante (contrat-pluie.md, anneaux, impacts, ruissellement)."""
    m = create_road_decal("M_RgRoadNormal")
    m.set_editor_property("tangent_space_normal", False)
    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -900, 1300)
    sommet = rg.add(m, unreal.MaterialExpressionVertexNormalWS, -900, 1450)
    temps = rg.add(m, unreal.MaterialExpressionTime, -900, 1600)
    effets = rg.add(m, unreal.MaterialExpressionScalarParameter, -900, 1750)
    effets.set_editor_property("parameter_name", "Effects")
    effets.set_editor_property("default_value", 0.0)
    entrees = road_inputs(m) + [("PositionCm", position, ""), ("VertexN", sommet, ""), ("Time", temps, ""), ("Effects", effets, "")]
    node = rg.custom(m, road_code("Normal", ", PositionCm, VertexN, Time, Effects"), unreal.CustomMaterialOutputType.CMOT_FLOAT4,
                     entrees, x=-300, y=0)
    rg.connect_property(mask(m, node, "rgb", -100), "", unreal.MaterialProperty.MP_NORMAL)
    rg.connect_property(mask(m, node, "a", 100), "", unreal.MaterialProperty.MP_OPACITY)
    return rg.finish(m)


def verify_road():
    ok = True
    for name in ("M_RgRoadColor", "M_RgRoadSurface", "M_RgRoadNormal"):
        m = unreal.EditorAssetLibrary.load_asset("/Game/Generated/Materials/" + name)
        if m is None:
            rg.log(name + " erreur : introuvable au rechargement")
            return False
        noms = set()
        for lst in (unreal.MaterialEditingLibrary.get_texture_parameter_names(m),
                    unreal.MaterialEditingLibrary.get_vector_parameter_names(m),
                    unreal.MaterialEditingLibrary.get_scalar_parameter_names(m)):
            noms.update(str(n) for n in lst)
        attendus = ["RubberTex", "WaterTex", "BaseStation", "RoadLength", *ROAD_VECTORS]
        if name == "M_RgRoadNormal":
            attendus.append("Effects")
        rg.log(name + " parametres=" + ",".join(n for n in attendus if n in noms))
        ok = ok and all(n in noms for n in attendus)
    return ok


ok = (build_weather() and verify_weather() and build_wind() and verify_wind() and build_vegetation() and verify_vegetation() and build_wet_ground() and verify_wet_ground()
      and build_cloud() and verify_cloud() and build_heat_haze() and verify_heat_haze()
      and build_road_debug() and verify_road_debug()
      and build_road_color() and build_road_surface() and build_road_normal() and verify_road()
      and build_skid() and verify_skid()
      and car.build_all()
      and layers.build_all()
      and ground.build_all()
      and grass.build_all()
      and particles.build_all()
      and effects.build_all()
      and ribbons.build_all()
      and luts.build_all()
      and night.build_all())
if not ok:
    raise SystemExit(1)
