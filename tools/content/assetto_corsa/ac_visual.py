"""Export du décor visuel d'un circuit Assetto Corsa (.kn5) vers un GLB texturé en repère Godot.

Les sommets des .kn5 sont déjà en coordonnées monde. Un nœud KN5 devient un nœud glTF à une
primitive, ce qui garde le découpage spatial d'AC pour l'élimination hors champ de Godot.
Les textures DDS sont décodées avec Pillow, réduites à `max_texture` pixels (0 : taille d'origine) et dédupliquées.
"""
import io
import json
import re
import shutil
import struct
from pathlib import Path

import numpy as np
from PIL import Image

from kn5 import Kn5

DIFFUSE_SAMPLERS = ("txDiffuse", "txBase", "txDetail", "txDetailR", "txMask")
DETAIL_LAYERS = (("txDetailR", "multR", 0), ("txDetailG", "multG", 1),
                 ("txDetailB", "multB", 2), ("txDetailA", "multA", 3))
DETAIL_TILE_METERS = 6.0
MASKED_SHADERS = re.compile(r"(AT($|_)|_AT|Tree|Grass)", re.I)


def to_godot(points):
    """Repère AC (Y haut) -> Godot : (x, y, z) -> (z, y, -x)."""
    return np.stack((points[..., 2], points[..., 1], -points[..., 0]), axis=-1)


class _Builder:
    def __init__(self):
        self.chunks, self.views, self.accessors = [], [], []
        self.images, self.textures, self.materials, self.nodes, self.meshes = [], [], [], [], []
        self.image_index, self.material_index = {}, {}
        self.uv_stats = {}  # (kn5, matériau) -> [aire 3D, aire UV]
        self.uses_transform = False
        self.size = 0
        self.shaders = {}       # nom du matériau GLB -> paramètres du shader Godot (materials.json)
        self.shader_files = {}  # (kn5, texture) -> chemin relatif exporté
        self.assets_dir = None  # dossier des textures des shaders (à côté du GLB)
        self.max_texture = 0

    def view(self, blob, target=None):
        pad = (-len(blob)) % 4
        self.chunks.append(blob + b"\0" * pad)
        entry = {"buffer": 0, "byteOffset": self.size, "byteLength": len(blob)}
        if target:
            entry["target"] = target
        self.size += len(blob) + pad
        self.views.append(entry)
        return len(self.views) - 1

    def accessor(self, array, component, kind, target, bounds=False):
        view = self.view(array.tobytes(), target)
        entry = {"bufferView": view, "componentType": component, "count": int(array.shape[0]),
                 "type": kind}
        if bounds:
            entry["min"], entry["max"] = array.min(0).tolist(), array.max(0).tolist()
        self.accessors.append(entry)
        return len(self.accessors) - 1


def _encode(image, max_size, quality=100):
    if max_size and max(image.size) > max_size:
        scale = max_size / max(image.size)
        image = image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))),
                             Image.LANCZOS)
    image = image.convert("RGBA")
    opaque = image.getchannel("A").getextrema()[0] == 255
    out = io.BytesIO()
    if opaque:
        image.convert("RGB").save(out, "JPEG", quality=quality, subsampling=0)
        return out.getvalue(), "image/jpeg", True
    image.save(out, "PNG", optimize=False)
    return out.getvalue(), "image/png", False


def _saturation(image):
    pixels = np.asarray(image.convert("RGB").resize((64, 64)), dtype=np.float64)
    high, low = pixels.max(axis=2), pixels.min(axis=2)
    return float(((high - low) / np.maximum(high, 1)).mean())


