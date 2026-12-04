"""Cuisson des imposteurs 8 vues (contrat-imposteurs.md) : atlas albédo+alpha et normales, 2048x1024.

Matériaux remplacés temporairement par des matériaux en émission seule (restaurés ensuite), monde noir,
film transparent, caméra orthographique. Assemblage et débordement de couleur avec numpy.
"""
import math
import os
import tempfile

import bpy
import numpy as np
from mathutils import Vector

import common as C

C.GLYPHS.update({
    "l": " ##  |  #  |  #  |  #  |  #  |  #  | ### ", "k": "#    |#   #|#  # |###  |#  # |#   #|#   #",
    "u": "     |     |#   #|#   #|#   #|#  ##| ## #", "s": "     |     | ####|#    | ### |    #|#### ",
    "p": "     |     |#### |#   #|#### |#    |#    ", "h": "#    |#    |# ## |##  #|#   #|#   #|#   #",
    "b": "#    |#    |# ## |##  #|#   #|##  #|# ## ", "w": "     |     |#   #|# # #|# # #|# # #| # # ",
    "g": "     | ####|#   #|#   #| ####|    #| ### ", "d": "    #|    #| ## #|#  ##|#   #|#  ##| ## #",
    "_": "     |     |     |     |     |     |#####", "%": "##  #|##  #|   # |  #  | #   |#  ##|#  ##",
    ",": "     |     |     |     |  #  |  #  | #   ", "|": "  #  |  #  |  #  |  #  |  #  |  #  |  #  ",
    "-": "     |     |     |#####|     |     |     ", "x": "     |     |#   #| # # |  #  | # # |#   #",
})

CELL = 512
ELEV = math.radians(8.0)
EDGE = 0.025
BLEED = 2


def size_m(height, crown_radius):
    """Côté du cadre carré `S` (mètres)."""
    return round(max(2.0 * crown_radius, height) * 1.05, 2)


# ------------------------------------------------------------------ matériaux d'émission
def _emission_material(src, mode):
    """`mode` : 'albedo' (albédo x ao) ou 'normal' (normale caméra * 0,5 + 0,5). Alpha coupé à 0,5 pour les cartes."""
    nt0 = src.node_tree
    tex = next(n for n in nt0.nodes if n.type == "TEX_IMAGE" and n.image.colorspace_settings.name != "Non-Color")
    is_card = any(n.type == "MATH" and n.operation == "GREATER_THAN" for n in nt0.nodes)
    mat = bpy.data.materials.new(f"imp_{mode}_{src.name}")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emi = nt.nodes.new("ShaderNodeEmission")
    if mode == "albedo":
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = tex.image
        t.interpolation = "Linear"
        ao = nt.nodes.new("ShaderNodeVertexColor")
        ao.layer_name = "ao"
        mul = nt.nodes.new("ShaderNodeVectorMath")
        mul.operation = "MULTIPLY"
        nt.links.new(t.outputs["Color"], mul.inputs[0])
        nt.links.new(ao.outputs["Color"], mul.inputs[1])
        nt.links.new(mul.outputs[0], emi.inputs["Color"])
    else:
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        sign = nt.nodes.new("ShaderNodeMath")
        sign.operation = "MULTIPLY_ADD"
        sign.inputs[1].default_value = -2.0
        sign.inputs[2].default_value = 1.0
        nt.links.new(geo.outputs["Backfacing"], sign.inputs[0])
        flip = nt.nodes.new("ShaderNodeVectorMath")
        flip.operation = "SCALE"
        nt.links.new(geo.outputs["Normal"], flip.inputs[0])
        nt.links.new(sign.outputs[0], flip.inputs["Scale"])
        tr = nt.nodes.new("ShaderNodeVectorTransform")
        tr.vector_type = "NORMAL"
        tr.convert_from = "WORLD"
        tr.convert_to = "CAMERA"
        nt.links.new(flip.outputs[0], tr.inputs[0])
        enc = nt.nodes.new("ShaderNodeVectorMath")
        enc.operation = "MULTIPLY_ADD"
        enc.inputs[1].default_value = (0.5, 0.5, 0.5)
        enc.inputs[2].default_value = (0.5, 0.5, 0.5)
        nt.links.new(tr.outputs[0], enc.inputs[0])
        nt.links.new(enc.outputs[0], emi.inputs["Color"])
    if is_card:
        at = nt.nodes.new("ShaderNodeTexImage")
        at.image = tex.image
        clip = nt.nodes.new("ShaderNodeMath")
        clip.operation = "GREATER_THAN"
        clip.inputs[1].default_value = 0.5
        nt.links.new(at.outputs["Alpha"], clip.inputs[0])
        tp = nt.nodes.new("ShaderNodeBsdfTransparent")
        mix = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(clip.outputs[0], mix.inputs["Fac"])
        nt.links.new(tp.outputs[0], mix.inputs[1])
        nt.links.new(emi.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])
        mat.use_backface_culling = False
    else:
        nt.links.new(emi.outputs[0], out.inputs["Surface"])
    return mat


