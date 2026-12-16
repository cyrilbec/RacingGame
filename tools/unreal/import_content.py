"""Import de la piste et de la voiture dans le projet Unreal (exécuté par UnrealEditor-Cmd, pythonscript).

Arguments : --stage <id> --vehicle <id> [<id>...]. Journal : lignes préfixées RG_IMPORT.
"""
import argparse
import json
import math
import os
import struct
import sys

import unreal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rg_grass as grass  # noqa: E402
import rg_ground_import as ground  # noqa: E402
import rg_look_import as look_import  # noqa: E402
import rg_polyhaven_import as polyhaven  # noqa: E402
import rg_ground_scan as scan_twins  # noqa: E402
import rg_scatter_import as scatter  # noqa: E402
import rg_scene  # noqa: E402
import rg_trackside_import as trackside  # noqa: E402
import rg_trackside_visuals as rg_ts_visuals  # noqa: E402
import rg_vegetation_import as vegetation  # noqa: E402
import rg_wildlife as wildlife  # noqa: E402

CONTENT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "content"))


def log(message):
    unreal.log("RG_IMPORT " + message)


def pipeline_asset(name, cls):
    path = f"/Game/Imported/{name}"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        return unreal.EditorAssetLibrary.load_asset(path), path
    return unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, "/Game/Imported", cls, None), path


def object_pipelines():
    """Voiture : un maillage statique par nœud, transformation du nœud conservée (rien n'est cuit dans les sommets).

    Une pile explicite remplace celle du projet : glTF puis maillages, matériaux (instances) et textures (dimensions quelconques)."""
    gltf, gltf_path = pipeline_asset("RacingGltfPipeline", unreal.InterchangeGLTFPipeline)
    assets, assets_path = pipeline_asset("RacingCarPipeline", unreal.InterchangeGenericAssetsPipeline)
    assets.set_editor_property("asset_type_sub_folders", True)
    assets.set_editor_property("scene_name_sub_folder", True)
    materials = assets.get_editor_property("material_pipeline")
    materials.set_editor_property("material_import", unreal.InterchangeMaterialImportOption.IMPORT_AS_MATERIAL_INSTANCES)
    materials.get_editor_property("texture_pipeline").set_editor_property("allow_non_power_of_two", True)
    props = assets.get_editor_property("common_meshes_properties")
    props.set_editor_property("bake_meshes", False)
    props.set_editor_property("bake_pivot_meshes", False)
    props.set_editor_property("force_all_mesh_as_type", unreal.InterchangeForceMeshType.IFMT_STATIC_MESH)
    for asset in (gltf, assets):
        unreal.EditorAssetLibrary.save_loaded_asset(asset)
    return [gltf_path, assets_path]


def damage_pipelines():
    """Nœuds à cibles de dégâts : un maillage squelettique à un seul os, cibles de morphing conservées ; ni matériau, ni
    texture (les emplacements reprennent ensuite les instances de l'import statique)."""
    gltf, gltf_path = pipeline_asset("RacingGltfPipeline", unreal.InterchangeGLTFPipeline)
    assets, assets_path = pipeline_asset("RacingDamagePipeline", unreal.InterchangeGenericAssetsPipeline)
    props = assets.get_editor_property("common_meshes_properties")
    props.set_editor_property("force_all_mesh_as_type", unreal.InterchangeForceMeshType.IFMT_SKELETAL_MESH)
    props.set_editor_property("single_bone_skeleton", True)
    meshes = assets.get_editor_property("mesh_pipeline")
    meshes.set_editor_property("import_static_meshes", False)
    meshes.set_editor_property("import_skeletal_meshes", True)
    meshes.set_editor_property("import_morph_targets", True)
    # Seuil par defaut (0,015 cm) : une cible aux deplacements plus petits disparait (EXT_Details001, dmg_frontLeft, 0,006 cm).
    meshes.set_editor_property("morph_threshold_position", 0.00001)
    meshes.set_editor_property("create_physics_asset", False)
    materials = assets.get_editor_property("material_pipeline")
    materials.set_editor_property("import_materials", False)
    materials.get_editor_property("texture_pipeline").set_editor_property("import_textures", False)
    assets.get_editor_property("animation_pipeline").set_editor_property("import_animations", False)
    for asset in (gltf, assets):
        unreal.EditorAssetLibrary.save_loaded_asset(asset)
    return [gltf_path, assets_path]


def import_with_pipeline(glb, destination, pipeline_paths):
    """Interchange avec une pile de pipelines explicite (AssetImportTask ignore `options` pour les GLB)."""
    manager = unreal.InterchangeManager.get_interchange_manager_scripted()
    params = unreal.ImportAssetParameters()
    params.set_editor_property("is_automated", True)
    params.set_editor_property("replace_existing", True)
    for path in pipeline_paths:
        params.get_editor_property("override_pipelines").append(unreal.SoftObjectPath(path))
    result = manager.import_asset(destination, manager.create_source_data(glb), params)
    paths = [o.get_path_name() for o in result]
    unreal.EditorAssetLibrary.save_directory(destination, only_if_is_dirty=False)
    log(f"{os.path.basename(glb)} : {len(paths)} objets importés (pile explicite)")
    return paths


def import_glb(glb, destination, pipeline=None):
    if pipeline is not None:
        return import_with_pipeline(glb, destination, pipeline)
    task = unreal.AssetImportTask()
    task.set_editor_property("filename", glb)
    task.set_editor_property("destination_path", destination)
    task.set_editor_property("automated", True)
    task.set_editor_property("replace_existing", True)
    task.set_editor_property("save", True)
    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    assets = [a for a in task.get_editor_property("imported_object_paths")]
    log(f"{os.path.basename(glb)} : {len(assets)} objets importés")
    return assets


def stage_glb(scene):
    """Scène visuelle de la piste : chemin publié par l'hôte (visualModel de la description), relatif au contenu."""
    return os.path.join(CONTENT, rg_scene.visual_model(scene))


def vehicle_glb(vehicle):
    """Modèle glTF de la voiture : chemin publié par l'hôte (visualModel de la description), relatif au contenu."""
    return os.path.join(CONTENT, rg_scene.visual_model(rg_scene.describe_vehicle(vehicle)))


