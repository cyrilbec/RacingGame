"""Altitude de la chaussée voisine d'une spéciale, pour MF_RgWallBlocks (traces à hauteur de roue, arête haute des murs).

Godot la tire de l'axe de la route ; ici elle vient des sommets des maillages de route du GLB (noms publiés par l'hôte).
Grille de 2 m, étendue à 24 m autour de la chaussée, écrite en TGA : altitude sur 16 bits, rouge (fort) et vert (faible).
Code 0 = aucune chaussée proche, placé 1000 m sous la route : le shader n'y trace rien.
"""
import math
import os
import struct

import unreal

import rg_grass

CELL = 2.0
REACH = 24.0
UNKNOWN_DROP = 1000.0


def road_cells(glb, doc, names, world_matrices, apply):
    """{(colonne, ligne) : altitude moyenne} des sommets de route, repère Godot (x, z au sol, y altitude)."""
    found = {i for i, m in enumerate(doc.get("materials", [])) if m.get("name") in names}
    sums = {}
    world = world_matrices(doc)
    binary = rg_grass.GlbBinary(glb, doc)
    try:
        for node_index, node in enumerate(doc["nodes"]):
            if "mesh" not in node:
                continue
            for primitive in doc["meshes"][node["mesh"]]["primitives"]:
                if primitive.get("material") not in found:
                    continue
                matrix = world(node_index)
                for p in binary.read(primitive["attributes"]["POSITION"]):
                    x, y, z = apply(matrix, p)
                    total = sums.setdefault((math.floor(x / CELL), math.floor(z / CELL)), [0.0, 0])
                    total[0] += y
                    total[1] += 1
    finally:
        binary.close()
    return {key: total / count for key, (total, count) in sums.items()}


def spread(cells):
    """Grille (largeur, hauteur, colonne mini, ligne mini, altitudes ou None) : chaque case prend la chaussée la plus proche à moins de REACH."""
    reach = math.ceil(REACH / CELL)
    x0, z0 = min(x for x, _ in cells) - reach, min(z for _, z in cells) - reach
    width = max(x for x, _ in cells) + reach - x0 + 1
    height = max(z for _, z in cells) + reach - z0 + 1
    offsets = [(dx, dz, dx * dx + dz * dz) for dz in range(-reach, reach + 1) for dx in range(-reach, reach + 1) if dx * dx + dz * dz < reach * reach]
    nearest = [reach * reach] * (width * height)
    altitudes = [None] * (width * height)
    for (x, z), altitude in cells.items():
        base = (z - z0) * width + x - x0
        for dx, dz, distance in offsets:
            k = base + dz * width + dx
            if distance < nearest[k]:
                nearest[k] = distance
                altitudes[k] = altitude
    return width, height, x0, z0, altitudes


def write_tga(path, width, height, altitudes, low, span):
    pixels = bytearray(3 * width * height)
    for k, altitude in enumerate(altitudes):
        if altitude is None:
            continue
        code = int(round((altitude - low) / span * 65535.0))
        pixels[3 * k + 1], pixels[3 * k + 2] = code & 255, code >> 8   # TGA : bleu, vert, rouge
    with open(path, "wb") as f:
        # Non compressé, 24 bits, origine en haut à gauche : la première ligne écrite est v = 0.
        f.write(struct.pack("<BBBHHBHHHHBB", 0, 0, 2, 0, 0, 0, 0, 0, width, height, 24, 0x20))
        f.write(pixels)


def build(glb, doc, names, destination, stem, world_matrices, apply):
    """Importe la texture dans destination ; renvoie (texture, WallGroundRect, WallGroundAltitude) ou None sans chaussée."""
    cells = road_cells(glb, doc, names, world_matrices, apply)
    if not cells:
        return None
    width, height, x0, z0, altitudes = spread(cells)
    low = min(cells.values()) - UNKNOWN_DROP
    span = max(cells.values()) - low
    folder = os.path.join(unreal.Paths.project_saved_dir(), "RgWallGround")
    os.makedirs(folder, exist_ok=True)
    path = os.path.abspath(os.path.join(folder, f"{stem}.tga"))
    write_tga(path, width, height, altitudes, low, span)
    task = unreal.AssetImportTask()
    task.set_editor_property("filename", path)
    task.set_editor_property("destination_path", destination)
    task.set_editor_property("destination_name", "T_RgWallGround")
    task.set_editor_property("automated", True)
    task.set_editor_property("replace_existing", True)
    task.set_editor_property("save", False)
    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    texture = unreal.EditorAssetLibrary.load_asset(f"{destination}/T_RgWallGround")
    if not isinstance(texture, unreal.Texture2D):
        return None
    texture.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_VECTOR_DISPLACEMENTMAP)
    texture.set_editor_property("srgb", False)
    texture.set_editor_property("mip_gen_settings", unreal.TextureMipGenSettings.TMGS_NO_MIPMAPS)
    texture.set_editor_property("filter", unreal.TextureFilter.TF_NEAREST)
    texture.set_editor_property("never_stream", True)
    unreal.EditorAssetLibrary.save_loaded_asset(texture)
    rect = (x0 * CELL, z0 * CELL, 1.0 / (width * CELL), 1.0 / (height * CELL))
    return texture, rect, (low, span, 0.0, 0.0)
