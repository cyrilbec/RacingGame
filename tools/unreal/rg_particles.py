"""Particules sans état (docs/plans/archives/51-unreal-pluie/contrat-particules.md) : quad SM_RgQuad, fonction MF_RgParticle
(miroir de RacingParticles::Position), matériau d'essai M_RgParticleDebug, gouttes M_RgRain, gerbes M_RgSpray et brume
M_RgSprayMist. build_all est appelé par build_materials.py.
"""
import os

import unreal

import rg_materials as rg

MEL = unreal.MaterialEditingLibrary
MAILLAGES = "/Game/Generated/Meshes"
QUAD = "SM_RgQuad"
DEFAUT = "/Engine/EngineMaterials/WorldGridMaterial"
BORNES_CM = 20000.0
FLOAT1 = unreal.CustomMaterialOutputType.CMOT_FLOAT1
FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3


def build_quad():
    """Quad de 1 m dans le plan YZ, uv (0,0) en haut à gauche. Les bornes étendues (200 m) valent pour chaque instance et
    donc pour le composant : le matériau déplace les sommets loin de l'instance."""
    path = f"{MAILLAGES}/{QUAD}"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        unreal.EditorAssetLibrary.delete_asset(path)
    mesh = unreal.AssetToolsHelpers.get_asset_tools().create_asset(QUAD, MAILLAGES, unreal.StaticMesh, None)
    if mesh is None:
        rg.log(f"{QUAD} erreur : création impossible")
        return False
    description = unreal.StaticMesh.create_static_mesh_description(mesh)
    group = description.create_polygon_group()
    description.set_polygon_group_material_slot_name(group, "Particule")
    corners = []
    for u, v in ((0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)):
        vertex = description.create_vertex()
        description.set_vertex_position(vertex, unreal.Vector(0.0, 100.0 * (u - 0.5), 100.0 * (0.5 - v)))
        instance = description.create_vertex_instance(vertex)
        description.set_vertex_instance_uv(instance, unreal.Vector2D(u, v), 0)
        corners.append(instance)
    for triangle in ((0, 2, 1), (0, 3, 2)):
        description.create_triangle(group, [corners[k] for k in triangle])
    # Emplacement de matériau obligatoire : sans lui (add_material(None) n'en crée pas), la pertinence de vue du composant
    # se calcule sans le matériau posé par SetMaterial, reste « opaque », et un matériau translucide n'est jamais dessiné.
    slot = unreal.StaticMaterial(material_interface=unreal.load_asset(DEFAUT), material_slot_name="Particule")
    mesh.set_editor_property("static_materials", [slot])
    mesh.build_from_static_mesh_descriptions([description], False, False)
    extension = unreal.Vector(BORNES_CM, BORNES_CM, BORNES_CM)
    mesh.set_editor_property("positive_bounds_extension", extension)
    mesh.set_editor_property("negative_bounds_extension", extension)
    unreal.EditorAssetLibrary.save_loaded_asset(mesh)
    return verify_quad()


def verify_quad():
    mesh = unreal.EditorAssetLibrary.load_asset(f"{MAILLAGES}/{QUAD}")
    if mesh is None:
        rg.log(f"{QUAD} erreur : introuvable au rechargement")
        return False
    triangles, box = mesh.get_num_triangles(0), mesh.get_bounding_box()
    slots = len(mesh.get_editor_property("static_materials"))
    ok = triangles == 2 and box.max.z >= BORNES_CM and slots == 1
    rg.log(f"{QUAD} {'ok' if ok else 'erreur'} triangles={triangles} borne_cm={box.max.z:.0f} emplacements={slots}")
    return ok


def function_input(fn, name, kind, order, default, y):
    node = rg.add(fn, unreal.MaterialExpressionFunctionInput, -1300, y)
    node.set_editor_property("input_name", name)
    candidates = (f"FUNCTION_INPUT_{kind}", f"FUNCTIONINPUT_{kind}")
    node.set_editor_property("input_type", next(getattr(unreal.FunctionInputType, c) for c in candidates
                                                  if hasattr(unreal.FunctionInputType, c)))
    node.set_editor_property("sort_priority", order)
    node.set_editor_property("use_preview_value_as_default", True)
    preview = unreal.Vector4f()   # constructeur sans argument ; valeur prise quand l'entrée n'est pas branchée
    for axis, value in zip("xyzw", default):
        preview.set_editor_property(axis, value)
    node.set_editor_property("preview_value", preview)
    return node


def function_output(fn, name, source, order, y):
    node = rg.add(fn, unreal.MaterialExpressionFunctionOutput, 200, y)
    node.set_editor_property("output_name", name)
    node.set_editor_property("sort_priority", order)
    rg.connect(source, "", node, "")