LIVERY_COLOR_PARAMETERS = ("BaseColorMap", "BaseColorTexture")   # maître glTF d'Interchange (PBRSurfaceMaterial_MR), puis maîtres du jeu
LIVERY_WEIGHT_PARAMETER = "BaseColorMapWeight"


def import_liveries(vehicle):
    """Livrées du véhicule (liveries de la description publiée par l'hôte) : une texture par livrée dans /Game/Imported/Vehicles/<id>/Liveries/<livrée>,
    lue à l'exécution par ARacingCarPawn (identifiant de la livrée choisie : rg_vehicle_visual_info.livery_id). L'instance du matériau désigné reçoit la
    texture de la livrée par défaut, qui est celle du modèle. Retourne le nombre de textures importées (0 sans livrées)."""
    block = rg_scene.liveries(rg_scene.describe_vehicle(vehicle))
    if block is None:
        return 0
    destination = f"/Game/Imported/Vehicles/{vehicle}/Liveries"
    textures = {}
    for item in block["items"]:
        source = os.path.join(CONTENT, item["texture"])
        if not os.path.exists(source):
            log(f"livree {vehicle}:{item['id']} : {source} absent")
            continue
        task = unreal.AssetImportTask()
        task.set_editor_property("filename", source)
        task.set_editor_property("destination_path", destination)
        task.set_editor_property("destination_name", item["id"])
        task.set_editor_property("automated", True)
        task.set_editor_property("replace_existing", True)
        task.set_editor_property("save", False)
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
        texture = unreal.EditorAssetLibrary.load_asset(f"{destination}/{item['id']}")
        if not isinstance(texture, unreal.Texture2D):
            log(f"livree {vehicle}:{item['id']} : import impossible")
            continue
        texture.set_editor_property("srgb", True)
        texture.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_DEFAULT)
        texture.set_editor_property("flip_green_channel", False)
        unreal.EditorAssetLibrary.save_loaded_asset(texture)
        textures[item["id"]] = texture
    root = mesh_asset_folder(f"/Game/Imported/Vehicles/{vehicle}")
    instance = unreal.EditorAssetLibrary.load_asset(f"{root}/Materials/{block['material']}")
    applied = "instance absente"
    base = textures.get(block["default"])
    if instance is not None and base is not None:
        mel = unreal.MaterialEditingLibrary
        parent = instance.get_editor_property("parent")
        names = {str(n) for n in mel.get_texture_parameter_names(parent)} if parent else set()
        parameter = next((p for p in LIVERY_COLOR_PARAMETERS if p in names), None)
        if parameter is None:
            applied = f"aucun parametre de texture parmi {LIVERY_COLOR_PARAMETERS} (parent {parent.get_name() if parent else None})"
        else:
            mel.set_material_instance_texture_parameter_value(instance, parameter, base)
            if LIVERY_WEIGHT_PARAMETER in {str(n) for n in mel.get_scalar_parameter_names(parent)}:
                mel.set_material_instance_scalar_parameter_value(instance, LIVERY_WEIGHT_PARAMETER, 1.0)
            unreal.EditorAssetLibrary.save_loaded_asset(instance)
            applied = f"{parameter} = {block['default']}"
    log(f"livrees {vehicle} : {len(textures)}/{len(block['items'])} textures, materiau {block['material']} : {applied}")
    return len(textures)


def import_keychain(vehicle):
    """Peluche de la voiture (keychain de la description publiée par l'hôte, rg_scene.describe_vehicle ; chemin relatif au dossier de la voiture) ; rien si absente ou désactivée.

    Dossier d'import hors de Vehicles/ : vehicle_static_meshes et check_vehicle ne le parcourent pas. Retourne le dossier ou None."""
    folder = os.path.join(CONTENT, "vehicles", vehicle)
    model = rg_scene.keychain(rg_scene.describe_vehicle(vehicle))
    if model is None:
        return None
    glb = os.path.join(folder, model)
    destination = f"/Game/Imported/VehicleProps/{vehicle}/{os.path.splitext(os.path.basename(glb))[0]}"
    paths = import_glb(glb, destination, object_pipelines())
    log(f"keychain {vehicle} : {len(paths)} objets")
    # Manifeste lu par ARacingCarPawn (comme nodes.json) : maillages statiques de la peluche, tous à l'identité dans le repère de leur GLB.
    meshes = [p for p in paths if isinstance(unreal.EditorAssetLibrary.load_asset(p.split(".")[0]), unreal.StaticMesh)]
    outdir = os.path.join(unreal.Paths.project_content_dir(), "Imported", "Vehicles", vehicle)
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, "keychain.json"), "w", encoding="utf-8") as f:
        json.dump({"format": 1, "meshes": meshes}, f, indent=1)
    log(f"keychain {vehicle} : {len(meshes)} maillages dans keychain.json")
    return destination


