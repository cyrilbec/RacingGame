"""Particules sans état (docs/plans/51-unreal-pluie/contrat-particules.md) : quad SM_RgQuad, fonction MF_RgParticle
(miroir de RacingParticles::Position) et matériau d'essai M_RgParticleDebug. build_all est appelé par build_materials.py.
"""
import unreal

import rg_materials as rg

MEL = unreal.MaterialEditingLibrary
MAILLAGES = "/Game/Generated/Meshes"
QUAD = "SM_RgQuad"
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
    mesh.add_material(None)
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
    ok = triangles == 2 and box.max.z >= BORNES_CM
    rg.log(f"{QUAD} {'ok' if ok else 'erreur'} triangles={triangles} borne_cm={box.max.z:.0f}")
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
    """MF_RgParticle(Trainee 1/s, Taille cm) : Decalage (WPO, quad face caméra), AgeRelatif (0 à 1) et Visible, ces deux
    dernières interpolées pour le pixel. Données d'instance : Origine (0-2), Vitesse (3-5), Naissance (6), Durée (7)."""
    fn = rg.create_function("MF_RgParticle")
    drag = function_input(fn, "Trainee", "SCALAR", 0, (0.0, 0.0, 0.0, 0.0), -700)
    size = function_input(fn, "Taille", "VECTOR2", 1, (5.0, 5.0, 0.0, 0.0), -550)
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
float3 gravity = float3(0.0, 0.0, -980.0);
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
                                 ("Size", size, "")], x=-600, y=0)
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


def build_all():
    return build_quad() and build_function() and build_debug()
