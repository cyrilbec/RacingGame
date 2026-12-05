"""Mini-mod Assetto Corsa synthÃ©tique pour les tests de import_ac_track.py.

CoordonnÃ©es AC : mÃ¨tres, Y vers le haut.
`write_kn5` est l'inverse exact de `kn5.Kn5` (version 5).
"""
import io
import math
import struct
from pathlib import Path

import numpy as np
from PIL import Image

SECTORS = 72


def _string(text):
    raw = text.encode("utf-8")
    return struct.pack("<i", len(raw)) + raw


def _png_4x4():
    buffer = io.BytesIO()
    Image.new("RGB", (4, 4), (90, 90, 90)).save(buffer, "PNG")
    return buffer.getvalue()


def mesh_node(name, triangles, material=0, visible=True):
    """NÅ“ud maillage : `triangles` = liste de triplets de points (x, y, z) ; normale +Y, UV planaires."""
    positions, indices = [], []
    for tri in triangles:
        for point in tri:
            indices.append(len(positions))
            positions.append(point)
    return {"kind": 2, "name": name, "positions": positions, "indices": indices,
            "material": material, "visible": visible, "children": []}


def empty_node(name, position):
    matrix = np.eye(4)
    matrix[:3, 3] = position
    return {"kind": 1, "name": name, "matrix": matrix, "children": []}


def _node_bytes(node, version):
    out = struct.pack("<i", node["kind"]) + _string(node["name"]) + struct.pack("<i", len(node["children"]))
    out += struct.pack("<B", 1)
    if node["kind"] == 1:
        # Kn5 lit 16 floats puis transpose : on Ã©crit la transposÃ©e de la matrice monde.
        out += np.asarray(node["matrix"], dtype="<f4").T.tobytes()
    elif node["kind"] == 2:
        out += struct.pack("<BB", 1, 1 if node.get("visible", True) else 0)
        if version > 3:
            out += struct.pack("<B", 1)
        positions = node["positions"]
        out += struct.pack("<i", len(positions))
        for x, y, z in positions:
            out += struct.pack("<11f", x, y, z, 0, 1, 0, x * .25, z * .25, 1, 0, 0)
        out += struct.pack("<i", len(node["indices"])) + struct.pack(f"<{len(node['indices'])}H", *node["indices"])
        out += struct.pack("<i", node["material"])
        out += b"\x00" * (4 + 8 + 12 + 4 + 1)
    for child in node["children"]:
        out += _node_bytes(child, version)
    return out


def write_kn5(path, nodes, materials, textures):
    """`nodes` : nÅ“uds de `mesh_node`/`empty_node` (enfants de la racine) ;
    `materials` : [(nom, shader, {sampler: texture})] ; `textures` : {nom: octets}."""
    version = 5
    out = b"sc6969" + struct.pack("<i", version) + struct.pack("<i", len(textures))
    for name, data in textures.items():
        out += struct.pack("<i", 0) + _string(name) + struct.pack("<i", len(data)) + data
    out += struct.pack("<i", len(materials))
    for name, shader, samplers in materials:
        out += _string(name) + _string(shader) + struct.pack("<B", 0) + struct.pack("<Bi", 0, 0)
        out += struct.pack("<i", 1) + _string("ksAmbient") + struct.pack("<f", 0.5) + b"\0" * 8
        out += struct.pack("<3f", 1, 1, 1) + b"\0" * 16
        out += struct.pack("<i", len(samplers))
        for sampler, texture in samplers.items():
            out += _string(sampler) + struct.pack("<i", 0) + _string(texture)
    root = {"kind": 1, "name": "root", "matrix": np.eye(4), "children": list(nodes)}
    out += _node_bytes(root, version)
    Path(path).write_bytes(out)


def _sector_quads(r0, r1, y):
    """Secteurs d'anneau r0..r1 : 2 triangles par secteur, faces vers +Y."""
    triangles = []
    for k in range(SECTORS):
        a0, a1 = 2 * math.pi * k / SECTORS, 2 * math.pi * (k + 1) / SECTORS
        p = lambda r, a: (r * math.cos(a), y, r * math.sin(a))  # noqa: E731
        i0, i1, o0, o1 = p(r0, a0), p(r0, a1), p(r1, a0), p(r1, a1)
        triangles += [_up(i0, i1, o0), _up(i1, o1, o0)]
    return triangles


def _up(a, b, c):
    normal_y = (b[2] - a[2]) * (c[0] - a[0]) - (b[0] - a[0]) * (c[2] - a[2])
    return (a, b, c) if normal_y > 0 else (a, c, b)


def _walls(radius, height):
    triangles = []
    for k in range(SECTORS):
        a0, a1 = 2 * math.pi * k / SECTORS, 2 * math.pi * (k + 1) / SECTORS
        b0, b1 = (radius * math.cos(a0), 0, radius * math.sin(a0)), (radius * math.cos(a1), 0, radius * math.sin(a1))
        t0, t1 = (b0[0], height, b0[2]), (b1[0], height, b1[2])
        triangles += [(b0, b1, t0), (b1, t1, t0)]
    return triangles


def _square(cx, cz, side, y=0.0):
    h = side / 2
    return [_up((cx - h, y, cz - h), (cx + h, y, cz - h), (cx - h, y, cz + h)),
            _up((cx + h, y, cz - h), (cx + h, y, cz + h), (cx - h, y, cz + h))]