def build_map(stage, objects, trees, herbe, look, side=None, hidden=frozenset(), scattered=None, birds=()):
    """look : vocabulaire de la description (rg_look_import.StageLook) : détail complet, ombres, lumières, vent, jets d'eau ;
    trees : (description de la spéciale, modèles importés) d'une spéciale à arbres 3D, sinon None ; herbe : résultat de grass.prepare ;
    side : (description, modèles du bord de piste) ou None ; hidden : noms d'assets des nœuds du rôle hiddenNodes de la description (maillages en double), sans acteur ;
    birds : espèces importées (rg_wildlife.import_species), aucun acteur si vide."""
    name = "".join(p.capitalize() for p in stage.split("_")[:1])
    path = f"/Game/Maps/{name}"
    unreal.EditorAssetLibrary.make_directory("/Game/Maps")
    level_system = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
    actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        # Relance : la carte existe, on la vide plutôt que de la recréer.
        level_system.load_level(path)
        for actor in actors.get_all_level_actors():
            actors.destroy_actor(actor)
    else:
        level_system.new_level(path)
    meshes = [unreal.EditorAssetLibrary.load_asset(p) for p in objects]
    meshes = [m for m in meshes if isinstance(m, unreal.StaticMesh)]
    if not meshes:
        # L'import peut ne rien rendre (contenu déjà présent) : on prend les maillages du dossier de la piste.
        found = [unreal.EditorAssetLibrary.load_asset(p) for p in unreal.EditorAssetLibrary.list_assets(f"/Game/Imported/Stages/{stage}", recursive=True)
                 if "/Vegetation/" not in p]
        meshes = [m for m in found if isinstance(m, unreal.StaticMesh)]
    placed, masked = 0, 0
    counts = {"nanite": 0, "nonNanite": 0}
    replaced = {ground.nom_asset(n) for n in trees[0]["replacedMaterials"]} if trees else set()
    for mesh in meshes:
        body = mesh.get_editor_property("body_setup")
        if body:
            body.set_editor_property("collision_trace_flag", unreal.CollisionTraceFlag.CTF_USE_COMPLEX_AS_SIMPLE)
        nanite = configure_stage_mesh(mesh)
        if look.finish_mesh(mesh):
            nanite = False
        counts["nanite" if nanite else "nonNanite"] += 1
        unreal.EditorAssetLibrary.save_loaded_asset(mesh)
        if mesh.get_name() in hidden:
            continue  # rôle hiddenNodes : nœud masqué comme sous Godot, jamais placé
        hit, slots = vegetation.card_slots(mesh, replaced)
        if hit and hit == slots:
            masked += 1  # cartes d'arbres remplacées par les arbres 3D : pas d'acteur
            continue
        if hit:
            log(f"vegetation cartes non masquées (maillage mixte) : {mesh.get_name()} {hit}/{slots}")
        actor = actors.spawn_actor_from_class(unreal.StaticMeshActor, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 90))
        if actor is not None:
            actor.static_mesh_component.set_static_mesh(mesh)
            look.finish_actor(actor.static_mesh_component, mesh)
            placed += 1
    look.lights(actors)
    look.emitters(actors)
    report = None
    if trees:
        log(f"vegetation cartes_masquees={masked}")
        report = vegetation.place(actors, trees[0]["plants"], trees[1], to_unreal)
        report["maskedCardMeshes"] = masked
    blades = grass.place(actors, *herbe)
    # Bord de piste et rubans de la description (side = (description, modèles de bord de piste)) ; clés absentes : rien.
    edge = None
    if side:
        scene_side, models_side = side
        edge = {"trackside": trackside.place(actors, scene_side["trackside"], models_side, to_unreal) if scene_side["trackside"] else None,
                "ribbons": trackside.place_ribbons(actors, scene_side["ribbons"], to_unreal) if scene_side["ribbons"] else None}
    flock = wildlife.place(actors, birds)
    scatter_report = scatter.place(actors, *scattered) if scattered else None
    level_system.save_current_level()
    log(f"carte {path} : {len(meshes)} maillages, {placed} acteurs placés")
    log(f"RG_IMPORT rendu {stage} : maillages={len(meshes)} nanite={counts['nanite']} sans_nanite={counts['nonNanite']}")
    return {"meshes": len(meshes), "nanite": counts["nanite"], "nonNanite": counts["nonNanite"], "vegetation": report, "grass": blades, "trackside": edge, "scatter": scatter_report, "wildlife": flock}


def configure_stage_mesh(mesh):
    """Nanite (opaque seulement, repli sans réduction) et 32 cartes Lumen ; renvoie True si Nanite est activé."""
    lib = unreal.EditorStaticMeshLibrary
    build = lib.get_lod_build_settings(mesh, 0)
    if isinstance(build, tuple):
        build = build[-1]
    build.set_editor_property("max_lumen_mesh_cards", 32)
    lib.set_lod_build_settings(mesh, 0, build)
    opaque = all(m is not None and m.get_blend_mode() == unreal.BlendMode.BLEND_OPAQUE for m in (sm.material_interface for sm in mesh.get_editor_property("static_materials"))) and mesh.get_editor_property("static_materials")
    nanite = mesh.get_editor_property("nanite_settings")
    nanite.set_editor_property("enabled", bool(opaque))
    if opaque:
        nanite.set_editor_property("fallback_percent_triangles", 1.0)
        nanite.set_editor_property("fallback_relative_error", 0.0)
    mesh.set_editor_property("nanite_settings", nanite)
    return bool(opaque)


def load_gltf(glb):
    with open(glb, "rb") as f:
        f.read(12)
        size = int.from_bytes(f.read(4), "little")
        f.read(4)
        return json.loads(f.read(size))


def load_gltf_bin(glb):
    """Bloc binaire du GLB (second morceau)."""
    with open(glb, "rb") as f:
        f.read(12)
        size = int.from_bytes(f.read(4), "little")
        f.read(4 + size)
        length = int.from_bytes(f.read(4), "little")
        f.read(4)
        return f.read(length)


def damage_targets(doc, node):
    """Noms des cibles dmg_<zone> du maillage d'un nœud glTF (extras.targetNames), liste vide sans elles."""
    if "mesh" not in node:
        return []
    mesh = doc["meshes"][node["mesh"]]
    if not any(p.get("targets") for p in mesh["primitives"]):
        return []
    return [n for n in mesh.get("extras", {}).get("targetNames", []) if n.startswith("dmg_")]


def write_node_glb(doc, binary, node, path):
    """GLB d'un seul nœud, à l'origine : son maillage, ses cibles et le nom de ses matériaux, rien d'autre. Le maillage
    importé reste ainsi dans le repère local du nœud, comme les maillages statiques (bake_meshes faux)."""
    source = doc["meshes"][node["mesh"]]
    views, accessors, materials, blob = [], [], [], bytearray()
    view_map, accessor_map, material_map = {}, {}, {}

    def view(i):
        if i not in view_map:
            old = doc["bufferViews"][i]
            start = old.get("byteOffset", 0)
            blob.extend(b"\0" * (-len(blob) % 4))
            new = {k: v for k, v in old.items() if k in ("byteLength", "byteStride", "target")}
            new.update(buffer=0, byteOffset=len(blob))
            blob.extend(binary[start:start + old["byteLength"]])
            view_map[i] = len(views)
            views.append(new)
        return view_map[i]

    def accessor(i):
        if i not in accessor_map:
            new = json.loads(json.dumps(doc["accessors"][i]))
            if "bufferView" in new:
                new["bufferView"] = view(new["bufferView"])
            for part in ("indices", "values"):
                if "sparse" in new:
                    new["sparse"][part]["bufferView"] = view(new["sparse"][part]["bufferView"])
            accessor_map[i] = len(accessors)
            accessors.append(new)
        return accessor_map[i]

    primitives = []
    for old in source["primitives"]:
        new = {"attributes": {k: accessor(v) for k, v in old["attributes"].items()},
               "targets": [{k: accessor(v) for k, v in t.items()} for t in old.get("targets", [])]}
        if "mode" in old:
            new["mode"] = old["mode"]
        if "indices" in old:
            new["indices"] = accessor(old["indices"])
        if "material" in old:
            if old["material"] not in material_map:
                material_map[old["material"]] = len(materials)
                materials.append({"name": doc["materials"][old["material"]].get("name", f"material{old['material']}")})
            new["material"] = material_map[old["material"]]
        primitives.append(new)
    name = source.get("name") or node.get("name")
    out = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"name": name, "mesh": 0}],
           "meshes": [{"name": name, "primitives": primitives, "extras": source.get("extras", {})}],
           "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(blob)}]}
    if materials:
        out["materials"] = materials
    text = json.dumps(out).encode("utf-8")
    text += b" " * (-len(text) % 4)
    blob.extend(b"\0" * (-len(blob) % 4))
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(blob)))
        f.write(struct.pack("<I4s", len(text), b"JSON") + text)
        f.write(struct.pack("<I4s", len(blob), b"BIN\0") + bytes(blob))


