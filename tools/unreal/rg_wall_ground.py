"""Altitude de la chaussée voisine d'une spéciale, pour MF_RgWallBlocks (traces à hauteur de roue, arête haute des murs).

La grille vient de la description (clé wallGround, calculée une fois par le cœur) ; ce script ne fait que la décoder et l'écrire en TGA :
altitude sur 16 bits, rouge (fort) et vert (faible). Code 0 = aucune chaussée proche (unknownMeters) : le shader n'y trace rien.
"""
import array
import base64
import os
import struct
import sys

import unreal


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


def build(description, destination, stem):
    """Importe la texture dans destination ; renvoie (texture, WallGroundRect, WallGroundAltitude) ou None sans grille."""
    grid = description.get("wallGround")
    if not grid:
        return None
    width, height, unknown = grid["width"], grid["height"], grid["unknownMeters"]
    values = array.array("f")
    values.frombytes(base64.b64decode(grid["altitudes"]))
    if sys.byteorder == "big":
        values.byteswap()
    altitudes = [None if v == unknown else v for v in values]
    known = [v for v in altitudes if v is not None]
    if not known:
        return None
    low = min(known) - 1000.0
    span = max(known) - low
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
    cell = grid["cellMeters"]
    rect = (grid["originX"], grid["originZ"], 1.0 / (width * cell), 1.0 / (height * cell))
    return texture, rect, (low, span, 0.0, 0.0)
