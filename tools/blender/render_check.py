"""Rendu Workbench de contrôle (Blender en arrière-plan) : `render_views(objects, out_prefix, views)`.

`objects` : objets à afficher ; les autres sont masqués. `views` : liste de (nom, direction de la caméra
vers la cible, taille orthographique). Chaque objet reçoit une couleur distincte (couleur solide Workbench).
"""
import math
import colorsys

import bpy
from mathutils import Vector


def render_views(objects, out_prefix, views, res=900, center=None):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = scene.render.resolution_y = res
    scene.render.image_settings.file_format = 'PNG'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'OBJECT'
    shown = set(objects)
    for i, o in enumerate(bpy.data.objects):
        if o.type != 'MESH':
            continue
        o.hide_render = o not in shown
        o.hide_viewport = o not in shown
        r, g, b = colorsys.hsv_to_rgb((hash(o.name) % 97) / 97.0, 0.6, 0.9)
        o.color = (r, g, b, 1)
    if center is None:
        pts = [o.matrix_world @ Vector(c) for o in shown for c in o.bound_box]
        center = Vector([(min(p[k] for p in pts) + max(p[k] for p in pts)) / 2 for k in range(3)])
    cam = bpy.data.objects.get("_cam")
    if cam is None:
        cam = bpy.data.objects.new("_cam", bpy.data.cameras.new("_cam"))
        bpy.context.scene.collection.objects.link(cam)
    cam.data.type = 'ORTHO'
    scene.camera = cam
    for name, direction, size in views:
        d = Vector(direction).normalized()
        cam.location = center + d * 10
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        cam.data.ortho_scale = size
        scene.render.filepath = f"{out_prefix}_{name}.png"
        bpy.ops.render.render(write_still=True)