def import_damage_meshes(vehicle, glb):
    """Nœuds dont le maillage porte des cibles dmg_<zone> : import squelettique, un GLB temporaire par nœud (Saved/RgDamage).
    Les emplacements de matériau reprennent ceux du maillage statique du même nœud. Rend {indice du nœud glTF : chemin d'objet}.
    Journal : RG_IMPORT degats noeud=<n> cibles=<liste>. Cibles perdues : exception."""
    doc, binary = load_gltf(glb), load_gltf_bin(glb)
    folder = mesh_asset_folder(f"/Game/Imported/Vehicles/{vehicle}")
    wanted = [(i, n) for i, n in enumerate(doc["nodes"]) if damage_targets(doc, n) and not invisible_mesh(doc, n["mesh"])]
    workdir = os.path.join(unreal.Paths.project_saved_dir(), "RgDamage", vehicle)
    os.makedirs(workdir, exist_ok=True)
    pipelines = damage_pipelines() if wanted else None
    out = {}
    for i, node in wanted:
        label = node.get("name", f"node{i}")
        expected = damage_targets(doc, node)
        path = os.path.join(workdir, f"n{i}.glb")
        write_node_glb(doc, binary, node, path)
        imported = import_with_pipeline(path, f"/Game/Imported/Vehicles/{vehicle}/Damage/n{i}", pipelines)
        loaded = [unreal.load_object(None, p) for p in imported]
        meshes = [a for a in loaded if isinstance(a, unreal.SkeletalMesh)]
        if len(meshes) != 1:
            raise RuntimeError(f"degats noeud={label} : {len(meshes)} maillage squelettique")
        mesh = meshes[0]
        targets = [t.get_name() for t in mesh.get_editor_property("morph_targets")]
        lost = [t for t in expected if t not in targets]
        if lost:
            raise RuntimeError(f"degats noeud={label} : cibles de morphing non importees {lost} (obtenues {targets})")
        source = mesh_object_path(folder, doc, node)
        static = unreal.EditorAssetLibrary.load_asset(source) if source else None
        if static is None:
            raise RuntimeError(f"degats noeud={label} : maillage statique introuvable pour les materiaux")
        originals = static.get_editor_property("static_materials")
        by_name = {str(m.material_slot_name): m.material_interface for m in originals}
        slots = mesh.get_editor_property("materials")
        for k, slot in enumerate(slots):
            material = by_name.get(str(slot.material_slot_name)) or originals[min(k, len(originals) - 1)].material_interface
            slot.set_editor_property("material_interface", material)
            slots[k] = slot
        mesh.set_editor_property("materials", slots)
        unreal.EditorAssetLibrary.save_directory(f"/Game/Imported/Vehicles/{vehicle}/Damage/n{i}", only_if_is_dirty=False)
        out[i] = mesh.get_path_name()
        log(f"degats noeud={label} cibles={','.join(targets)}")
    log(f"degats {vehicle} : {len(out)} noeuds squelettiques")
    return out


def to_unreal(p):
    """Point glTF (x, y, z) en mètres -> Unreal 100 * (-z, x, y) en cm."""
    return (-100 * p[2], 100 * p[0], 100 * p[1])


def mat_mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def local_matrix(n):
    if "matrix" in n:
        m = n["matrix"]
        return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    x, y, z, w = n.get("rotation", [0, 0, 0, 1])
    sx, sy, sz = n.get("scale", [1, 1, 1])
    t = n.get("translation", [0, 0, 0])
    return [[(1 - 2 * (y * y + z * z)) * sx, 2 * (x * y - z * w) * sy, 2 * (x * z + y * w) * sz, t[0]],
            [2 * (x * y + z * w) * sx, (1 - 2 * (x * x + z * z)) * sy, 2 * (y * z - x * w) * sz, t[1]],
            [2 * (x * z - y * w) * sx, 2 * (y * z + x * w) * sy, (1 - 2 * (x * x + y * y)) * sz, t[2]],
            [0, 0, 0, 1]]


def world_matrices(doc):
    nodes = doc["nodes"]
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    cache = {}

    def world(i):
        if i not in cache:
            local = local_matrix(nodes[i])
            cache[i] = mat_mul(world(parent[i]), local) if i in parent else local
        return cache[i]

    return world


def apply(m, p):
    return tuple(sum(m[r][c] * p[c] for c in range(3)) + m[r][3] for r in range(3))


def gltf_corners(doc, node_index, world):
    """Huit coins de la boîte locale du maillage du nœud, en repère Unreal (cm) après transformation monde."""
    acc = [doc["accessors"][pr["attributes"]["POSITION"]] for pr in doc["meshes"][doc["nodes"][node_index]["mesh"]]["primitives"]]
    lo = [min(a["min"][i] for a in acc) for i in range(3)]
    hi = [max(a["max"][i] for a in acc) for i in range(3)]
    m = world(node_index)
    return [to_unreal(apply(m, (x, y, z))) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]