def _detail_layer(model, source, track_dir):
    """Les sols multicouches d'AC (herbe, terre) ont une base désaturée que le shader teinte avec
    des textures de détail répétées. Retourne la texture de détail dominante si la base est
    nettement moins colorée qu'elle, sinon None (routes : la base suffit)."""
    base = source.textures.get("txDiffuse")
    mask = source.textures.get("txMask")
    if not source.shader.startswith("ksMultilayer") or base is None:
        return None

    def load(name):
        raw = model.texture_bytes(name)
        if raw is None and (track_dir / "texture" / name).exists():
            raw = (track_dir / "texture" / name).read_bytes()
        return Image.open(io.BytesIO(raw)) if raw else None

    try:
        base_image = load(base)
        if base_image is None or _saturation(base_image) >= .2:
            return None
        weights = np.ones(4)
        mask_image = load(mask) if mask else None
        if mask_image is not None:
            weights = np.asarray(mask_image.convert("RGBA"), dtype=np.float64).reshape(-1, 4).mean(axis=0)
        best, best_weight = None, 0.
        for sampler, multiplier, channel in DETAIL_LAYERS:
            if sampler not in source.textures:
                continue
            weight = weights[channel] * source.properties.get(multiplier, 1.)
            if weight > best_weight:
                best, best_weight = source.textures[sampler], weight
        if best is None:
            return None
        detail = load(best)
        if detail is None or _saturation(detail) < _saturation(base_image) + .05:
            return None
        return best
    except Exception:
        return None


def _luminance(image):
    pixels = np.asarray(image.convert("RGB").resize((64, 64)), dtype=np.float64) / 255.0
    return float((np.power(pixels, 2.2) @ np.array([.299, .587, .114])).mean())


def _export_file(builder, model, track_dir, name, lossless):
    """Écrit une texture AC à côté du GLB pour les shaders Godot ; retourne son chemin relatif."""
    key = (str(model.path), name)
    if key in builder.shader_files:
        return builder.shader_files[key]
    raw = model.texture_bytes(name)
    if raw is None and (track_dir / "texture" / name).exists():
        raw = (track_dir / "texture" / name).read_bytes()
    result = None
    if raw is not None:
        try:
            image = Image.open(io.BytesIO(raw))
            image.load()
            if builder.max_texture and max(image.size) > builder.max_texture:
                scale = builder.max_texture / max(image.size)
                image = image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))),
                                     Image.LANCZOS)
            stem = re.sub(r"[^A-Za-z0-9_.-]", "_", Path(name).stem)
            builder.assets_dir.mkdir(parents=True, exist_ok=True)
            if lossless:  # masques et normales : les 4 canaux comptent
                file = f"{stem}.png"
                image.convert("RGBA").save(builder.assets_dir / file, "PNG")
            else:  # AC range la brillance dans l'alpha des diffuses : inutile ici
                file = f"{stem}.jpg"
                image.convert("RGB").save(builder.assets_dir / file, "JPEG", quality=95, subsampling=0)
            result = f"materials/{file}"
        except Exception:
            result = None
    builder.shader_files[key] = result
    return result


