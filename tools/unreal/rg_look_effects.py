"""Géométrie des drapeaux au vent et des jets d'eau du vocabulaire (plan 80), appelée par les gestionnaires de rg_look_import.py.

Drapeaux : repère de TracksideFlag.cs (Frame) calculé sur les sommets du GLB, une instance de M_RgFlag par emplacement de matériau,
posée sur le composant de l'acteur. Jets : particules de StageMaterials.Water.cs (AttachFountain) dans un acteur RacingFountain.
Repère glTF (celui de Godot, m) puis Unreal par to_unreal.
"""
import math
import random

import unreal

import rg_grass as grass
import rg_ground_import as ground
import rg_materials as rg
import rg_scene

MEL = unreal.MaterialEditingLibrary
GRAVITY = 9.81
VISIBLE_CM = 45000.0
QUAD = "/Game/Generated/Meshes/SM_RgQuad"


# --- drapeaux --------------------------------------------------------------------------------------------------------

def flag_frames(glb, doc, names, world_matrices, apply):
    """{nom d'asset du nœud : (origine, axe, longueur m)} en repère glTF, pour les nœuds dont le nom d'asset est dans names."""
    world = world_matrices(doc)
    binary = grass.GlbBinary(glb, doc)
    frames = {}
    try:
        for index, node in enumerate(doc["nodes"]):
            name = ground.nom_asset(node.get("name", ""))
            if "mesh" not in node or name not in names:
                continue
            points, us = [], []
            for primitive in doc["meshes"][node["mesh"]]["primitives"]:
                matrix = world(index)
                found = [apply(matrix, p) for p in binary.read(primitive["attributes"]["POSITION"])]
                uv = primitive["attributes"].get("TEXCOORD_0")
                points += found
                us += [u for u, _ in binary.read(uv)] if uv is not None else [0.0] * len(found)
            if len(points) >= 3:
                frame = flag_frame(points, us)
                if frame[2] >= 0.05:
                    frames[name] = frame
    finally:
        binary.close()
    return frames


def flag_frame(points, us):
    """Axe horizontal principal des sommets, orienté vers les u croissants ; origine à l'extrémité u = 0, au bas du tissu."""
    count = len(points)
    mean = [sum(p[i] for p in points) / count for i in range(3)]
    u_mean = sum(us) / count
    sxx = sum((p[0] - mean[0]) ** 2 for p in points)
    sxz = sum((p[0] - mean[0]) * (p[2] - mean[2]) for p in points)
    szz = sum((p[2] - mean[2]) ** 2 for p in points)
    angle = 0.5 * math.atan2(2 * sxz, sxx - szz)
    axis = (math.cos(angle), 0.0, math.sin(angle))
    along = [(p[0] - mean[0]) * axis[0] + (p[2] - mean[2]) * axis[2] for p in points]
    if sum((u - u_mean) * a for u, a in zip(us, along)) < 0:
        axis, along = (-axis[0], 0.0, -axis[2]), [-a for a in along]
    low = min(along)
    origin = (mean[0] + axis[0] * low, min(p[1] for p in points), mean[2] + axis[2] * low)
    return origin, axis, max(along) - low


def flag_instance(destination, asset, material, doc, textures, stem, missing):
    master = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/M_RgFlag")
    if master is None:
        missing.append("maitre:M_RgFlag")
        return None
    path = f"{destination}/{asset}"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        instance = unreal.EditorAssetLibrary.load_asset(path)
    else:
        instance = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            asset, destination, unreal.MaterialInstanceConstant, unreal.MaterialInstanceConstantFactoryNew())
    MEL.clear_all_material_instance_parameters(instance)
    instance.set_editor_property("parent", master)
    pbr = material.get("pbrMetallicRoughness", {})
    ref = pbr.get("baseColorTexture")
    texture = ground.texture_gltf(doc, textures, stem, ref) if ref else None
    if texture is not None:
        ground.set_texture(instance, "BaseColorTexture", texture)
    elif ref:
        missing.append(f"{asset}:BaseColorTexture")
    transform = (ref or {}).get("extensions", {}).get("KHR_texture_transform", {})
    scale, offset = transform.get("scale", [1, 1]), transform.get("offset", [0, 0])
    ground.set_vector(instance, "UvScaleOffset", [scale[0], scale[1], offset[0], offset[1]])
    ground.set_vector(instance, "BaseColor", pbr.get("baseColorFactor", [1, 1, 1, 1]))
    ground.set_scalar(instance, "UseAlpha", 0.0 if material.get("alphaMode", "OPAQUE") == "OPAQUE" else 1.0)
    return instance