def unreal_corners(mesh, transform=None):
    if isinstance(mesh, unreal.SkeletalMesh):
        bounds = mesh.get_imported_bounds()
        low, high = bounds.origin - bounds.box_extent, bounds.origin + bounds.box_extent
    else:
        box = mesh.get_bounding_box()
        low, high = box.min, box.max
    pts = [unreal.Vector(x, y, z) for x in (low.x, high.x) for y in (low.y, high.y) for z in (low.z, high.z)]
    if transform is not None:
        pts = [transform.transform_location(p) for p in pts]
    return [(p.x, p.y, p.z) for p in pts]


def corner_gap(expected, actual):
    """Plus grand écart (cm) entre chaque coin attendu et le coin réel le plus proche."""
    return max(min(math.dist(e, a) for a in actual) for e in expected)


def find_asset(folder, name):
    # Interchange remplace le point d'un nom glTF (mesh_0_113.001) par un tiret bas (mesh_0_113_001).
    for candidate in dict.fromkeys((name, name.replace(".", "_"))):
        for sub in ("StaticMeshes", "SkeletalMeshes"):
            path = f"{folder}/{sub}/{candidate}"
            if unreal.EditorAssetLibrary.does_asset_exist(path):
                return path
    return None


def mesh_asset_folder(vehicle_or_stage_path):
    hits = [h for h in unreal.EditorAssetLibrary.list_assets(vehicle_or_stage_path, recursive=True, include_folder=False)
            if "/Vegetation/" not in h]
    for h in hits:
        if "/StaticMeshes/" in h:
            return h.split("/StaticMeshes/")[0]
    return vehicle_or_stage_path


STAGE_YAW = unreal.Transform(unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 90), unreal.Vector(1, 1, 1))


def check_stage(stage, glb):
    """Maillages importés de la piste (placés à l'origine, lacet +90) contre les maillages du GLB.

    Interchange nomme les assets autrement que le GLB : chaque maillage importé est comparé à tous les maillages attendus
    et retient le plus proche ; un écart nul prouve le repère."""
    doc = load_gltf(glb)
    world = world_matrices(doc)
    expected = [gltf_corners(doc, i, world) for i, n in enumerate(doc["nodes"])
                if "mesh" in n and doc["meshes"][n["mesh"]]["primitives"]]
    folder = mesh_asset_folder(f"/Game/Imported/Stages/{stage}")
    assets = unreal.EditorAssetLibrary.list_assets(folder + "/StaticMeshes", recursive=False, include_folder=False)[:24]
    worst, first = 0.0, None
    for path in assets:
        actual = unreal_corners(unreal.EditorAssetLibrary.load_asset(path), STAGE_YAW)
        gap = min(corner_gap(e, actual) for e in expected)
        first = first or {"asset": path, "gapCm": gap}
        worst = max(worst, gap)
    log(f"repère piste : {len(assets)} maillages, écart max {worst:.3f} cm")
    return {"checked": len(assets), "worstGapCm": worst, "first": first}


def mesh_object_path(folder, doc, node):
    for name in (doc["meshes"][node["mesh"]].get("name"), node.get("name")):
        path = find_asset(folder, name) if name else None
        if path:
            return f"{path}.{path.rsplit('/', 1)[1]}"
    return None


YAW90 = [0.0, 0.0, math.sqrt(0.5), math.sqrt(0.5)]


def quat_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return [aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
            aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz]


def invisible_mesh(doc, mesh_index):
    """Vrai si chaque primitive du maillage est entièrement rejetée en glTF : MASK dont l'alpha de baseColorFactor est sous
    alphaCutoff (la texture ne peut que le réduire). Cas des quads repères PHISICS_DASH* : Interchange les rendrait opaques."""
    def discarded(primitive):
        if "material" not in primitive:
            return False
        material = doc["materials"][primitive["material"]]
        alpha = material.get("pbrMetallicRoughness", {}).get("baseColorFactor", [1, 1, 1, 1])[3]
        return material.get("alphaMode") == "MASK" and alpha < material.get("alphaCutoff", 0.5)
    return all(discarded(p) for p in doc["meshes"][mesh_index]["primitives"])


NODES_FORMAT = 2  # lu par prepare.ps1 : un nodes.json plus ancien est à réimporter


def vehicle_static_meshes(vehicle):
    """Maillages statiques du dossier de la voiture (jamais ceux d'une piste)."""
    meshes = []
    for path in unreal.EditorAssetLibrary.list_assets(f"/Game/Imported/Vehicles/{vehicle}", recursive=True, include_folder=False):
        mesh = unreal.EditorAssetLibrary.load_asset(path)
        if isinstance(mesh, unreal.StaticMesh):
            meshes.append(mesh)
    return meshes


def configure_vehicle_meshes(vehicle):
    """Nanite seulement pour les maillages entièrement opaques (vitres et optiques translucides : hors Nanite) et 32 cartes Lumen."""
    meshes = vehicle_static_meshes(vehicle)
    for mesh in meshes:
        configure_stage_mesh(mesh)
        unreal.EditorAssetLibrary.save_loaded_asset(mesh)
    return meshes


def log_vehicle_lods(vehicle, meshes, doc):
    """RG_IMPORT voiture_lod : Nanite et hors Nanite comptés à part.

    Pour un maillage Nanite, get_num_triangles(0) rend le repli (non la géométrie) : il est compté à part (repli_nanite).
    La géométrie réelle est celle du GLB (gltf_triangles) ; triangles_hors_nanite est la géométrie LOD0 réelle des maillages hors Nanite."""
    nanite, other = [], []
    for mesh in meshes:
        enabled = mesh.get_editor_property("nanite_settings").get_editor_property("enabled")
        (nanite if enabled else other).append(mesh)
    fallback = sum(m.get_num_triangles(0) for m in nanite)
    real_other = sum(m.get_num_triangles(0) for m in other)
    lods = max((m.get_num_lods() for m in meshes), default=0)
    accessors = doc.get("accessors", [])
    gltf = sum(accessors[p["indices"]]["count"] // 3 for mesh in doc.get("meshes", []) for p in mesh["primitives"]
               if "indices" in p and p.get("mode", 4) == 4)
    log(f"RG_IMPORT voiture_lod {vehicle} : maillages={len(meshes)} nanite={len(nanite)} sans_nanite={len(other)} "
        f"niveaux_max={lods} triangles_hors_nanite_lod0={real_other} repli_nanite_lod0={fallback} (repli, pas la géométrie réelle) "
        f"gltf_triangles={gltf}")