def _multilayer_shader(builder, model, track_dir, source, key, replace):
    """Paramètres du shader AcMultilayer.gdshader pour un matériau ksMultilayer*, ou None."""
    layers, mults, images = {}, [], []
    for sampler, multiplier, channel in DETAIL_LAYERS:
        if sampler in source.textures:
            layers[channel] = (sampler, float(source.properties.get(multiplier, 0.)))
    if not layers:
        return None
    active = {c: v for c, v in layers.items() if v[1] > 0} or {c: (v[0], 1.) for c, v in layers.items()}
    mean_mult = sum(v[1] for v in active.values()) / len(active)
    scale = _uv_scale(builder, key)
    entry = {"shader": "multilayer", "replaceBase": replace, "layers": [None] * 4,
             "layerEnabled": [0., 0., 0., 0.], "layerTile": [scale] * 4}
    for channel, (sampler, mult) in layers.items():
        path = _export_file(builder, model, track_dir, source.textures[sampler], False)
        if path is None:
            continue
        entry["layers"][channel] = path
        if channel in active:
            entry["layerEnabled"][channel] = 1.
            entry["layerTile"][channel] = scale * min(2., max(.5, active[channel][1] / mean_mult))
            images.append(Image.open(builder.assets_dir.parent / path))
    if not any(entry["layerEnabled"]):
        return None
    fallback = next(p for p in entry["layers"] if p)
    entry["layers"] = [p or fallback for p in entry["layers"]]
    entry["detailMean"] = float(np.mean([_luminance(i) for i in images]))
    mask = source.textures.get("txMask")
    entry["mask"] = _export_file(builder, model, track_dir, mask, True) if mask else None
    if entry["mask"] is None:
        return None
    base = source.textures.get("txDiffuse")
    if base and not base.lower().startswith("_blank"):
        entry["base"] = _export_file(builder, model, track_dir, base, False)
    if "txDetailNM" in source.textures:
        entry["normal"] = _export_file(builder, model, track_dir, source.textures["txDetailNM"], True)
    props = source.properties
    entry["detailStrength"] = float(min(1.2, props.get("magicMult", 1.) * .8))
    entry["roughness"] = float(max(.55, .95 - 4. * props.get("ksSpecular", .1)))
    entry["fresnelC"] = float(min(1., props.get("fresnelC", 0.) * 4.))
    entry["fresnelExp"] = float(max(1., props.get("fresnelEXP", 6.)))
    return entry


def _uv_scale(builder, key):
    area3d, area_uv = builder.uv_stats.get(key, (0., 0.))
    if area3d <= 0 or area_uv <= 0:
        return 1.0
    return max(1.0, float(np.sqrt(area3d / area_uv)) / DETAIL_TILE_METERS)


def _texture(builder, model, track_dir, name, max_size, report, failures):
    key = (str(model.path), name)
    if key in builder.image_index:
        return builder.image_index[key]
    raw = model.texture_bytes(name)
    if raw is None:
        external = track_dir / "texture" / name
        raw = external.read_bytes() if external.exists() else None
    result = None
    if raw is not None:
        try:
            image = Image.open(io.BytesIO(raw))
            image.load()
            data, mime, opaque = _encode(image, max_size)
            builder.images.append({"bufferView": builder.view(data), "mimeType": mime, "name": name})
            builder.textures.append({"source": len(builder.images) - 1})
            result = (len(builder.textures) - 1, opaque)
        except Exception as error:  # format DDS exotique ou fichier corrompu
            failures.append(f"{name} ({error})")
    else:
        failures.append(f"{name} (introuvable)")
    builder.image_index[key] = result
    return result


def _material(builder, model, track_dir, material_id, max_size, report, failures):
    key = (str(model.path), material_id)
    if key in builder.material_index:
        return builder.material_index[key]
    source = model.materials[material_id] if 0 <= material_id < len(model.materials) else None
    definition = {"name": source.name if source else "default",
                  "pbrMetallicRoughness": {"baseColorFactor": [.6, .6, .6, 1], "metallicFactor": 0,
                                           "roughnessFactor": .85}}
    if source is not None:
        sampler = next((s for s in DIFFUSE_SAMPLERS if s in source.textures), None)
        if sampler is None and source.textures:
            sampler = next(iter(source.textures))
        opaque = True
        texture_name = source.textures[sampler] if sampler is not None else None
        detail = _detail_layer(model, source, track_dir)
        if detail is None and texture_name is not None and texture_name.lower().startswith("_blank") \
                and "txDetail" in source.textures:
            # ksPerPixelMultiMap & co : base vide, la vraie texture (herbe, terre) est dans txDetail, répétée.
            detail = source.textures["txDetail"]
        if detail is not None:
            texture_name = detail
        if source.shader.startswith("ksMultilayer"):
            parameters = _multilayer_shader(builder, model, track_dir, source, key, detail is not None)
            if parameters is not None:
                definition["name"] = f"ac_ml_{len(builder.shaders)}"
                builder.shaders[definition["name"]] = parameters
        if texture_name is not None:
            found = _texture(builder, model, track_dir, texture_name, max_size, report, failures)
            if found is not None:
                info = {"index": found[0]}
                if detail is not None:
                    scale = _uv_scale(builder, key)
                    info["extensions"] = {"KHR_texture_transform": {"scale": [scale, scale]}}
                    builder.uses_transform = True
                    builder.tinted = getattr(builder, "tinted", 0) + 1
                definition["pbrMetallicRoughness"]["baseColorTexture"] = info
                definition["pbrMetallicRoughness"]["baseColorFactor"] = [1, 1, 1, 1]
                opaque = found[1]
        shader = source.shader
        if "Reflection" in shader or source.alpha_blend or "Alpha" in shader:
            definition["alphaMode"] = "BLEND"
            definition["doubleSided"] = True
            if "Reflection" in shader:
                definition["pbrMetallicRoughness"]["baseColorFactor"][3] = .5
        elif (source.alpha_tested or MASKED_SHADERS.search(shader)) and not opaque:
            definition["alphaMode"] = "MASK"
            definition["alphaCutoff"] = float(source.properties.get("ksAlphaRef", .5)) or .5
            definition["doubleSided"] = True
    builder.materials.append(definition)
    builder.material_index[key] = len(builder.materials) - 1
    return builder.material_index[key]