def set_flag_frame(instance, frame, amplitude, frequency, to_unreal):
    origin, axis, length = frame
    side = (-axis[2], 0.0, axis[0])   # axe x haut
    for parameter, vector in (("FlagOrigin", to_unreal(origin)), ("FlagAxis", [c / 100 for c in to_unreal(axis)]),
                              ("FlagSide", [c / 100 for c in to_unreal(side)])):
        ground.set_vector(instance, parameter, [vector[0], vector[1], vector[2], 0.0])
    ground.set_scalar(instance, "FlagLength", 100.0 * length)
    if amplitude is not None:
        ground.set_scalar(instance, "FlagAmplitude", amplitude)
    if frequency is not None:
        ground.set_scalar(instance, "FlagFrequency", frequency)
    MEL.update_material_instance(instance)
    unreal.EditorAssetLibrary.save_loaded_asset(instance)


# --- jets d'eau ------------------------------------------------------------------------------------------------------

def spread_direction(draw, axis, degrees):
    """Direction tirée dans un cône de demi-angle degrees autour de axis (unitaire)."""
    helper = (1.0, 0.0, 0.0) if abs(axis[0]) < 0.9 else (0.0, 0.0, 1.0)
    a = cross(axis, helper)
    a = [c / math.sqrt(sum(v * v for v in a)) for c in a]
    b = cross(axis, a)
    tilt, around = math.radians(degrees) * math.sqrt(draw.random()), draw.uniform(0, 2 * math.pi)
    return [axis[i] * math.cos(tilt) + (a[i] * math.cos(around) + b[i] * math.sin(around)) * math.sin(tilt) for i in range(3)]


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def add_particle(actor, to_unreal, origin, velocity, phase, life, size_m, alpha, gravity):
    """origin et velocity en repère glTF (m, m/s) ; gravity : pesanteur verticale (m/s²)."""
    actor.add_particle(unreal.Vector(*to_unreal(origin)), unreal.Vector(*to_unreal(velocity)), phase, life, 100.0 * size_m,
                       alpha, 100.0 * gravity)


def water_jet(actor, draw, jet, to_unreal):
    """Un jet : montée à la hauteur demandée, retour à la hauteur de la buse au déport demandé."""
    at, lean = rg_scene.godot_position(jet["at"]), rg_scene.godot_position(jet["lean"])
    rise = math.sqrt(2 * GRAVITY * jet["height"])
    flight = 2 * rise / GRAVITY
    velocity = (lean[0] / flight, rise, lean[2] / flight)
    speed = math.sqrt(sum(v * v for v in velocity))
    axis = [v / speed for v in velocity]
    amount = max(120, min(600, int(jet["height"] * 110)))
    for i in range(amount):
        direction = spread_direction(draw, axis, 2.5)
        v = speed * draw.uniform(0.93, 1.03)
        origin = [at[k] + draw.uniform(-0.035, 0.035) for k in range(3)]
        add_particle(actor, to_unreal, origin, [direction[k] * v for k in range(3)], (i + draw.random()) / amount, flight,
                     0.13 * draw.uniform(0.6, 1.5), 0.65, -GRAVITY)
    return amount


def mist(actor, draw, jets, to_unreal):
    """Brume commune aux jets."""
    positions = [rg_scene.godot_position(jet["at"]) for jet in jets]
    centre = [sum(p[k] for p in positions) / len(positions) for k in range(3)]
    radius = max(math.hypot(p[0] - centre[0], p[2] - centre[2]) for p in positions)
    height = max(jet["height"] for jet in jets)
    for i in range(70):
        origin = (centre[0] + draw.uniform(-0.7, 0.7) * radius, centre[1] + height * (0.2 + draw.uniform(-0.2, 0.2)),
                  centre[2] + draw.uniform(-0.7, 0.7) * radius)
        direction = spread_direction(draw, (0.0, 1.0, 0.0), 70.0)
        v = draw.uniform(0.1, 0.5)
        add_particle(actor, to_unreal, origin, [c * v for c in direction], (i + draw.random()) / 70, 3.5,
                     1.4 * draw.uniform(0.7, 1.6), 0.07, -0.08)


def fountain_actor(actors, missing):
    """Acteur RgFountain vide, ou None sans le quad ou le matériau."""
    quad = unreal.EditorAssetLibrary.load_asset(QUAD)
    material = unreal.EditorAssetLibrary.load_asset(f"{rg.DOSSIER}/M_RgFountain")
    if quad is None or material is None:
        missing.append("maillage:SM_RgQuad" if quad is None else "maitre:M_RgFountain")
        return None
    actor = actors.spawn_actor_from_class(unreal.RacingFountain, unreal.Vector(0, 0, 0), unreal.Rotator(0, 0, 0))
    actor.set_actor_label("RgFountain")
    actor.setup(quad, material, VISIBLE_CM)
    return actor


def new_draw():
    return random.Random(80)