def node_trs(n):
    """Translation, rotation (x, y, z, w) et échelle d'un nœud glTF, qu'il porte TRS ou une matrice (les GLB exportés par Blender en ont)."""
    if "matrix" not in n:
        return n.get("translation", [0, 0, 0]), n.get("rotation", [0, 0, 0, 1]), n.get("scale", [1, 1, 1])
    m = local_matrix(n)
    s = [math.sqrt(sum(m[r][c] ** 2 for r in range(3))) or 1.0 for c in range(3)]
    det = (m[0][0] * (m[1][1] * m[2][2] - m[1][2] * m[2][1]) - m[0][1] * (m[1][0] * m[2][2] - m[1][2] * m[2][0])
           + m[0][2] * (m[1][0] * m[2][1] - m[1][1] * m[2][0]))
    if det < 0:
        s[0] = -s[0]
    r = [[m[i][c] / s[c] for c in range(3)] for i in range(3)]
    tr = r[0][0] + r[1][1] + r[2][2]
    if tr > 0:
        k = math.sqrt(tr + 1) * 2
        q = [(r[2][1] - r[1][2]) / k, (r[0][2] - r[2][0]) / k, (r[1][0] - r[0][1]) / k, k / 4]
    elif r[0][0] > r[1][1] and r[0][0] > r[2][2]:
        k = math.sqrt(1 + r[0][0] - r[1][1] - r[2][2]) * 2
        q = [k / 4, (r[0][1] + r[1][0]) / k, (r[0][2] + r[2][0]) / k, (r[2][1] - r[1][2]) / k]
    elif r[1][1] > r[2][2]:
        k = math.sqrt(1 + r[1][1] - r[0][0] - r[2][2]) * 2
        q = [(r[0][1] + r[1][0]) / k, k / 4, (r[1][2] + r[2][1]) / k, (r[0][2] - r[2][0]) / k]
    else:
        k = math.sqrt(1 + r[2][2] - r[0][0] - r[1][1]) * 2
        q = [(r[0][2] + r[2][0]) / k, (r[1][2] + r[2][1]) / k, k / 4, (r[1][0] - r[0][1]) / k]
    return [m[0][3], m[1][3], m[2][3]], q, s


def write_nodes(vehicle, glb, damage):
    """Manifeste nodes.json lu dans le GLB : repère glTF (x, y, z) m -> Unreal 100*(-z, x, y) cm.

    damage : maillages squelettiques (indice du nœud glTF -> chemin), voir import_damage_meshes."""
    doc = load_gltf(glb)
    folder = mesh_asset_folder(f"/Game/Imported/Vehicles/{vehicle}")
    nodes = doc["nodes"]
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}

    # Interchange place un point glTF (x, y, z) en (x, z, y) (miroir, det -1) : les maillages importés sont dans ce repère.
    # Les nœuds sont écrits dans le même repère ; la rotation de lacet de +90 degrés qui amène ce repère à celui du contrat
    # (-z, x, y) est appliquée aux nœuds racines seulement (vehicleRootTransform).
    # L'axe d'une rotation change comme un pseudo-vecteur sous un miroir : (-x, -z, -y).
    out, hidden = [], 0
    for i, n in enumerate(nodes):
        visible = "mesh" in n and not invisible_mesh(doc, n["mesh"])
        hidden += "mesh" in n and not visible
        t, r, s = node_trs(n)
        entry = {
            "name": n.get("name", f"node{i}"),
            "parent": nodes[parent[i]].get("name", f"node{parent[i]}") if i in parent else None,
            "translation": [100 * t[0], 100 * t[2], 100 * t[1]],
            "rotation": [-r[0], -r[2], -r[1], r[3]],
            "scale": [s[0], s[2], s[1]],
            "mesh": damage.get(i) or (mesh_object_path(folder, doc, n) if visible else None),
            "kind": "skeletal" if i in damage else "static",
        }
        if entry["parent"] is None:
            entry["translation"] = [-entry["translation"][1], entry["translation"][0], entry["translation"][2]]
            entry["rotation"] = quat_mul(YAW90, entry["rotation"])
        out.append(entry)
    outdir = os.path.join(unreal.Paths.project_content_dir(), "Imported", "Vehicles", vehicle)
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, "nodes.json"), "w", encoding="utf-8") as f:
        json.dump({"format": NODES_FORMAT, "nodes": out}, f, indent=1)
    log(f"nodes.json : {len(out)} noeuds, {hidden} maillages invisibles (glTF MASK sous le seuil) non poses")
    return out, doc


def chain_transform(out, index_by_name, i):
    n = out[i]
    t = unreal.Transform(unreal.Vector(*n["translation"]), unreal.Quat(*n["rotation"]).rotator(), unreal.Vector(*n["scale"]))
    if n["parent"] is None:
        return t
    return t.multiply(chain_transform(out, index_by_name, index_by_name[n["parent"]]))


def check_vehicle(out, doc):
    """Roues avant et maillages de la voiture : nodes.json composé contre la formule du contrat appliquée au GLB."""
    world = world_matrices(doc)
    names = {}
    for i, n in enumerate(out):
        names.setdefault(n["name"], i)
    wheels = {}
    for name in ("WheelFrontLeft", "WheelFrontRight"):
        i = names[name]
        expected = to_unreal(apply(world(i), (0, 0, 0)))
        got = chain_transform(out, names, i).translation
        wheels[name] = math.dist(expected, (got.x, got.y, got.z))
    worst, checked, skeletal = 0.0, 0, 0
    for i, n in enumerate(out):
        if not n["mesh"]:
            continue
        if n["kind"] == "skeletal":
            mesh = unreal.load_object(None, n["mesh"])
            skeletal += 1
        elif "/StaticMeshes/" in n["mesh"]:
            mesh = unreal.EditorAssetLibrary.load_asset(n["mesh"])
        else:
            continue
        gap = corner_gap(gltf_corners(doc, i, world), unreal_corners(mesh, chain_transform(out, names, i)))
        if gap > 1 and checked < 5:
            log(f"DEBUG car {n['name']} {n['mesh']} gap {gap:.1f} s={n['scale']}")
        worst, checked = max(worst, gap), checked + 1
    log(f"repère voiture : roues {wheels}, {checked} maillages dont {skeletal} squelettiques, écart max {worst:.3f} cm")
    return {"wheelGapCm": wheels, "meshesChecked": checked, "skeletalChecked": skeletal, "meshWorstGapCm": worst}