def _ai_bytes(count, last_angle):
    points = []
    for k in range(count):
        theta = last_angle * k / (count if last_angle >= 2 * math.pi - 1e-9 else count - 1)
        points.append((100 * math.cos(theta), 0.0, 100 * math.sin(theta)))
    out = struct.pack("<iiii", 7, count, 0, 0)
    distance = 0.0
    for k, (x, y, z) in enumerate(points):
        if k:
            distance += math.dist(points[k - 1], (x, y, z))
        out += struct.pack("<ffffi", x, y, z, distance, k)
    return out


def write_axis_csv(path):
    """Les 360 points de la boucle de l'IA, une ligne `x,y,z`."""
    lines = []
    for k in range(360):
        theta = 2 * math.pi * k / 360
        lines.append(f"{100 * math.cos(theta):.4f},0,{100 * math.sin(theta):.4f}")
    Path(path).write_text("\n".join(lines) + "\n", encoding="utf-8")


def build_mod(root, *, layouts=("",), ai="loop", unknown_keys=False, instances=False, rotation=None,
              keep_visual=False, missing_model=False, suffixed_walls=False):
    mod = Path(root) / "fixture_ring"
    mod.mkdir(parents=True, exist_ok=True)
    png = _png_4x4()
    materials = [("road", "ksPerPixel", {}), ("kerb", "ksPerPixel", {}), ("grass", "ksPerPixel", {}),
                 ("wall", "ksPerPixel", {}), ("asphalt_vis", "ksPerPixel", {"txDiffuse": "asphalt.png"}),
                 ("tree_mat", "ksPerPixel", {"txDiffuse": "asphalt.png"}), ("NULL", "ksPerPixel", {})]
    nodes = [
        mesh_node("1ROAD_0", _sector_quads(94, 106, 0.0), 0),
        mesh_node("1KERB_0", _sector_quads(106, 107, 0.02), 1),
        mesh_node("1GRASS_0", _sector_quads(107, 130, 0.0), 2),
        mesh_node("1WALL_0", _walls(131, 2.0), 3),
        mesh_node("asphalt_visual", _sector_quads(94, 106, 0.0), 4),
        empty_node("AC_TIME_0_L", (94, 0, 0)), empty_node("AC_TIME_0_R", (106, 0, 0)),
        empty_node("AC_TIME_1_L", (-94, 0, 0)), empty_node("AC_TIME_1_R", (-106, 0, 0)),
        empty_node("AC_START_0", (100 * math.cos(math.radians(-10)), 0, 100 * math.sin(math.radians(-10)))),
    ]
    if suffixed_walls:  # murs nommés comme ceux de Long Beach : suffixe collé à WALL
        nodes += [mesh_node("1wallbarr_0", _walls(133, 2.0), 3), mesh_node("1WALLmp-A", _walls(135, 2.0), 3)]
    if unknown_keys:
        nodes +=[mesh_node("1FOO_0", _square(0, 200, 4), 2), mesh_node("1BAR_0", _square(0, -200, 4), 2)]
    if keep_visual:  # sol physique visible, même sol en matériau NULL, même sol masqué
        nodes += [mesh_node("1GRASS_visible", _square(200, 0, 4), 2), mesh_node("1GRASS_null", _square(250, 0, 4), 6),
                  mesh_node("1GRASS_hidden", _square(300, 0, 4), 2, visible=False)]
    textures = {"asphalt.png": png}
    if instances:
        write_kn5(mod / "deco.kn5", [mesh_node("tree", _square(0, 0, 2), 5)], materials, textures)
    write_kn5(mod / "track.kn5", nodes, materials, textures)

    entries = [("track.kn5", None)]
    if instances:
        entries += [("deco.kn5", "0,0,0"), ("deco.kn5", "500,0,0")]
    if missing_model:  # entrée vers un fichier absent du disque
        entries.append(("absent.kn5", None))
    rotated = "deco.kn5" if instances else "track.kn5"
    lines = []
    for index, (file, position) in enumerate(entries):
        lines += [f"[MODEL_{index}]", f"FILE={file}"]
        if position:
            lines.append(f"POSITION={position}")
        if rotation and file == rotated:
            lines.append(f"ROTATION={rotation}")
        lines.append("")
    models_text = "\n".join(lines)

    surfaces = [("ROAD", 0.98), ("KERB", 0.96), ("GRASS", 0.72)] + ([("FOO", 0.6)] if unknown_keys else [])
    surfaces_text = "\n".join(f"[SURFACE_{i}]\nKEY={key}\nFRICTION={mu}\nIS_VALID_TRACK=1\n"
                              for i, (key, mu) in enumerate(surfaces))
    ai_data = None
    if ai == "loop":
        ai_data = _ai_bytes(360, 2 * math.pi)
    elif ai == "arc":
        ai_data = _ai_bytes(181, math.radians(270))

    for layout in layouts:
        base = mod / layout if layout else mod
        (base / "data").mkdir(parents=True, exist_ok=True)
        (base / "data" / "surfaces.ini").write_text(surfaces_text, encoding="utf-8")
        if ai_data is not None:
            (base / "ai").mkdir(exist_ok=True)
            (base / "ai" / "fast_lane.ai").write_bytes(ai_data)
        (mod / (f"models_{layout}.ini" if layout else "models.ini")).write_text(models_text, encoding="utf-8")
        ui = mod / "ui" / layout if layout else mod / "ui"
        ui.mkdir(parents=True, exist_ok=True)
        (ui / "ui_track.json").write_text('{"name": "Fixture Ring", "author": "tests"}', encoding="utf-8")
    return mod