# ------------------------------------------------------------------ rendu
def _set_engine(scene):
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            pass
    try:
        scene.eevee.taa_render_samples = 16
    except AttributeError:
        pass


def _render_rgba(scene, path):
    try:
        bpy.ops.render.render(write_still=True)
    except RuntimeError:
        scene.render.engine = "CYCLES"
        scene.cycles.samples = 16
        bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    h, w = img.size[1], img.size[0]
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)[::-1].copy()


class _State:
    """Sauvegarde et restauration des réglages de scène touchés."""

    ATTRS = (("render", "engine"), ("render", "film_transparent"), ("render", "resolution_x"),
             ("render", "resolution_y"), ("render", "resolution_percentage"), ("render", "filepath"),
             ("view_settings", "view_transform"), ("view_settings", "look"), ("view_settings", "exposure"))

    def __init__(self, scene):
        self.scene = scene
        self.saved = [(o, a, getattr(getattr(scene, o), a)) for o, a in self.ATTRS]
        self.camera, self.world = scene.camera, scene.world
        self.fmt = (scene.render.image_settings.color_mode, scene.render.image_settings.file_format)

    def restore(self):
        for o, a, v in self.saved:
            try:
                setattr(getattr(self.scene, o), a, v)
            except (TypeError, AttributeError):
                pass
        self.scene.camera, self.scene.world = self.camera, self.world
        self.scene.render.image_settings.color_mode, self.scene.render.image_settings.file_format = self.fmt[0], self.fmt[1]


