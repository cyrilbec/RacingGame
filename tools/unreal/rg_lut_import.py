"""Importe les LUT d'étalonnage communes (content/look/luts/*.png, plan 85) vers /Game/Generated/Look/T_RgLut_<Nom>.

Bande 256x16 lue comme table de couleur par Unreal : groupe ColorLookupTable, sans mips, sans compression (RGBA8). TC_VectorDisplacementmap
force sRGB faux (valeurs brutes lues telles quelles, comme Godot) : le contrat demandait sRGB vrai, incompatible avec ce format. Journal : RG_MATERIAL lut.
"""
import os

import unreal

import rg_materials as rg

DESTINATION = "/Game/Generated/Look"
NOMS = ("Diffusion", "Film")
DOSSIER = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "content", "look", "luts"))


def importer(nom):
    source = os.path.join(DOSSIER, nom.lower() + ".png")
    if not os.path.exists(source):
        rg.log(f"lut erreur : {source} absent")
        return False
    asset = f"T_RgLut_{nom}"
    task = unreal.AssetImportTask()
    task.set_editor_property("filename", source)
    task.set_editor_property("destination_path", DESTINATION)
    task.set_editor_property("destination_name", asset)
    task.set_editor_property("automated", True)
    task.set_editor_property("replace_existing", True)
    task.set_editor_property("save", False)
    unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    texture = unreal.EditorAssetLibrary.load_asset(f"{DESTINATION}/{asset}")
    if not isinstance(texture, unreal.Texture2D):
        rg.log(f"lut erreur : import de {asset} impossible")
        return False
    texture.set_editor_property("lod_group", unreal.TextureGroup.TEXTUREGROUP_COLOR_LOOKUP_TABLE)
    texture.set_editor_property("mip_gen_settings", unreal.TextureMipGenSettings.TMGS_NO_MIPMAPS)
    texture.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_VECTOR_DISPLACEMENTMAP)
    texture.set_editor_property("srgb", False)
    texture.set_editor_property("filter", unreal.TextureFilter.TF_BILINEAR)
    unreal.EditorAssetLibrary.save_loaded_asset(texture)
    return True


def verify(nom):
    texture = unreal.EditorAssetLibrary.load_asset(f"{DESTINATION}/T_RgLut_{nom}")
    ok = (isinstance(texture, unreal.Texture2D)
          and texture.get_editor_property("lod_group") == unreal.TextureGroup.TEXTUREGROUP_COLOR_LOOKUP_TABLE
          and texture.get_editor_property("mip_gen_settings") == unreal.TextureMipGenSettings.TMGS_NO_MIPMAPS
          and not texture.get_editor_property("srgb"))
    detail = "" if not isinstance(texture, unreal.Texture2D) else " lod=%s mips=%s srgb=%s" % (
        texture.get_editor_property("lod_group"), texture.get_editor_property("mip_gen_settings"), texture.get_editor_property("srgb"))
    rg.log(f"lut T_RgLut_{nom} " + ("ok" if ok else "erreur : propriétés relues différentes" + detail))
    return ok


def build_all():
    return all(importer(n) for n in NOMS) and all(verify(n) for n in NOMS)