def _is_null_material(model, node):
    """Matériau NULL d'AC : surface de collision sans rendu."""
    materials = getattr(model, "materials", [])
    return 0 <= node.material_id < len(materials) and materials[node.material_id].name.strip().upper() == "NULL"


def export_textured_glb(models, track_dir, destination, is_physical, max_texture, report, keep_physical=None):
    """Écrit le GLB et retourne le nombre de triangles exportés (0 : rien d'exportable).
    `keep_physical` (regex) garde au visuel les maillages physiques dont le nom correspond, hors matériau NULL."""
    keep_pattern = re.compile(keep_physical, re.IGNORECASE) if keep_physical else None

    def kept_physical(name):
        return keep_pattern is not None and is_physical(name) and keep_pattern.search(name) is not None

    builder, failures, triangles = _Builder(), [], 0
    builder.assets_dir, builder.max_texture = Path(destination).parent / "materials", max_texture
    shutil.rmtree(builder.assets_dir, ignore_errors=True)  # textures des shaders d'un import précédent
    for path, offset in models:
        try:
            model = Kn5(path, lambda name: (not is_physical(name) or kept_physical(name))
                        and not name.startswith("AC_"))
        except ValueError as error:
            report.warn(f"{Path(path).name} ignoré pour le visuel : {error}")
            continue
        with model:
            model.path = path
            items, forced = [], 0
            for node, world in model.walk():
                if node.kind == 2 and node.positions is not None and node.visible:
                    if kept_physical(node.name):
                        if _is_null_material(model, node):
                            continue
                        forced += 1
                    positions = node.positions.astype(np.float64) @ world[:3, :3].T + world[:3, 3] + offset
                    normals = node.normals.astype(np.float64) @ world[:3, :3].T
                    items.append((model, node, to_godot(positions), to_godot(normals)))
            if not items:
                continue
            report.info(f"{Path(path).name} : {len(items)} maillages visuels"
                        + (f" dont {forced} physiques gardés (--visual-keep-physical)" if forced else ""))
            # Les textures sont décodées tant que le fichier est ouvert.
            _flush(builder, items, track_dir, max_texture, report, failures)
            triangles += sum(len(item[1].indices) for item in items)
    if not builder.meshes:
        return 0
    if failures:
        report.warn(f"{len(failures)} texture(s) non décodée(s), matériau gris utilisé : " +
                    ", ".join(failures[:6]) + (" …" if len(failures) > 6 else ""))
    blob = b"".join(builder.chunks)
    document = {"asset": {"version": "2.0", "generator": "RacingGame import_ac_track.py"},
                "scene": 0, "scenes": [{"nodes": list(range(len(builder.nodes)))}],
                "nodes": builder.nodes, "meshes": builder.meshes, "materials": builder.materials,
                "accessors": builder.accessors, "bufferViews": builder.views,
                "buffers": [{"byteLength": len(blob)}]}
    if builder.uses_transform:
        document["extensionsUsed"] = ["KHR_texture_transform"]
    if getattr(builder, "tinted", 0):
        report.info(f"Sols multicouches approchés par leur texture de détail : {builder.tinted} matériau(x)")
    if builder.images:
        document["images"], document["textures"] = builder.images, builder.textures
        document["samplers"] = [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}]
        for texture in builder.textures:
            texture["sampler"] = 0
    text = json.dumps(document, separators=(",", ":")).encode()
    text += b" " * ((-len(text)) % 4)
    with open(destination, "wb") as stream:
        stream.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(text) + 8 + len(blob)))
        stream.write(struct.pack("<I4s", len(text), b"JSON") + text)
        stream.write(struct.pack("<I4s", len(blob), b"BIN\0"))
        for chunk in builder.chunks:
            stream.write(chunk)
    shaders_file = Path(destination).parent / "materials.json"
    if builder.shaders:
        shaders_file.write_text(json.dumps({"schemaVersion": 1, "materials": builder.shaders}, indent=1),
                                encoding="utf-8")
        report.info(f"Shaders Godot : {len(builder.shaders)} matériau(x) multicouches (materials.json)")
    else:
        shaders_file.unlink(missing_ok=True)
    report.info(f"Visuel texturé : {len(builder.meshes)} maillages, {len(builder.materials)} matériaux, "
                f"{len(builder.images)} images, {len(blob) / 1e6:.0f} Mo")
    return triangles