CAR_MASTERS = {
    "paint": "M_RgCarPaint", "carbon": "M_RgCarCarbon", "metal": "M_RgCarMetal", "rim": "M_RgCarRim",
    "brakeDisc": "M_RgCarDisc", "glass": "M_RgCarGlass", "lampLens": "M_RgCarLens", "trim": "M_RgCarTrim",
    "tire": "M_RgCarTire",   # rôle ajouté à l'import : matériaux des pneus déformés publiés par l'hôte (plan 71, prompt 05)
}
CAR_TEXTURE_SLOTS = {
    "baseColorTexture": "BaseColorTexture", "metallicRoughnessTexture": "MetallicRoughnessTexture",
    "normalTexture": "NormalTexture", "emissiveTexture": "EmissiveTexture", "occlusionTexture": "OcclusionTexture",
}


def cabin_only_materials(doc, cabin_paths, roles):
    """Matériaux opaques sans rôle dont tous les usages sont sous les nœuds de l'habitacle publiés par l'hôte (cabinNodes : dernier segment du chemin
    de la scène du modèle = nom du nœud glTF) : ils ne paraissent que dans l'habitacle, l'extérieur de la voiture n'en dépend pas."""
    nodes = doc.get("nodes", [])
    names = {p.rsplit("/", 1)[-1] for p in cabin_paths}
    inside = set()
    stack = [i for i, n in enumerate(nodes) if n.get("name") in names]
    while stack:
        i = stack.pop()
        if i in inside:
            continue
        inside.add(i)
        stack.extend(nodes[i].get("children", []))
    used_in, used_out = set(), set()
    for i, n in enumerate(nodes):
        if "mesh" not in n:
            continue
        for primitive in doc["meshes"][n["mesh"]].get("primitives", []):
            if "material" in primitive:
                (used_in if i in inside else used_out).add(primitive["material"])
    assigned = {name for names_ in roles.values() for name in names_}
    result = []
    for index in sorted(used_in - used_out):
        material = doc["materials"][index]
        name = material.get("name")
        if name and name not in assigned and material.get("alphaMode", "OPAQUE") == "OPAQUE":
            result.append(name)
    return result


def tire_materials(doc, tire_paths, assigned):
    """Matériaux opaques des pneus déformés (chemins publiés par la description, dernier segment = nom du nœud glTF) et de leurs descendants,
    hors rôles déjà attribués : ils prennent le maître M_RgCarTire (déplacement de sommets)."""
    nodes = doc.get("nodes", [])
    names = {p.rsplit("/", 1)[-1] for p in tire_paths}
    result, seen = [], set()
    stack = [i for i, n in enumerate(nodes) if n.get("name") in names]
    while stack:
        i = stack.pop()
        if i in seen:
            continue
        seen.add(i)
        stack.extend(nodes[i].get("children", []))
        if "mesh" not in nodes[i]:
            continue
        for primitive in doc["meshes"][nodes[i]["mesh"]].get("primitives", []):
            if "material" not in primitive:
                continue
            material = doc["materials"][primitive["material"]]
            name = material.get("name")
            if name and name not in assigned and name not in result and material.get("alphaMode", "OPAQUE") == "OPAQUE":
                result.append(name)
    return result