def _ortho_camera(scene, S, k):
    cam_data = bpy.data.cameras.new("imp_cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = S
    cam_data.sensor_fit = "AUTO"
    cam_data.clip_start, cam_data.clip_end = 0.1, 400.0
    cam = bpy.data.objects.new("imp_cam", cam_data)
    scene.collection.objects.link(cam)
    th = math.radians(45.0 * k)  # azimut depuis +Z Godot (-Y Blender) vers +X
    d = Vector((math.sin(th) * math.cos(ELEV), -math.cos(th) * math.cos(ELEV), math.sin(ELEV)))
    target = Vector((0.0, 0.0, S * (0.5 - EDGE)))
    cam.location = target + d * 100.0
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    return cam, cam_data


def _prepare(scene, w, h):
    _set_engine(scene)
    r = scene.render
    r.film_transparent = True
    r.resolution_x, r.resolution_y, r.resolution_percentage = w, h, 100
    r.image_settings.file_format = "PNG"
    r.image_settings.color_mode = "RGBA"
    r.image_settings.color_depth = "8"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0


def _flat_world(level):
    world = bpy.data.worlds.new("imp_world")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (1, 1, 1, 1) if level else (0, 0, 0, 1)
    bg.inputs["Strength"].default_value = level
    return world


def _bleed(rgb, cover):
    """Étend la couleur de `BLEED` pixels sous l'alpha nul."""
    rgb = rgb.copy()
    cov = cover.copy()
    for _ in range(BLEED):
        acc = np.zeros_like(rgb)
        cnt = np.zeros(cov.shape, np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                m = np.roll(cov, (dy, dx), (0, 1))
                acc += np.roll(rgb, (dy, dx), (0, 1)) * m[..., None]
                cnt += m
        fill = (~cov) & (cnt > 0)
        rgb[fill] = acc[fill] / cnt[fill][:, None]
        cov = cov | fill
    return rgb


def _bake_atlas(scene, obj, S, mode, mats_for_mode, tmp):
    slots = [s for s in obj.material_slots]
    olds = [s.material for s in slots]
    for s, o in zip(slots, olds):
        s.material = mats_for_mode[o.name]
    atlas = np.zeros((2 * CELL, 4 * CELL, 4), np.float32)
    try:
        for k in range(8):
            cam, cam_data = _ortho_camera(scene, S, k)
            scene.camera = cam
            scene.render.filepath = tmp
            cell = _render_rgba(scene, tmp)
            bpy.data.objects.remove(cam)
            bpy.data.cameras.remove(cam_data)
            r0, c0 = (k // 4) * CELL, (k % 4) * CELL
            atlas[r0:r0 + CELL, c0:c0 + CELL] = cell
    finally:
        for s, o in zip(slots, olds):
            s.material = o
    return atlas


def bake_variant(objs, species_id, variant, out_dir):
    """Cuit les deux atlas de la variante. `objs[0]` (LOD0) doit porter `impostorSizeM`. Renvoie les atlas (h, w, 4)."""
    scene = bpy.context.scene
    obj = objs[0]
    S = obj["impostorSizeM"]
    state = _State(scene)
    hidden = [(o, o.hide_render) for o in bpy.data.objects]
    tmp = os.path.join(tempfile.gettempdir(), f"{species_id}_imp.png")
    world = _flat_world(0.0)
    made = []
    try:
        for o in bpy.data.objects:
            o.hide_render = o.type != "MESH" or o is not obj
        scene.world = world
        _prepare(scene, CELL, CELL)
        mats = {m.name: m for m in {s.material for s in obj.material_slots}}
        res = {}
        for mode, transform in (("albedo", "Standard"), ("normal", "Raw")):
            scene.view_settings.view_transform = transform
            emi = {n: _emission_material(m, mode) for n, m in mats.items()}
            made += list(emi.values())
            res[mode] = _bake_atlas(scene, obj, S, mode, emi, tmp)
    finally:
        for o, h in hidden:
            o.hide_render = h
        state.restore()
        for m in made:
            bpy.data.materials.remove(m)
        bpy.data.worlds.remove(world)
    cover = res["albedo"][..., 3] >= 0.5
    paths = []
    for mode, suffix in (("albedo", "_imp.png"), ("normal", "_imp_n.png")):
        a = res[mode]
        rgb = _bleed(a[..., :3], cover)
        out = np.concatenate([rgb, cover[..., None].astype(np.float32)], axis=2)
        path = os.path.join(out_dir, f"{species_id}_v{variant}{suffix}")
        C.write_png(path, out)
        paths.append(path)
        res[mode] = out
    return res


# ------------------------------------------------------------------ comparaison
def mean_opaque(arr, cover):
    return arr[..., :3][cover].mean(axis=0)


def compare_cell(objs, atlas, species_id, preview_dir):
    """Cellule de planche : atlas albédo (variante 0, 1024x512) et LOD0 éclairé vue k = 1 (512x512). Renvoie l'écart de teinte."""
    scene = bpy.context.scene
    obj = objs[0]
    S = obj["impostorSizeM"]
    state = _State(scene)
    hidden = [(o, o.hide_render) for o in bpy.data.objects]
    tmp = os.path.join(tempfile.gettempdir(), f"{species_id}_impcmp.png")
    emis, world = [], None
    try:
        C.setup_preview()
        world = _flat_world(1.0)
        scene.world = world
        for m in {s.material for s in obj.material_slots}:
            b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
            if "Emission Strength" in b.inputs:
                emis.append((b.inputs["Emission Strength"], b.inputs["Emission Strength"].default_value))
                b.inputs["Emission Strength"].default_value = 0.0
            emis.append((b.inputs["Specular IOR Level"], b.inputs["Specular IOR Level"].default_value))
            b.inputs["Specular IOR Level"].default_value = 0.0  # pas de reflet blanc : la teinte reste celle de l'albédo
        for o in bpy.data.objects:
            o.hide_render = o.type == "MESH" and o is not obj
        sun = bpy.data.objects.get("Light")
        if sun:
            sun.hide_render = False
        _prepare(scene, CELL, CELL)
        scene.view_settings.view_transform = "Standard"
        cam, cam_data = _ortho_camera(scene, S, 1)
        scene.camera = cam
        scene.render.filepath = tmp
        lit = _render_rgba(scene, tmp)
        bpy.data.objects.remove(cam)
        bpy.data.cameras.remove(cam_data)
    finally:
        for sock, v in emis:
            sock.default_value = v
        for o, h in hidden:
            o.hide_render = h
        state.restore()
        if world:
            bpy.data.worlds.remove(world)
    cell1 = atlas[0:CELL, CELL:2 * CELL]  # k = 1 : colonne 1, ligne 0
    c_imp = cell1[..., 3] >= 0.5
    c_lod = lit[..., 3] >= 0.5
    m_imp, m_lod = mean_opaque(cell1, c_imp), mean_opaque(lit, c_lod)
    ch_imp, ch_lod = m_imp / m_imp.sum(), m_lod / m_lod.sum()  # teinte = chromaticité (la luminosité dépend de l'éclairage)
    diff = float(np.abs(ch_imp - ch_lod).max() / ch_lod.max())

    def on_grey(a):
        g = np.full(a.shape[:2] + (3,), 0.35, np.float32)
        al = a[..., 3:4]
        return a[..., :3] * al + g * (1 - al)

    small = atlas.reshape(CELL, 2, 1024, 2, 4).mean(axis=(1, 3))
    row = np.concatenate([on_grey(small), on_grey(cell1), on_grey(lit)], axis=1)  # 1024 + 512 + 512
    C.draw_text(row, 8, 8, f"{species_id} v0 : atlas | k1 | LOD0 k1 sans emission, ecart de teinte {diff * 100:.1f} %", 2)
    path = os.path.join(os.path.abspath(preview_dir), f"imposteur-{species_id}-cellule.png")
    C.write_png(path, np.concatenate([row, np.ones(row.shape[:2] + (1,), np.float32)], axis=2))
    return diff, m_imp, m_lod


def compose_planche(preview_dir, species):
    """Assemble les cellules existantes en `imposteurs-planche.png`, si toutes sont présentes."""
    d = os.path.abspath(preview_dir)
    paths = [os.path.join(d, f"imposteur-{s}-cellule.png") for s in species]
    if not all(os.path.exists(p) for p in paths):
        return False
    rows = []
    for p in paths:
        img = bpy.data.images.load(p)
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        px = np.empty(w * h * 4, np.float32)
        img.pixels.foreach_get(px)
        bpy.data.images.remove(img)
        rows.append(px.reshape(h, w, 4)[::-1])
    C.write_png(os.path.join(d, "imposteurs-planche.png"), np.concatenate(rows, axis=0))
    return True