def _flush(builder, items, track_dir, max_texture, report, failures):
    # L'orientation des faces suit les normales stockées dans le fichier : la majorité décide.
    votes = [0, 0]
    for _, node, positions, normals in items:
        tri = node.indices.astype(np.int64)
        face = np.cross(positions[tri[:, 1]] - positions[tri[:, 0]], positions[tri[:, 2]] - positions[tri[:, 0]])
        agree = np.einsum("ij,ij->i", face, normals[tri].sum(axis=1))
        votes[0] += int((agree > 0).sum())
        votes[1] += int((agree < 0).sum())
    flip = votes[1] > votes[0]
    for model, node, positions, _ in items:
        tri = node.indices.astype(np.int64)[:20000]
        uv = node.uvs.astype(np.float64)
        area3d = np.linalg.norm(np.cross(positions[tri[:, 1]] - positions[tri[:, 0]],
                                         positions[tri[:, 2]] - positions[tri[:, 0]]), axis=1).sum() / 2
        e1, e2 = uv[tri[:, 1]] - uv[tri[:, 0]], uv[tri[:, 2]] - uv[tri[:, 0]]
        area_uv = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2
        stats = builder.uv_stats.setdefault((str(model.path), node.material_id), [0., 0.])
        stats[0] += area3d
        stats[1] += area_uv
    for model, node, positions, normals in items:
        indices = node.indices[:, ::-1] if flip else node.indices
        material = _material(builder, model, track_dir, node.material_id, max_texture, report, failures)
        length = np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
        attributes = {
            "POSITION": builder.accessor(positions.astype("<f4"), 5126, "VEC3", 34962, bounds=True),
            "NORMAL": builder.accessor((normals / length).astype("<f4"), 5126, "VEC3", 34962),
            "TEXCOORD_0": builder.accessor(node.uvs.astype("<f4"), 5126, "VEC2", 34962)}
        primitive = {"attributes": attributes, "material": material,
                     "indices": builder.accessor(np.ascontiguousarray(indices, dtype="<u2").reshape(-1),
                                                 5123, "SCALAR", 34963)}
        builder.meshes.append({"name": node.name, "primitives": [primitive]})
        builder.nodes.append({"name": node.name, "mesh": len(builder.meshes) - 1})
    report.info(f"  orientation des faces visuelles : {'inversée' if flip else 'conservée'}")