def reparent_car_materials(vehicle, doc):
    """Instances de la voiture (rôles de matériaux publiés par l'hôte, paintRoles) : parent = maître du rôle ; textures et couleurs glTF reprises.

    Interchange n'alimente pas les instances (aucune surcharge après import) : les textures sont retrouvées par le nom de
    l'image glTF (EXT_Disc_Colour.dds -> EXT_Disc_Colour_dds). Seuls les paramètres exposés par le maître sont repris.
    Journal : RG_IMPORT voiture role=... materiaux=... textures=... manquants=..."""
    root = mesh_asset_folder(f"/Game/Imported/Vehicles/{vehicle}")
    textures = {}
    for path in unreal.EditorAssetLibrary.list_assets(root, recursive=True, include_folder=False):
        if "/Textures/" in path:
            package = path.split(".")[0]
            textures[package.rsplit("/", 1)[1]] = unreal.EditorAssetLibrary.load_asset(package)
    materials = {m.get("name"): m for m in doc.get("materials", [])}
    description = rg_scene.describe_vehicle(vehicle)
    roles = rg_scene.paint_roles(description)
    cabin = cabin_only_materials(doc, rg_scene.cabin_nodes(description), roles)
    if cabin:
        # Pièces d'habitacle hors rôle : maître générique glTF (garniture), sinon le matériau importé reste sans texture ni
        # ambiance d'habitacle (CabinAmbient, ARacingCarPawn::CreateSurfaceMaterials).
        roles["trim"] = list(roles.get("trim", [])) + cabin
    log(f"voiture habitacle hors role={len(cabin)} : {','.join(cabin) or 'aucun'}")
    tires = rg_scene.tire_meshes(description)   # chemins publiés par l'hôte
    tire_names = tire_materials(doc, tires, {name for names_ in roles.values() for name in names_}) if tires else []
    if tire_names:
        roles["tire"] = tire_names
    log(f"voiture pneus deformes materiaux={len(tire_names)} : {','.join(tire_names) or 'aucun'}")
    mel = unreal.MaterialEditingLibrary
    for role, names in roles.items():
        master = unreal.EditorAssetLibrary.load_asset(f"/Game/Generated/Materials/Car/{CAR_MASTERS[role]}")
        missing, count_materials, count_textures = [], 0, 0
        if master is None:
            log(f"voiture role={role} materiaux=0 textures=0 manquants=maitre:{CAR_MASTERS[role]}")
            continue
        tex_names = {str(n) for n in mel.get_texture_parameter_names(master)}
        vec_names = {str(n) for n in mel.get_vector_parameter_names(master)}
        for name in names:
            instance = unreal.EditorAssetLibrary.load_asset(f"{root}/Materials/{name}")
            if instance is None:
                missing.append(f"instance:{name}")
                continue
            count_materials += 1
            instance.set_editor_property("parent", master)
            material = materials.get(name, {})
            pbr = material.get("pbrMetallicRoughness", {})
            for slot, param in CAR_TEXTURE_SLOTS.items():
                ref = pbr.get(slot) or material.get(slot)
                if not ref or param not in tex_names:
                    continue
                image = doc["images"][doc["textures"][ref["index"]]["source"]].get("name", "")
                tex = textures.get(image.replace(".", "_"))
                if tex is None:
                    missing.append(f"{name}:{image}")
                    continue
                mel.set_material_instance_texture_parameter_value(instance, param, tex)
                count_textures += 1
            if "BaseColor" in vec_names:
                c = pbr.get("baseColorFactor", [1, 1, 1, 1])
                mel.set_material_instance_vector_parameter_value(instance, "BaseColor", unreal.LinearColor(c[0], c[1], c[2], 1))
            if "EmissiveFactor" in vec_names:
                e = material.get("emissiveFactor", [0, 0, 0])
                mel.set_material_instance_vector_parameter_value(instance, "EmissiveFactor", unreal.LinearColor(e[0], e[1], e[2], 1))
            unreal.EditorAssetLibrary.save_loaded_asset(instance)
        log(f"voiture role={role} materiaux={count_materials} textures={count_textures} manquants={','.join(missing) or 'aucun'}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", default="sebring")
    parser.add_argument("--vehicle", nargs="*", default=[])   # facultatif : spéciale seule (prepare.ps1)
    args = parser.parse_args()
    scene = rg_scene.describe_stage(args.stage)   # règles de piste de la DLL (plan 69) : familles, herbe, arbres
    # Ressources Poly Haven (plan 86) : avant les matériaux du circuit, qui les utiliseront.
    imported = polyhaven.import_all(object_pipelines(), import_with_pipeline)
    glb = stage_glb(scene)
    objects = import_glb(glb, f"/Game/Imported/Stages/{args.stage}")
    # Avant la carte : le mode de mélange des nouveaux parents décide de Nanite.
    sols = ground.reparent_stage_materials(args.stage, os.path.join(CONTENT, "stages", args.stage), glb, load_gltf(glb),
                                           mesh_asset_folder(f"/Game/Imported/Stages/{args.stage}"), scene)
    # Après les sols (les surcharges priment sur les maîtres), avant la carte (Nanite).
    look = look_import.StageLook(scene, args.stage, mesh_asset_folder(f"/Game/Imported/Stages/{args.stage}"), load_gltf(glb),
                                 os.path.splitext(os.path.basename(glb))[0], glb, world_matrices, apply, to_unreal)
    look.materials()
    trees = None
    if scene["plants"] or scene["replacedMaterials"]:
        models = vegetation.import_models(args.stage, scene["plants"], os.path.join(CONTENT, "vegetation"), object_pipelines(), import_with_pipeline, scene)
        look.vegetation(models)
        trees = (scene, models)
    herbe = grass.prepare(args.stage, os.path.join(CONTENT, "stages", args.stage), glb, load_gltf(glb),
                          mesh_asset_folder(f"/Game/Imported/Stages/{args.stage}"), world_matrices, apply, to_unreal, scene)
    look.ground(herbe[0])
    look.grass_season()
    # Cailloux de bord de piste (plan 86) : après l'herbe, depuis les mêmes triangles de sol.
    scattered = scatter.prepare(args.stage, os.path.join(CONTENT, "stages", args.stage), glb, load_gltf(glb), scene, world_matrices, apply, to_unreal,
                                imported.get("rocks", []), configure_stage_mesh)
    # Jumeaux scannés (plan 86) : après le look, qui pose ses valeurs sur les instances de sol copiées.
    scan = scan_twins.build_twins(args.stage, os.path.join(CONTENT, "stages", args.stage), glb, load_gltf(glb),
                                  mesh_asset_folder(f"/Game/Imported/Stages/{args.stage}"), scene)
    models_side = trackside.import_models(args.stage, scene["trackside"], rg_scene.trackside_models(scene), CONTENT, object_pipelines(),
                                          import_with_pipeline) if scene["trackside"] else {}
    birds = wildlife.import_species(args.stage, rg_scene.bird_species(scene), CONTENT, object_pipelines(), import_with_pipeline)
    # Visuels mobiles (plan 113) : nœuds GLB en replace copiés en SM_TS_*, puis exclus du décor statique comme les nœuds masqués.
    stage_dir = os.path.join(CONTENT, "stages", args.stage)
    moving_nodes, _ = rg_ts_visuals.read(stage_dir)
    moving = rg_ts_visuals.import_nodes(args.stage, stage_dir, mesh_asset_folder(f"/Game/Imported/Stages/{args.stage}"), find_asset)
    render = build_map(args.stage, objects, trees, herbe, look, (scene, models_side) if scene["trackside"] or scene["ribbons"] else None,
                       {ground.nom_asset(n) for n in scene["roles"]["hiddenNodes"]} | rg_ts_visuals.node_assets(moving_nodes), scattered, birds)
    render["scan"] = scan
    render["trackside_visuals"] = moving
    applied = look.report()
    stage_check = check_stage(args.stage, glb)
    voitures = {}
    for vehicle in args.vehicle:
        car = vehicle_glb(vehicle)
        import_glb(car, f"/Game/Imported/Vehicles/{vehicle}", object_pipelines())
        out, doc = write_nodes(vehicle, car, import_damage_meshes(vehicle, car))
        reparent_car_materials(vehicle, doc)
        import_liveries(vehicle)
        # Après le changement de parents : le mode de mélange décide de Nanite (translucides hors Nanite, 32 cartes Lumen).
        log_vehicle_lods(vehicle, configure_vehicle_meshes(vehicle), doc)
        voitures[vehicle] = {"vehicleNodes": len(out), "vehicleCheck": check_vehicle(out, doc), "keychain": import_keychain(vehicle)}
    # Les clés vehicleNodes et vehicleCheck restent celles de la première voiture.
    report = {"stageRootTransform": {"yawDegrees": 90}, "vehicleRootTransform": {"yawDegrees": 90, "appliedTo": "noeuds sans parent"},
              "stageRender": render, "stageGround": sols, "stageLook": applied,"stageCheck": stage_check, **(voitures[args.vehicle[0]] if args.vehicle else {}), "vehicles": voitures}
    folder = os.path.join(unreal.Paths.project_content_dir(), "Imported")
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "import-report.json"), "w", encoding="utf-8") as f:
        json.dump(report, f, indent=1)


main()