def build_function():
    """MF_RgParticle(Trainee 1/s, Taille cm, Gravite : facteur de g, 1 par défaut) : Decalage (WPO, quad face caméra), AgeRelatif (0 à 1) et Visible, ces deux
    dernières interpolées pour le pixel. Données d'instance : Origine (0-2), Vitesse (3-5), Naissance (6), Durée (7)."""
    fn = rg.create_function("MF_RgParticle")
    drag = function_input(fn, "Trainee", "SCALAR", 0, (0.0, 0.0, 0.0, 0.0), -700)
    size = function_input(fn, "Taille", "VECTOR2", 1, (5.0, 5.0, 0.0, 0.0), -550)
    gravity = function_input(fn, "Gravite", "SCALAR", 2, (1.0, 0.0, 0.0, 0.0), -430)
    data = []
    for index in range(8):
        node = rg.add(fn, unreal.MaterialExpressionPerInstanceCustomData, -1300, -350 + 120 * index)
        node.set_editor_property("data_index", index)
        data.append(node)
    time = rg.add(fn, unreal.MaterialExpressionTime, -1300, 650)
    position = rg.add(fn, unreal.MaterialExpressionWorldPosition, -1300, 800)
    position.set_editor_property("world_position_shader_offset",
                                 unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    uv = rg.add(fn, unreal.MaterialExpressionTextureCoordinate, -1300, 950)
    names = ("Ox", "Oy", "Oz", "Vx", "Vy", "Vz", "Birth", "Life")
    inputs = [(name, node, "") for name, node in zip(names, data)]
    # Mouvement : même calcul que RacingParticles::Position (RacingParticlePool.cpp). Instance invisible : les quatre
    # sommets rejoignent l'origine de la particule (échelle 0).
    offset = rg.custom(fn, """float3 origin = float3(Ox, Oy, Oz);
float age = Time - Birth;
if (age < 0.0 || age >= Life) return origin - PositionCm;
float3 velocity = float3(Vx, Vy, Vz);
float3 gravity = float3(0.0, 0.0, -980.0 * Gravity);
float3 p;
if (Drag > 1e-4)
{
    float travel = (1.0 - exp(-Drag * age)) / Drag;
    p = origin + velocity * travel + gravity * (age / Drag - travel / Drag);
}
else
{
    p = origin + velocity * age + 0.5 * gravity * age * age;
}
p += ResolvedView.ViewRight * ((UV.x - 0.5) * Size.x) + ResolvedView.ViewUp * ((0.5 - UV.y) * Size.y);
return p - PositionCm;""", FLOAT3,
                       inputs + [("Time", time, ""), ("PositionCm", position, ""), ("UV", uv, ""), ("Drag", drag, ""),
                                 ("Size", size, ""), ("Gravity", gravity, "")], x=-600, y=0)
    state = [("Time", time, ""), ("Birth", data[6], ""), ("Life", data[7], "")]
    relative = rg.custom(fn, "return saturate((Time - Birth) / max(Life, 1e-4));", FLOAT1, state, x=-600, y=500)
    visible = rg.custom(fn, "float age = Time - Birth;\nreturn (age >= 0.0 && age < Life) ? 1.0 : 0.0;", FLOAT1, state,
                        x=-600, y=700)
    function_output(fn, "Decalage", offset, 0, 0)
    for order, (name, source, y) in enumerate((("AgeRelatif", relative, 500), ("Visible", visible, 700)), start=1):
        interpolator = rg.add(fn, unreal.MaterialExpressionVertexInterpolator, -150, y)
        rg.connect(source, "", interpolator, "")
        function_output(fn, name, interpolator, order, y)
    unreal.EditorAssetLibrary.save_loaded_asset(fn)
    rg.log("MF_RgParticle ok")
    return True


def build_debug():
    """M_RgParticleDebug : opaque, blanc, normale monde vers le haut (éclairé comme le sol quelle que soit la vue)."""
    m = rg.create_material("M_RgParticleDebug", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_OPAQUE)
    m.set_editor_property("tangent_space_normal", False)
    m.set_editor_property("used_with_instanced_static_meshes", True)
    call = rg.add(m, unreal.MaterialExpressionMaterialFunctionCall, -500, 200)
    if not call.set_material_function(unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MF_RgParticle")):
        rg.log("M_RgParticleDebug erreur : MF_RgParticle non appelable")
        return False
    white = rg.add(m, unreal.MaterialExpressionConstant3Vector, -500, -200)
    white.set_editor_property("constant", unreal.LinearColor(1.0, 1.0, 1.0, 1.0))
    up = rg.add(m, unreal.MaterialExpressionConstant3Vector, -500, 0)
    up.set_editor_property("constant", unreal.LinearColor(0.0, 0.0, 1.0, 0.0))
    rg.connect_property(white, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(up, "", unreal.MaterialProperty.MP_NORMAL)
    rg.connect_property(call, "Decalage", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m)


def vector_param(m, name, default, y):
    node = rg.add(m, unreal.MaterialExpressionVectorParameter, -1100, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("default_value", unreal.LinearColor(*default))
    return node


def scalar(m, name, value, y):
    node = rg.add(m, unreal.MaterialExpressionScalarParameter, -1100, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("default_value", value)
    return node


def build_rain():
    """M_RgRain (contrat-effets.md, « Gouttes ») : traînée translucide le long de la vitesse de la goutte relative à la caméra
    (CameraVelocity, cm/s, posée par ARacingRain), longueur |v|/40 s bornée à 0,3-2,2 m, largeur 1 cm et opacité 0,32 comme
    RainParticles.cs (streak_width, streak_color ; 1,5 mm et 0,15 du contrat : sous le pixel, invisibles).
    Largeur au moins LargeurMinPx pixels de rendu (sinon mangée par TSR au-delà de quelques mètres), opacité réduite d'autant
    en racine (moins de rideau au loin). Non éclairée comme le shader unshaded de Godot : émission / exposition de l'œil, donc la
    même luminance affichée quelle que soit l'exposition (l'éclairage en volume rendait les gouttes noires sous un ciel couvert).
    Goutte masquée quand son centre est dans la boîte de la carrosserie (RainParticles.cs)."""
    m = rg.create_material("M_RgRain", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("used_with_instanced_static_meshes", True)
    call = rg.add(m, unreal.MaterialExpressionMaterialFunctionCall, -800, 300)
    if not call.set_material_function(unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MF_RgParticle")):
        rg.log("M_RgRain erreur : MF_RgParticle non appelable")
        return False
    point = rg.add(m, unreal.MaterialExpressionConstant2Vector, -1100, 300)   # Taille nulle : MF rend le centre
    rg.connect(point, "", call, "Taille")
    still = rg.add(m, unreal.MaterialExpressionConstant, -1100, 220)   # vitesse constante : ni pesanteur ni traînée
    still.set_editor_property("r", 0.0)
    rg.connect(still, "", call, "Gravite")
    inputs = [("Centre", call, "Decalage")]
    for order, name in enumerate(("Vx", "Vy", "Vz", "Birth", "Life")):
        node = rg.add(m, unreal.MaterialExpressionPerInstanceCustomData, -1100, 450 + 100 * order)
        node.set_editor_property("data_index", 3 + order)
        inputs.append((name, node, ""))
    inputs.append(("Time", rg.add(m, unreal.MaterialExpressionTime, -1100, 1000), ""))
    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -1100, 1100)
    position.set_editor_property("world_position_shader_offset",
                                 unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1100, 1200)
    camera = rg.add(m, unreal.MaterialExpressionCameraPositionWS, -1100, 1300)
    width = scalar(m, "LargeurCm", 1.0, 1400)
    min_pixels = scalar(m, "LargeurMinPx", 1.5, 1450)
    inputs += [("PositionCm", position, ""), ("CameraCm", camera, ""), ("UV", uv, ""), ("Width", width, ""), ("MinPixels", min_pixels, "")]
    for order, (name, default) in enumerate((("CarOrigin", (0, 0, 0, 0)), ("CarForward", (1, 0, 0, 0)),
                                             ("CarRight", (0, 1, 0, 0)), ("CarUp", (0, 0, 1, 0)), ("CarHalf", (0, 0, 0, 0)),
                                             ("CameraVelocity", (0, 0, 0, 0)))):
        inputs.append((name, vector_param(m, name, default, 1500 + 150 * order), ""))
    # Taille d'un pixel de rendu à la distance de la goutte : 2 d tan(champ vertical / 2) / hauteur de la vue.
    pixel = """float pixelCm = 2.0 * length(PositionCm + Centre - CameraCm) / max(ResolvedView.ViewToClip[1][1], 1e-4) * ResolvedView.ViewSizeAndInvSize.w;
float drawn = max(Width, MinPixels * pixelCm);"""
    offset = rg.custom(m, pixel + """
float age = Time - Birth;
if (age < 0.0 || age >= Life) return Centre;
float3 p = PositionCm + Centre;
float3 d = p - CarOrigin.xyz;
float3 inCar = float3(dot(d, CarForward.xyz), dot(d, CarRight.xyz), dot(d, CarUp.xyz));
if (all(abs(inCar) < CarHalf.xyz)) return Centre;
// Air relatif à la caméra (RainParticles.cs : chute moins vitesse de la caméra) : traînée de flou de mouvement à l'écran.
float3 velocity = float3(Vx, Vy, Vz) - CameraVelocity.xyz;
float speed = max(length(velocity), 1e-3);
float3 axis = velocity / speed;
float3 side = cross(axis, p - CameraCm);
side = dot(side, side) > 1e-6 ? normalize(side) : float3(1.0, 0.0, 0.0);
float length = clamp(speed / 40.0, 30.0, 220.0);   // RainParticles.cs : 1/40 s de mouvement, 0,3 à 2,2 m
return Centre + side * ((UV.x - 0.5) * drawn) + axis * ((0.5 - UV.y) * length);""", FLOAT3, inputs, x=-500, y=700)
    # Facteur d'opacité de l'élargissement, calculé au sommet (même centre pour les quatre) et interpolé.
    thin = rg.custom(m, pixel + "\nreturn sqrt(Width / drawn);", FLOAT1,
                     [("Centre", call, "Decalage"), ("PositionCm", position, ""), ("CameraCm", camera, ""), ("Width", width, ""),
                      ("MinPixels", min_pixels, "")], x=-500, y=300)
    thin_pixel = rg.add(m, unreal.MaterialExpressionVertexInterpolator, -300, 300)
    rg.connect(thin, "", thin_pixel, "")
    opacity = rg.custom(m, """float across = 1.0 - abs(UV.x * 2.0 - 1.0);
float along = smoothstep(0.0, 0.35, UV.y) * (1.0 - smoothstep(0.65, 1.0, UV.y));
return Opacity * Thin * across * along * Visible;""", FLOAT1,
                        [("UV", uv, ""), ("Opacity", scalar(m, "Opacite", 0.32, 0), ""), ("Thin", thin_pixel, ""),
                         ("Visible", call, "Visible")], x=-500, y=0)
    # Couleur de RainParticles.cs (0,78 0,84 0,92 en sRGB), en linéaire, affichée telle quelle : émission / exposition.
    exposure = rg.add(m, unreal.MaterialExpressionEyeAdaptation, -800, -100)
    color = rg.custom(m, "return float3(0.571, 0.672, 0.828) * Luminance / max(Exposure, 1e-8);", FLOAT3,
                      [("Luminance", scalar(m, "Luminance", 1.0, -300), ""), ("Exposure", exposure, "")], x=-500, y=-200)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    rg.connect_property(opacity, "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(offset, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m)


# Silhouette et grain de la bouffée de Godot (VehicleTireEmissions.CreatePuffTexture), bruit de valeur calculé dans le pixel.
NOISE = """struct FPuffNoise
{
    float Hash(float3 p)
    {
        p = frac(p * 0.1031);
        p += dot(p, p.zyx + 31.32);
        return frac((p.x + p.y) * p.z);
    }
    float Value(float3 p)
    {
        float3 i = floor(p), f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z)
            * 2.0 - 1.0;
    }
    // Environ -0,7 à 0,7, comme le bruit de Godot.
    float Fractal(float3 p) { return 0.8 * (Value(p) + 0.5 * Value(p * 2.03) + 0.25 * Value(p * 4.11)) / 1.25; }
};
FPuffNoise N;
"""


def cabin_clip(m, source, y):
    """Vue intérieure : rien n'est dessiné dans la boîte de la carrosserie du joueur (paramètres posés par ARacingSpray ;
    demi-tailles nulles en vue extérieure). Test par pixel : une bouffée à cheval sur la caisse reste visible dehors."""
    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -1400, 1500)
    position.set_editor_property("world_position_shader_offset",
                                 unreal.WorldPositionIncludedOffsets.WPT_DEFAULT)
    inputs = [("Opacity", source, ""), ("WorldCm", position, "")]
    for order, (name, default) in enumerate((("CarOrigin", (0, 0, 0, 0)), ("CarForward", (1, 0, 0, 0)), ("CarRight", (0, 1, 0, 0)),
                                             ("CarUp", (0, 0, 1, 0)), ("CarHalf", (0, 0, 0, 0)))):
        inputs.append((name, vector_param(m, name, default, 1650 + 150 * order), ""))
    return rg.custom(m, """float3 d = WorldCm - CarOrigin.xyz;
float3 inCar = float3(dot(d, CarForward.xyz), dot(d, CarRight.xyz), dot(d, CarUp.xyz));
return all(abs(inCar) < CarHalf.xyz) ? 0.0 : Opacity;""", FLOAT1, inputs, x=-300, y=y)


def lit_puff_material(name):
    """Matériau translucide éclairé en volume, sans reflet : couleur d'eau pulvérisée (0,92 0,96 1 en sRGB, albédo linéaire)."""
    m = rg.create_material(name, unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("translucency_lighting_mode", unreal.TranslucencyLightingMode.TLM_VOLUMETRIC_NON_DIRECTIONAL)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("used_with_instanced_static_meshes", True)
    color = rg.add(m, unreal.MaterialExpressionConstant3Vector, -500, -300)
    color.set_editor_property("constant", unreal.LinearColor(0.828, 0.912, 1.0, 1.0))
    rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
    specular = rg.add(m, unreal.MaterialExpressionConstant, -500, -200)
    specular.set_editor_property("r", 0.0)
    rg.connect_property(specular, "", unreal.MaterialProperty.MP_SPECULAR)
    return m


def depth_fade(m, source, distance_cm, y):
    """Atténuation à l'approche de la géométrie (ProximityFadeDistance de Godot)."""
    node = rg.add(m, unreal.MaterialExpressionDepthFade, -200, y)
    node.set_editor_property("fade_distance_default", distance_cm)
    rg.connect(source, "", node, "Opacity")
    return node


def instance_data(m, index, y):
    node = rg.add(m, unreal.MaterialExpressionPerInstanceCustomData, -1400, y)
    node.set_editor_property("data_index", index)
    return node


def interpolated(m, source, y):
    node = rg.add(m, unreal.MaterialExpressionVertexInterpolator, -600, y)
    rg.connect(source, "", node, "")
    return node


def build_spray():
    """M_RgSpray (contrat-effets.md, « Gerbes ») : bouffée face caméra des particules sans état. Taille : quad de 1 m à
    l'échelle tirée entre TailleMinCm et TailleMaxCm, grossie 0,6 -> 1,3 (à 40 % de la vie) -> 1,9 ; opacité 0 -> Opacite (10 %)
    -> 0,6 Opacite (40 %) -> 0 (SprayView.cs). Motif tourné au hasard ; atténuation en profondeur de 30 cm."""
    m = lit_puff_material("M_RgSpray")
    call = rg.add(m, unreal.MaterialExpressionMaterialFunctionCall, -600, 500)
    if not call.set_material_function(unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MF_RgParticle")):
        rg.log("M_RgSpray erreur : MF_RgParticle non appelable")
        return False
    velocity = [(name, instance_data(m, 3 + k, 200 + 100 * k), "") for k, name in enumerate(("Vx", "Vy", "Vz"))]
    seed = rg.custom(m, "return frac(sin(dot(float3(Vx, Vy, Vz), float3(0.1271, 0.3117, 0.0747))) * 43758.5453);", FLOAT1,
                     velocity, x=-1000, y=200)
    time = rg.add(m, unreal.MaterialExpressionTime, -1400, 900)
    size = rg.custom(m, """float age = saturate((Time - Birth) / max(Life, 1e-4));
float grow = age < 0.4 ? lerp(0.6, 1.3, smoothstep(0.0, 0.4, age)) : lerp(1.3, 1.9, smoothstep(0.4, 1.0, age));
return (lerp(SizeMin, SizeMax, frac(Seed * 7.13)) * grow).xx;""", unreal.CustomMaterialOutputType.CMOT_FLOAT2,
                     [("Time", time, ""), ("Birth", instance_data(m, 6, 1000), ""), ("Life", instance_data(m, 7, 1100), ""),
                      ("Seed", seed, ""), ("SizeMin", scalar(m, "TailleMinCm", 35.0, 1200), ""),
                      ("SizeMax", scalar(m, "TailleMaxCm", 70.0, 1300), "")], x=-1000, y=900)
    rg.connect(size, "", call, "Taille")
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -600, 100)
    opacity = rg.custom(m, NOISE + """float2 q = UV * 2.0 - 1.0;
float angle = Seed * 6.2831853;
float2 turned = float2(q.x * cos(angle) - q.y * sin(angle), q.x * sin(angle) + q.y * cos(angle));
float3 at = float3(turned * 2.4, Seed * 61.0);
float swirls = N.Fractal(at);
float detail = N.Fractal(at * 2.8 + float3(41.0, 0.0, 0.0));
float radius = length(q);
float silhouette = 1.0 - smoothstep(0.22, 0.89, radius - swirls * 0.44);
float edges = 1.0 - smoothstep(0.78, 1.0, radius);
float density = saturate(0.67 + swirls * 0.62 + detail * 0.23);
float ramp = Age < 0.1 ? Age / 0.1 : Age < 0.4 ? lerp(1.0, 0.6, (Age - 0.1) / 0.3) : lerp(0.6, 0.0, (Age - 0.4) / 0.6);
return Opacity * ramp * silhouette * edges * density * Visible;""", FLOAT1,
                        [("UV", uv, ""), ("Seed", interpolated(m, seed, 200), ""), ("Age", call, "AgeRelatif"),
                         ("Opacity", scalar(m, "Opacite", 0.45, 0), ""), ("Visible", call, "Visible")], x=-400, y=100)
    rg.connect_property(depth_fade(m, cabin_clip(m, opacity, 100), 30.0, 100), "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(call, "Decalage", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m)


def build_mist():
    """M_RgSprayMist (contrat-effets.md, « Brume ») : sphère imposteur d'une bouffée publiée. Données d'instance : centre
    (0-2, cm, monde), diamètre (3, cm), opacité (4). Densité décroissante du centre au bord, déchirée par un bruit animé pris dans le
    monde (une bouffée change d'emplacement d'instance quand la plus vieille disparaît) ; atténuation en profondeur de 1 m."""
    m = lit_puff_material("M_RgSprayMist")
    data = [instance_data(m, k, 200 + 100 * k) for k in range(5)]
    position = rg.add(m, unreal.MaterialExpressionWorldPosition, -1400, 800)
    position.set_editor_property("world_position_shader_offset",
                                 unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1400, 950)
    offset = rg.custom(m, """float3 centre = float3(Cx, Cy, Cz);
return centre + ResolvedView.ViewRight * ((UV.x - 0.5) * Diameter) + ResolvedView.ViewUp * ((0.5 - UV.y) * Diameter) - PositionCm;""",
                       FLOAT3, [("Cx", data[0], ""), ("Cy", data[1], ""), ("Cz", data[2], ""), ("Diameter", data[3], ""),
                                ("PositionCm", position, ""), ("UV", uv, "")], x=-600, y=500)
    pixel = rg.add(m, unreal.MaterialExpressionWorldPosition, -1400, 1100)
    time = rg.add(m, unreal.MaterialExpressionTime, -1400, 1200)
    opacity = rg.custom(m, NOISE + """float2 q = UV * 2.0 - 1.0;
float3 at = WorldCm / 130.0 + float3(0.31, 0.17, -0.23) * Time;
float swirls = N.Fractal(at);
// Corde au carré, bord déchiré : une corde simple (racine) dessine le contour du disque sur les grosses bouffées.
float radius = saturate(length(q) - swirls * 0.3);
float chord = 1.0 - radius * radius;
float edges = 1.0 - smoothstep(0.6, 1.0, length(q));
return Alpha * chord * edges * saturate(0.85 + swirls * 0.9);""", FLOAT1,
                        [("UV", uv, ""), ("WorldCm", pixel, ""), ("Time", time, ""),
                         ("Alpha", interpolated(m, data[4], 600), "")], x=-400, y=100)
    rg.connect_property(depth_fade(m, cabin_clip(m, opacity, 100), 100.0, 100), "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(offset, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    return rg.finish(m)


def build_tire_emitter(name, lit, rgb, expansion, peak, sizes, drag, gravity):
    """Émission d'un pneu (contrat-effets.md, « Émissions des pneus » ; valeurs de VehicleTireEmissions.cs) : bouffée sans
    état, face caméra. expansion = (début, milieu à 35 % de la vie, fin) de la courbe d'échelle ; peak = opacité au plateau
    (ColorRamp Fade) ; sizes = (min, max) cm du quad ; drag = traînée 1/s ; gravity = facteur de g (négatif : monte).
    lit : éclairé en volume (poussière) ; sinon non éclairé (fumée, vapeur)."""
    m = rg.create_material(name, unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    if lit:
        m.set_editor_property("translucency_lighting_mode", unreal.TranslucencyLightingMode.TLM_VOLUMETRIC_NON_DIRECTIONAL)
    else:
        m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("used_with_instanced_static_meshes", True)
    call = rg.add(m, unreal.MaterialExpressionMaterialFunctionCall, -800, 500)
    if not call.set_material_function(unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/MF_RgParticle")):
        rg.log(f"{name} erreur : MF_RgParticle non appelable")
        return False
    drag_node = rg.add(m, unreal.MaterialExpressionConstant, -1100, 220)
    drag_node.set_editor_property("r", drag)
    rg.connect(drag_node, "", call, "Trainee")
    gravity_node = rg.add(m, unreal.MaterialExpressionConstant, -1100, 160)
    gravity_node.set_editor_property("r", gravity)
    rg.connect(gravity_node, "", call, "Gravite")
    velocity = [(axis, instance_data(m, 3 + k, 200 + 100 * k), "") for k, axis in enumerate(("Vx", "Vy", "Vz"))]
    seed = rg.custom(m, "return frac(sin(dot(float3(Vx, Vy, Vz), float3(0.1271, 0.3117, 0.0747))) * 43758.5453);", FLOAT1,
                     velocity, x=-1000, y=200)
    # Taille : base tirée entre les bornes, puis échelle de Godot (début, milieu à 35 %, fin).
    s0, s1, s2 = expansion
    size = rg.custom(m, f"""float a = saturate((Time - Birth) / max(Life, 1e-4));
float grow = a < 0.35 ? lerp({s0}, {s1}, a / 0.35) : lerp({s1}, {s2}, (a - 0.35) / 0.65);
return (lerp(SizeMin, SizeMax, frac(Seed * 7.13)) * grow).xx;""", unreal.CustomMaterialOutputType.CMOT_FLOAT2,
                     [("Time", rg.add(m, unreal.MaterialExpressionTime, -1400, 900), ""), ("Birth", instance_data(m, 6, 1000), ""),
                      ("Life", instance_data(m, 7, 1100), ""), ("Seed", seed, ""),
                      ("SizeMin", scalar(m, "TailleMinCm", float(sizes[0]), 1200), ""),
                      ("SizeMax", scalar(m, "TailleMaxCm", float(sizes[1]), 1300), "")], x=-1000, y=900)
    rg.connect(size, "", call, "Taille")
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -600, 100)
    # Silhouette de bouffée (même forme que M_RgSpray) ; plateau d'opacité et rampe Fade de Godot (0, 10 %, 35 %, 70 %, 100 %).
    opacity = rg.custom(m, NOISE + """float2 q = UV * 2.0 - 1.0;
float angle = Seed * 6.2831853;
float2 turned = float2(q.x * cos(angle) - q.y * sin(angle), q.x * sin(angle) + q.y * cos(angle));
float3 at = float3(turned * 2.4, Seed * 61.0);
float swirls = N.Fractal(at);
float detail = N.Fractal(at * 2.8 + float3(41.0, 0.0, 0.0));
float radius = length(q);
float silhouette = 1.0 - smoothstep(0.22, 0.89, radius - swirls * 0.44);
float edges = 1.0 - smoothstep(0.78, 1.0, radius);
float density = saturate(0.67 + swirls * 0.62 + detail * 0.23);
float a = Age;
float ramp = a < 0.1 ? Opacity * a / 0.1
    : a < 0.35 ? lerp(Opacity, 0.7 * Opacity, (a - 0.1) / 0.25)
    : a < 0.7 ? lerp(0.7 * Opacity, 0.27 * Opacity, (a - 0.35) / 0.35)
    : lerp(0.27 * Opacity, 0.0, saturate((a - 0.7) / 0.3));
return ramp * silhouette * edges * density * Visible;""", FLOAT1,
                        [("UV", uv, ""), ("Seed", interpolated(m, seed, 200), ""), ("Age", call, "AgeRelatif"),
                         ("Opacity", scalar(m, "Opacite", peak, 0), ""), ("Visible", call, "Visible")], x=-400, y=100)
    rg.connect_property(depth_fade(m, cabin_clip(m, opacity, 100), 30.0, 100), "", unreal.MaterialProperty.MP_OPACITY)
    rg.connect_property(call, "Decalage", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)
    if lit:
        color = rg.add(m, unreal.MaterialExpressionConstant3Vector, -500, -300)
        color.set_editor_property("constant", unreal.LinearColor(rgb[0], rgb[1], rgb[2], 1.0))
        rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
        specular = rg.add(m, unreal.MaterialExpressionConstant, -500, -200)
        specular.set_editor_property("r", 0.0)
        rg.connect_property(specular, "", unreal.MaterialProperty.MP_SPECULAR)
    else:
        # Émission / exposition de l'œil, comme M_RgRain : sans cela la couleur constante est écrasée par l'exposition
        # automatique et la fumée apparaît noire.
        exposure = rg.add(m, unreal.MaterialExpressionEyeAdaptation, -800, -100)
        color = rg.custom(m, f"return float3({rgb[0]}, {rgb[1]}, {rgb[2]}) * Luminance / max(Exposure, 1e-8);", FLOAT3,
                          [("Luminance", scalar(m, "Luminance", 1.0, -300), ""), ("Exposure", exposure, "")], x=-500, y=-200)
        rg.connect_property(color, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    return rg.finish(m)


def build_tire_emitters():
    """M_RgTireSmoke (fumée grise qui grossit, Godot : 0,4 -> 1,6 -> 3,2), M_RgTireSteam (vapeur blanche courte), M_RgTireDust
    (poussière ocre éclairée) et M_RgTireDebris (grains : mêmes formes, petits, sans grossir). Couleurs en linéaire."""
    ochre = (0.26, 0.17, 0.08)
    return (build_tire_emitter("M_RgTireSmoke", False, (0.57, 0.57, 0.57), (0.4, 1.6, 3.2), 0.8, (50, 90), 1.2, -0.0714)
            and build_tire_emitter("M_RgTireSteam", False, (0.89, 0.93, 1.0), (0.4, 1.3, 2.2), 0.3, (40, 70), 1.6, -0.1224)
            and build_tire_emitter("M_RgTireDust", True, ochre, (0.25, 1.5, 3.6), 0.28, (35, 80), 1.8, -0.0153)
            and build_tire_emitter("M_RgTireDebris", True, ochre, (1.0, 1.0, 1.0), 1.0, (2, 5), 0.5, 1.0))


def build_niagara_puff(name, lit):
    """Matériau des bouffées de NS_RgParticles (plan 81, contrat-niagara.md) : sprite face caméra, couleur et opacité de la
    particule Niagara (« Particle Color » : RGB teinte, A opacité calculée par l'émetteur), silhouette de bouffée tirée par
    le hasard de la particule, fondu de profondeur de 30 cm. lit : éclairé en volume ; sinon non éclairé (émission / exposition)."""
    m = rg.create_material(name, unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    if lit:
        m.set_editor_property("translucency_lighting_mode", unreal.TranslucencyLightingMode.TLM_VOLUMETRIC_NON_DIRECTIONAL)
    else:
        m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    m.set_editor_property("two_sided", True)
    color = rg.add(m, unreal.MaterialExpressionParticleColor, -1100, 0)
    random = rg.add(m, unreal.MaterialExpressionParticleRandom, -1100, 300)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1100, 600)
    opacity = rg.custom(m, NOISE + """float2 q = UV * 2.0 - 1.0;
float angle = Seed * 6.2831853;
float2 turned = float2(q.x * cos(angle) - q.y * sin(angle), q.x * sin(angle) + q.y * cos(angle));
float3 at = float3(turned * 2.4, Seed * 61.0);
float swirls = N.Fractal(at);
float detail = N.Fractal(at * 2.8 + float3(41.0, 0.0, 0.0));
float radius = length(q);
float silhouette = 1.0 - smoothstep(0.22, 0.89, radius - swirls * 0.44);
float edges = 1.0 - smoothstep(0.78, 1.0, radius);
float density = saturate(0.67 + swirls * 0.62 + detail * 0.23);
return Alpha * silhouette * edges * density;""", FLOAT1,
                        [("UV", uv, ""), ("Seed", random, ""), ("Alpha", color, "A")], x=-600, y=300)
    # Fondu de proximité réglable (ParticleSoftFade de MPC_RgWeather) : 0 sans fondu, 1 fondu de 30 cm.
    soft = rg.add(m, unreal.MaterialExpressionCollectionParameter, -800, 500)
    soft.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWeather"))
    soft.set_editor_property("parameter_name", "ParticleSoftFade")
    faded = depth_fade(m, opacity, 30.0, 300)
    gated = rg.custom(m, "return lerp(Plain, Faded, saturate(Soft));", FLOAT1,
                      [("Plain", opacity, ""), ("Faded", faded, ""), ("Soft", soft, "")], x=-100, y=400)
    rg.connect_property(gated, "", unreal.MaterialProperty.MP_OPACITY)
    if lit:
        rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
        specular = rg.add(m, unreal.MaterialExpressionConstant, -500, -200)
        specular.set_editor_property("r", 0.0)
        rg.connect_property(specular, "", unreal.MaterialProperty.MP_SPECULAR)
    else:
        exposure = rg.add(m, unreal.MaterialExpressionEyeAdaptation, -800, -100)
        emissive = rg.custom(m, "return Color.rgb * Luminance / max(Exposure, 1e-8);", FLOAT3,
                             [("Color", color, ""), ("Luminance", scalar(m, "Luminance", 1.0, -300), ""), ("Exposure", exposure, "")],
                             x=-500, y=-200)
        rg.connect_property(emissive, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    return rg.finish(m)


def build_niagara_grain():
    """Matériau des grains, plaques, mottes et lambeaux de NS_RgParticles : opaque, éclairé, couleur de la particule."""
    m = rg.create_material("M_RgNiagaraGrain", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_OPAQUE)
    m.set_editor_property("two_sided", True)
    color = rg.add(m, unreal.MaterialExpressionParticleColor, -500, 0)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rough = rg.add(m, unreal.MaterialExpressionConstant, -500, 200)
    rough.set_editor_property("r", 0.9)
    rg.connect_property(rough, "", unreal.MaterialProperty.MP_ROUGHNESS)
    return rg.finish(m)


def build_niagara_volume(name, rgb, extinction):
    """Volume hétérogène d'une bouffée de NS_RgParticles (plan 85, prompt 08, rendu de volume Niagara) : domaine Volume,
    évalué dans la boîte locale de la particule. Densité : boule déchirée par le bruit de la bouffée pris dans le monde (les
    bouffées voisines se fondent), extinction = Extinction (1/cm) × opacité de la particule × densité ; albédo = Albedo (linéaire).
    L'opacité du sprite (même calcul, émetteur) arrive par la rotation du volume autour de Z (Particles.VolumeRotation, angle
    (1 - opacité) × 90°), seule donnée par particule que le rendu de volume transmet au matériau ; sans rotation : opacité 1."""
    m = rg.create_material(name, unreal.MaterialDomain.MD_VOLUME)
    try:
        m.set_editor_property("used_with_heterogeneous_volumes", True)
    except Exception as e:  # noqa: BLE001
        rg.log(f"{name} erreur : usage volumes hétérogènes refusé ({e})")
        return False
    local = rg.add(m, unreal.MaterialExpressionLocalPosition, -1100, 0)
    world = rg.add(m, unreal.MaterialExpressionWorldPosition, -1100, 400)
    time = rg.add(m, unreal.MaterialExpressionTime, -1100, 600)
    # Boîte locale de l'élément dessiné (posée par le rendu des volumes hétérogènes dans les données de primitive).
    density = rg.custom(m, NOISE + """FPrimitiveSceneData Primitive = GetPrimitiveData(Parameters);
float3 Center = 0.5 * (Primitive.LocalObjectBoundsMin + Primitive.LocalObjectBoundsMax);
float3 Half = 0.5 * (Primitive.LocalObjectBoundsMax - Primitive.LocalObjectBoundsMin);
float3 q = (Local - Center) / max(Half, 1e-3);
float3 axis = DFToFloat3x3(Primitive.LocalToWorld)[0];
float alpha = saturate(1.0 - atan2(axis.y, axis.x) / 1.5707963);
float3 at = WorldCm / 90.0 + float3(0.31, 0.17, -0.23) * Time;
float swirls = N.Fractal(at);
float detail = N.Fractal(at * 2.8 + float3(41.0, 0.0, 0.0));
float radius = length(q);
float ball = 1.0 - smoothstep(0.25, 1.0, radius - swirls * 0.35);
return alpha * ball * saturate(0.67 + swirls * 0.62 + detail * 0.23);""", FLOAT1,
                        [("Local", local, ""), ("WorldCm", world, ""), ("Time", time, "")], x=-600, y=200)
    scale = scalar(m, "Extinction", extinction, 600)
    mult = rg.add(m, unreal.MaterialExpressionMultiply, -200, 300)
    rg.connect(density, "", mult, "A")
    rg.connect(scale, "", mult, "B")
    albedo = vector_param(m, "Albedo", (rgb[0], rgb[1], rgb[2], 1.0), -200)
    rg.connect_property(albedo, "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(mult, "", unreal.MaterialProperty.MP_SUBSURFACE_COLOR)
    return rg.finish(m)


def import_smoke_atlas():
    """T_RgSmokeFlipbook : atlas 8 x 8 de make_smoke_flipbook.py (RG normale, B épaisseur, A opacité ; données linéaires)."""
    destination, asset = "/Game/Generated/Textures", "T_RgSmokeFlipbook"
    task = unreal.AssetImportTask()
    task.set_editor_property("filename", os.path.join(os.path.dirname(os.path.abspath(__file__)), "textures", "smoke_flipbook.png"))
    task.set_editor_property("destination_path", destination)
    task.set_editor_property("destination_name", asset)
    task.set_editor_property("automated", True)
    task.set_editor_property("replace_existing", True)
    task.set_editor_property("save", False)
    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    texture = unreal.EditorAssetLibrary.load_asset(f"{destination}/{asset}")
    if not isinstance(texture, unreal.Texture2D):
        rg.log(f"{asset} erreur : import impossible")
        return None
    texture.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_BC7)
    texture.set_editor_property("srgb", False)
    unreal.EditorAssetLibrary.save_loaded_asset(texture)
    return texture


def weather_scalar(m, name, y):
    node = rg.add(m, unreal.MaterialExpressionCollectionParameter, -1100, y)
    node.set_editor_property("collection", unreal.load_asset(f"{rg.DOSSIER}/MPC_RgWeather"))
    node.set_editor_property("parameter_name", name)
    return node


def build_niagara_tire_smoke():
    """M_RgNiagaraTireSmoke : fumée des pneus (émetteur E_Smoke), éclairée par la scène. MPC_RgWeather : SmokeDetail
    0 silhouette fixe, 1 atlas animé selon l'âge, 2 atlas avec fondu entre images ; SmokeShading 0 sans relief,
    1 relief (normale de la bouffée), 2 relief et contre-jour (le soleil traverse les bords minces)."""
    atlas = import_smoke_atlas()
    if atlas is None:
        return False
    m = rg.create_material("M_RgNiagaraTireSmoke", unreal.MaterialDomain.MD_SURFACE)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("translucency_lighting_mode", unreal.TranslucencyLightingMode.TLM_VOLUMETRIC_DIRECTIONAL)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("used_with_niagara_sprites", True)
    color = rg.add(m, unreal.MaterialExpressionParticleColor, -1100, 0)
    random = rg.add(m, unreal.MaterialExpressionParticleRandom, -1100, 200)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1100, 400)
    age = rg.add(m, unreal.MaterialExpressionParticleRelativeTime, -1100, 500)
    texture = rg.add(m, unreal.MaterialExpressionTextureObject, -1100, 600)
    texture.set_editor_property("texture", atlas)
    texture.set_editor_property("sampler_type", unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR)
    detail = weather_scalar(m, "SmokeDetail", 800)
    shading = weather_scalar(m, "SmokeShading", 900)
    # puff : xy = normale dans le plan du sprite, z = épaisseur, w = opacité.
    puff = rg.custom(m, NOISE + """if (Detail < 0.5)
{
    float2 q = UV * 2.0 - 1.0;
    float angle = Seed * 6.2831853;
    float2 turned = float2(q.x * cos(angle) - q.y * sin(angle), q.x * sin(angle) + q.y * cos(angle));
    float3 at = float3(turned * 2.4, Seed * 61.0);
    float swirls = N.Fractal(at);
    float more = N.Fractal(at * 2.8 + float3(41.0, 0.0, 0.0));
    float radius = length(q);
    float shape = (1.0 - smoothstep(0.22, 0.89, radius - swirls * 0.44)) * (1.0 - smoothstep(0.78, 1.0, radius));
    return float4(q * 0.7, saturate(1.0 - radius), shape * saturate(0.67 + swirls * 0.62 + more * 0.23));
}
bool mirrored = frac(Seed * 5.31) > 0.5;
float2 local = float2(mirrored ? 1.0 - UV.x : UV.x, UV.y);
float at = saturate(Age) * 63.0;
float first = floor(at);
float2 cell = float2(fmod(first, 8.0), floor(first / 8.0));
float4 s = Texture2DSample(Atlas, AtlasSampler, (local + cell) / 8.0);
if (Detail > 1.5)
{
    float second = min(first + 1.0, 63.0);
    float2 next = float2(fmod(second, 8.0), floor(second / 8.0));
    s = lerp(s, Texture2DSample(Atlas, AtlasSampler, (local + next) / 8.0), at - first);
}
float2 n = s.rg * 2.0 - 1.0;
if (mirrored) n.x = -n.x;
return float4(n, s.b, s.a);""", unreal.CustomMaterialOutputType.CMOT_FLOAT4,
                     [("UV", uv, ""), ("Seed", random, ""), ("Age", age, ""), ("Atlas", texture, ""), ("Detail", detail, "")],
                     x=-600, y=400)
    opacity = rg.custom(m, "return saturate(Alpha * Puff.w) * saturate((Depth - 40.0) / 160.0);", FLOAT1,
                        [("Alpha", color, "A"), ("Puff", puff, ""),
                         ("Depth", rg.add(m, unreal.MaterialExpressionPixelDepth, -600, 700), "")], x=-300, y=400)
    faded = depth_fade(m, opacity, 60.0, 600)
    gated = rg.custom(m, "return lerp(Plain, Faded, saturate(Soft));", FLOAT1,
                      [("Plain", opacity, ""), ("Faded", faded, ""), ("Soft", weather_scalar(m, "ParticleSoftFade", 1000), "")],
                      x=-100, y=500)
    rg.connect_property(gated, "", unreal.MaterialProperty.MP_OPACITY)
    albedo = rg.custom(m, "return Color.rgb * 0.82;", FLOAT3, [("Color", color, "")], x=-300, y=-100)
    rg.connect_property(albedo, "", unreal.MaterialProperty.MP_BASE_COLOR)
    normal = rg.custom(m, """if (Shading < 0.5) return float3(0.0, 0.0, 1.0);
float2 n = Puff.xy;
return normalize(float3(n, sqrt(saturate(1.0 - dot(n, n))) + 0.05));""", FLOAT3,
                       [("Puff", puff, ""), ("Shading", shading, "")], x=-300, y=100)
    rg.connect_property(normal, "", unreal.MaterialProperty.MP_NORMAL)
    specular = rg.add(m, unreal.MaterialExpressionConstant, -300, -200)
    specular.set_editor_property("r", 0.0)
    rg.connect_property(specular, "", unreal.MaterialProperty.MP_SPECULAR)
    rough = rg.add(m, unreal.MaterialExpressionConstant, -300, -260)
    rough.set_editor_property("r", 1.0)
    rg.connect_property(rough, "", unreal.MaterialProperty.MP_ROUGHNESS)
    sun = rg.add(m, unreal.MaterialExpressionSkyAtmosphereLightDirection, -800, 1100)
    light = rg.add(m, unreal.MaterialExpressionSkyAtmosphereLightIlluminanceOnGround, -800, 1200)
    view = rg.add(m, unreal.MaterialExpressionCameraVectorWS, -800, 1300)
    glow = rg.custom(m, """if (Shading < 1.5) return float3(0.0, 0.0, 0.0);
float toward = pow(saturate(dot(-normalize(View), normalize(Sun))), 6.0);
return Color.rgb * Light.rgb * toward * (1.0 - 0.8 * Puff.z) * 0.18;""", FLOAT3,
                     [("Color", color, ""), ("Puff", puff, ""), ("Shading", shading, ""), ("Sun", sun, ""), ("Light", light, ""),
                      ("View", view, "")], x=-300, y=1100)
    rg.connect_property(glow, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    return rg.finish(m)


def build_niagara_materials():
    return (build_niagara_puff("M_RgNiagaraPuff", False) and build_niagara_puff("M_RgNiagaraPuffLit", True)
            and build_niagara_tire_smoke() and build_niagara_grain()
            and build_niagara_volume("M_RgNiagaraSmokeVolume", (0.57, 0.57, 0.57), 0.02)
            and build_niagara_volume("M_RgNiagaraDustVolume", (0.26, 0.17, 0.08), 0.01))


def build_all():
    return (build_quad() and build_function() and build_debug() and build_rain() and build_spray() and build_mist()
            and build_tire_emitters() and build_niagara_materials())
