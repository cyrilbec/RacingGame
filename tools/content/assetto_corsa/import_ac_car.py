"""Import d'une voiture Assetto Corsa (.kn5 + skin) vers un GLB texturé en repère GLB/Godot.

Usage : python -I tools/content/assetto_corsa/import_ac_car.py <dossier_mod> --out <fichier.glb>
            [--skin <nom>] [--max-texture 2048] [--max-texture-other N] [--map <table.json>]
            [--report <fichier.json>]

La hiérarchie du kn5 est gardée avec ses
matrices locales (les sommets restent en repère local) ; la conversion AC -> GLB (x, y, z) -> (-x, y, -z)
est une rotation de 180 degrés autour de Y appliquée aux nœuds de premier niveau (pas de miroir).
Un dummy dont l'unique enfant est un maillage de même nom est fusionné avec lui.

Table `--map` : `{ "NOM_AC": "NomJeu", ... }` renomme des nœuds ; une entrée absente du kn5 fait échouer
l'outil. Clés réservées (préfixe `_`) :
  `_skip`     : liste de nœuds (et de leurs enfants) à ne pas exporter ;
  `_reparent` : { "NOM_AC": "NOM_AC_PARENT" } déplace un nœud sous un autre en gardant sa pose monde ;
  `_groups`   : { "NomGroupe": { "parent": "NOM_AC", "members": ["NOM_AC", ...] } } crée un nœud vide sous
                `parent` et y déplace les membres (pose monde conservée).
Les textures du kn5 sont remplacées par celles de `skins/<skin>/` de même nom (insensible à la casse).
"""
import argparse
import io
import json
import os
import re
import struct
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kn5 import Kn5  # noqa: E402
from ac_visual import _Builder, _encode  # noqa: E402
from ac_car_inventory import find_main_kn5  # noqa: E402
from ac_car_data import parse_ini, floats, ac_to_glb  # noqa: E402

ROT = np.diag([-1.0, 1.0, -1.0, 1.0])  # AC -> GLB, déterminant +1
DAMAGE_RE = re.compile(r"(_damage|^damage_|_dirt)", re.I)
IGNORED_RE = re.compile(r"(shadow|_lod_|^AC_)", re.I)
MASKED_RE = re.compile(r"AT($|_)")
GLASS_RE = re.compile(r"(Alpha|glass|Windscreen)", re.I)
BODY_TEXTURE_RE = re.compile(r"^(ext_skin|carpaint|ext_banner|ext_wingmetal)", re.I)
BLANK_RE = re.compile(r"^(null|_blank|flat_nm)", re.I)


class GNode:
    def __init__(self, name, matrix, mesh=None):
        self.name, self.matrix, self.mesh = name, matrix, mesh
        self.children, self.parent = [], None

    def add(self, child):
        child.parent = self
        self.children.append(child)

    def detach(self):
        self.parent.children.remove(self)
        self.parent = None

    def world(self):
        return np.eye(4) if self.parent is None else self.parent.world() @ self.matrix

    def walk(self):
        yield self
        for child in self.children:
            yield from child.walk()


# ---------------------------------------------------------------- arbre

def _is_identity(matrix):
    return np.allclose(matrix, np.eye(4), atol=1e-7)


def _all_hidden(node):
    meshes = [n for n in _kn5_walk(node) if n.kind == 2]
    return bool(meshes) and not any(n.visible for n in meshes)


def _kn5_walk(node):
    yield node
    for child in node.children:
        yield from _kn5_walk(child)


def build_tree(kn5, skips, notes):
    """Arbre GNode (repère AC, matrices locales) sous une racine virtuelle."""
    root = GNode("", np.eye(4))
    skipped = set()

    def convert(source, parent):
        name = source.name
        if name in skips:
            skipped.add(name)
            return
        if IGNORED_RE.search(name):
            notes["ignorés (ombre, LOD)"].append(name)
            return
        if DAMAGE_RE.search(name) and (_all_hidden(source) if source.kind == 1 else not source.visible):
            notes["ignorés (dégâts, saleté invisibles)"].append(name)
            return
        if source.kind == 2:
            if source.positions is None or source.indices is None or len(source.indices) == 0:
                return
            node = GNode(name, np.eye(4), source)
        else:
            node = GNode(name, source.matrix.copy())
        parent.add(node)
        for child in source.children:
            convert(child, node)

    convert(kn5.root, root)
    for name in skips - skipped:
        notes["_skip absents"].append(name)
    return root


def collapse(root):
    """Fusionne un dummy et son unique enfant maillage de même nom et de matrice identité."""
    for node in list(root.walk()):
        if node.mesh is None and len(node.children) == 1:
            child = node.children[0]
            if child.mesh is not None and child.name == node.name and not child.children:
                node.mesh = child.mesh
                node.children = []


def prune(root, keep):
    """Retire les dummies sans maillage dans leur sous-arbre, sauf ceux de la table."""
    changed = True
    while changed:
        changed = False
        for node in list(root.walk()):
            if node.parent is not None and node.mesh is None and not node.children and node.name not in keep:
                node.detach()
                changed = True


def find(root, name):
    found = [n for n in root.walk() if n.name == name and n.parent is not None]
    return found[0] if found else None


def apply_map(root, table):
    """Applique `_skip` (déjà fait à la construction), `_groups`, `_reparent` puis les renommages."""
    missing = []

    def move(node, parent):
        world = node.world()
        node.detach()
        parent.add(node)
        node.matrix = np.linalg.inv(parent.world()) @ world

    for group, spec in table.get("_groups", {}).items():
        parent = find(root, spec["parent"])
        if parent is None:
            missing.append(spec["parent"])
            continue
        holder = GNode(group, np.eye(4))
        parent.add(holder)
        for member in spec["members"]:
            node = find(root, member)
            if node is None:
                missing.append(member)
            else:
                move(node, holder)
    for name, parent_name in table.get("_reparent", {}).items():
        node, parent = find(root, name), find(root, parent_name)
        for label, found in ((name, node), (parent_name, parent)):
            if found is None:
                missing.append(label)
        if node is not None and parent is not None:
            move(node, parent)
    for old, new in table.items():
        if old.startswith("_"):
            continue
        node = find(root, old)
        if node is None:
            missing.append(old)
        else:
            node.name = new
    return missing


# ---------------------------------------------------------------- textures

class Textures:
    def __init__(self, kn5, mod, skin_dir, max_texture, max_other):
        self.kn5, self.max_texture, self.max_other = kn5, max_texture, max_other
        self.kn5_names = {n.lower(): n for n in kn5.texture_names}
        self.skin = {}
        if skin_dir and os.path.isdir(skin_dir):
            self.skin = {f.lower(): os.path.join(skin_dir, f) for f in os.listdir(skin_dir)}
        self.extra = {}
        tex_dir = os.path.join(mod, "texture")
        if os.path.isdir(tex_dir):
            self.extra = {f.lower(): os.path.join(tex_dir, f) for f in os.listdir(tex_dir)}
        self.cache, self.failures, self.replaced = {}, [], []

    def raw(self, name):
        key = name.lower()
        if key in self.skin:
            self.replaced.append(name)
            with open(self.skin[key], "rb") as f:
                return f.read()
        if key in self.kn5_names:
            return self.kn5.texture_bytes(self.kn5_names[key])
        if key in self.extra:
            with open(self.extra[key], "rb") as f:
                return f.read()
        return None

    def image(self, name):
        raw = self.raw(name)
        if raw is None:
            self.failures.append(f"{name} (introuvable)")
            return None
        try:
            image = Image.open(io.BytesIO(raw))
            image.load()
            return image
        except Exception as error:
            self.failures.append(f"{name} ({error})")
            return None

    def limit(self, name):
        return self.max_texture if BODY_TEXTURE_RE.match(name) else self.max_other

    def add(self, builder, name, kind, opaque):
        """Ajoute une texture au GLB ; retourne (index texture, opaque) ou None."""
        key = (name.lower(), kind, opaque)
        if key in self.cache:
            return self.cache[key]
        result = None
        image = self.image(name)
        if image is not None:
            image = image.convert("RGBA")
            limit = self.limit(name)
            if kind == "maps":
                # R spéculaire, G brillance, B réflexion (AC) -> R 255, G = 1 - brillance, B = 0 (métal nul)
                maps = np.asarray(image.convert("RGB"), dtype=np.uint8)
                packed = np.empty_like(maps)
                packed[..., 0], packed[..., 1], packed[..., 2] = 255, 255 - maps[..., 1], 0
                image = Image.fromarray(packed, "RGB")
            elif kind == "normal":
                # Les normales d'AC suivent la convention DirectX : G inversé pour glTF.
                normals = np.asarray(image.convert("RGB"), dtype=np.uint8).copy()
                normals[..., 1] = 255 - normals[..., 1]
                image = Image.fromarray(normals, "RGB")
            elif opaque:  # l'alpha d'un diffuse opaque d'AC porte la brillance : on l'ignore
                image = image.convert("RGB")
            data, mime, is_opaque = _encode(image, limit, 100 if kind == "color" else 92)
            builder.images.append({"bufferView": builder.view(data), "mimeType": mime, "name": name})
            builder.textures.append({"source": len(builder.images) - 1})
            result = (len(builder.textures) - 1, is_opaque)
        self.cache[key] = result
        return result



def _bake(self, builder, diffuse, detail, multiplier, level=1.0):
    """Habitacle (shaders MultiMap) : txDiffuse n'est qu'une occlusion grise et la matière vient de txDetail.
    Détail à l'échelle de l'objet (multiplicateur <= 1,5) : couleur du détail modulée par l'occlusion normalisée ;
    détail tuilé (cuir, carbone, plastique) : couleur moyenne du détail modulée par l'occlusion normalisée."""
    key = ("bake", diffuse.lower(), detail.lower(), float(multiplier) <= 1.5, level)
    if key in self.cache:
        return self.cache[key]
    occlusion, tile = self.image(diffuse), self.image(detail)
    result = None
    if occlusion is not None and tile is not None:
        ao = np.asarray(occlusion.convert("L"), dtype=np.float32) / 255.0
        ao = np.clip(ao / max(float(ao.mean()), 1e-3), 0.0, 1.5)[..., None]
        colour = tile.convert("RGB")
        if float(multiplier) <= 1.5:
            colour = colour.resize((ao.shape[1], ao.shape[0]), Image.BILINEAR)
            base = np.asarray(colour, dtype=np.float32) / 255.0
        else:
            base = (np.asarray(colour, dtype=np.float32) / 255.0).reshape(-1, 3).mean(axis=0)
            if "scratches" in detail.lower():
                base = base * 0.3  # simple texture de rayures (claire) : le plastique de la planche est noir mat
        image = Image.fromarray((np.clip(base * ao * level, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), "RGB")
        data, mime, _ = _encode(image, self.limit(diffuse), 100)
        builder.images.append({"bufferView": builder.view(data), "mimeType": mime, "name": f"{diffuse}+{detail}"})
        builder.textures.append({"source": len(builder.images) - 1})
        result = len(builder.textures) - 1
    self.cache[key] = result
    return result


Textures.bake = _bake


def roughness_from_exponent(exponent):
    """Exposant de Blinn-Phong d'AC (ksSpecularEXP) -> rugosité glTF (alpha = r^2 = sqrt(2 / (n + 2)))."""
    return float(min(1.0, max(0.05, (2.0 / (max(exponent, 0.0) + 2.0)) ** 0.25)))


def make_material(builder, textures, source):
    shader = source.shader
    blend = bool(source.alpha_blend) or bool(GLASS_RE.search(shader))
    masked = (source.alpha_tested or bool(MASKED_RE.search(shader))) and not blend
    pbr = {"baseColorFactor": [.6, .6, .6, 1], "metallicFactor": 0,
           "roughnessFactor": roughness_from_exponent(source.properties.get("ksSpecularEXP", 80.0))}
    definition = {"name": source.name, "pbrMetallicRoughness": pbr}
    diffuse = source.textures.get("txDiffuse")
    detail = source.textures.get("txDetail")
    baked = None
    if (source.name.startswith("INT_") and diffuse and detail and not BLANK_RE.match(diffuse) and not BLANK_RE.match(detail)
            and "MultiMap" in shader and (source.properties.get("useDetail") or "occlusion" in diffuse.lower())
            and not (blend or masked)):
        # Sans useDetail (arceau métallique), AC n'applique pas le détail : la pièce est sombre, on atténue la couleur du détail.
        baked = textures.bake(builder, diffuse, detail, source.properties.get("detailUVMultiplier", 1.0),
                              1.0 if source.properties.get("useDetail") else 0.35)
    if baked is not None:
        pbr["baseColorTexture"] = {"index": baked}
        pbr["baseColorFactor"] = [1, 1, 1, 1]
    elif diffuse and not BLANK_RE.match(diffuse):
        found = textures.add(builder, diffuse, "color", not (blend or masked))
        if found is not None:
            pbr["baseColorTexture"] = {"index": found[0]}
            pbr["baseColorFactor"] = [1, 1, 1, 1]
            if masked and found[1]:
                masked = False  # aucune transparence dans la texture
    maps = source.textures.get("txMaps")
    if maps and not BLANK_RE.match(maps):
        found = textures.add(builder, maps, "maps", True)
        if found is not None:
            pbr["metallicRoughnessTexture"] = {"index": found[0]}
            pbr["roughnessFactor"] = 1.0
    normal = source.textures.get("txNormal")
    if normal and not BLANK_RE.match(normal):
        found = textures.add(builder, normal, "normal", True)
        if found is not None:
            definition["normalTexture"] = {"index": found[0]}
    emissive = source.vectors.get("ksEmissive", (0, 0, 0))
    if any(v > 0 for v in emissive):
        peak = max(1.0, max(emissive))
        definition["emissiveFactor"] = [float(min(1.0, v / peak)) for v in emissive]
    if blend:
        definition["alphaMode"] = "BLEND"
        definition["doubleSided"] = True
    elif masked:
        definition["alphaMode"] = "MASK"
        definition["alphaCutoff"] = 0.5
        definition["doubleSided"] = True
    return definition


# ---------------------------------------------------------------- GLB

def face_flip(mesh):
    """Vrai si la majorité des faces du maillage tourne à l'opposé de ses normales stockées.

    Décidé maillage par maillage : le kn5 contient des pièces posées en miroir dont l'ordre des sommets est
    inverse de celui des autres (portière gauche de l'habitacle, pneus gauches) ; le moteur les éliminerait
    comme faces arrière."""
    tri = mesh.indices.astype(np.int64)
    p = mesh.positions.astype(np.float64)
    face = np.cross(p[tri[:, 1]] - p[tri[:, 0]], p[tri[:, 2]] - p[tri[:, 0]])
    agree = np.einsum("ij,ij->i", face, mesh.normals.astype(np.float64)[tri].sum(axis=1))
    return int((agree < 0).sum()) > int((agree > 0).sum())


def write_glb(root, kn5, textures, destination, report):
    builder = _Builder()
    material_index, nodes, mesh_count, flipped = {}, [], 0, 0

    def emit(gnode, top):
        nonlocal mesh_count, flipped
        entry = {"name": gnode.name}
        matrix = ROT @ gnode.matrix if top else gnode.matrix
        if not _is_identity(matrix):
            entry["matrix"] = matrix.T.reshape(-1).astype(float).tolist()
        index = len(nodes)
        nodes.append(entry)
        if gnode.mesh is not None:
            source = gnode.mesh
            if source.material_id not in material_index:
                material = (kn5.materials[source.material_id]
                            if 0 <= source.material_id < len(kn5.materials) else None)
                if material is None:
                    builder.materials.append({"name": "default", "pbrMetallicRoughness": {
                        "baseColorFactor": [.6, .6, .6, 1], "metallicFactor": 0, "roughnessFactor": .85}})
                else:
                    builder.materials.append(make_material(builder, textures, material))
                material_index[source.material_id] = len(builder.materials) - 1
            flip = face_flip(source)
            flipped += flip
            indices = source.indices[:, ::-1] if flip else source.indices
            attributes = {
                "POSITION": builder.accessor(source.positions.astype("<f4"), 5126, "VEC3", 34962, bounds=True),
                "NORMAL": builder.accessor(source.normals.astype("<f4"), 5126, "VEC3", 34962),
                "TEXCOORD_0": builder.accessor(source.uvs.astype("<f4"), 5126, "VEC2", 34962)}
            primitive = {"attributes": attributes, "material": material_index[source.material_id],
                         "indices": builder.accessor(np.ascontiguousarray(indices, dtype="<u2").reshape(-1),
                                                     5123, "SCALAR", 34963)}
            builder.meshes.append({"name": gnode.name, "primitives": [primitive]})
            entry["mesh"] = len(builder.meshes) - 1
            mesh_count += 1
        kids = [emit(child, False) for child in gnode.children]
        if kids:
            entry["children"] = kids
        return index

    scene = [emit(child, True) for child in root.children]
    blob = b"".join(builder.chunks)
    document = {"asset": {"version": "2.0", "generator": "RacingGame import_ac_car.py"},
                "scene": 0, "scenes": [{"nodes": scene}], "nodes": nodes, "meshes": builder.meshes,
                "materials": builder.materials, "accessors": builder.accessors,
                "bufferViews": builder.views, "buffers": [{"byteLength": len(blob)}]}
    if builder.images:
        document["images"], document["textures"] = builder.images, builder.textures
        document["samplers"] = [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}]
        for texture in builder.textures:
            texture["sampler"] = 0
    text = json.dumps(document, separators=(",", ":")).encode()
    text += b" " * ((-len(text)) % 4)
    os.makedirs(os.path.dirname(os.path.abspath(destination)), exist_ok=True)
    with open(destination, "wb") as stream:
        stream.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(text) + 8 + len(blob)))
        stream.write(struct.pack("<I4s", len(text), b"JSON") + text)
        stream.write(struct.pack("<I4s", len(blob), b"BIN\0"))
        for chunk in builder.chunks:
            stream.write(chunk)
    report.update(meshes=mesh_count, nodes=len(nodes), materials=len(builder.materials),
                  images=len(builder.images), bytes=os.path.getsize(destination),
                  meshesFlipped=flipped)


# ---------------------------------------------------------------- marqueurs (hors GLB)

def mesh_bounds_glb(root, names):
    """Boîtes englobantes (repère GLB) des maillages portant ces noms (avant renommage : noms AC)."""
    boxes = []
    for node in root.walk():
        if node.mesh is not None and node.name in names:
            world = ROT @ node.world()
            points = node.mesh.positions.astype(np.float64) @ world[:3, :3].T + world[:3, 3]
            boxes.append(points)
    return np.concatenate(boxes) if boxes else None


def markers(mod, root):
    """Positions (repère GLB, mètres) des marqueurs que le GLB ne contient pas."""
    result = {}
    car_path = os.path.join(mod, "data", "car.ini")
    if os.path.isfile(car_path):
        car = parse_ini(car_path)
        eyes = floats(car["GRAPHICS"]["DRIVEREYES"])
        result["DriverEye"] = [round(v, 4) for v in ac_to_glb(eyes)]
    pin = mesh_bounds_glb(root, {"EXT_Wiperpin"})
    if pin is not None:
        center = (pin.min(0) + pin.max(0)) / 2
        result["WiperPivot"] = [round(float(v), 4) for v in center]
        result["WiperMotor"] = [round(float(v), 4) for v in center]
    lights_path = os.path.join(mod, "data", "lights.ini")
    if os.path.isfile(lights_path):
        lights = parse_ini(lights_path)
        names = {s["NAME"] for key, s in lights.items() if key.startswith("BRAKE_") and "NAME" in s}
        points = mesh_bounds_glb(root, names)
        if points is not None:
            for label, side in (("BrakeLightLeft", points[:, 0] < 0), ("BrakeLightRight", points[:, 0] >= 0)):
                if side.any():
                    sel = points[side]
                    result[label] = [round(float((sel.min(0)[i] + sel.max(0)[i]) / 2), 4) for i in range(3)]
    return result


# ---------------------------------------------------------------- principal

def pick_skin(mod, skin):
    skins = os.path.join(mod, "skins")
    if not os.path.isdir(skins):
        return None
    names = sorted((d for d in os.listdir(skins) if os.path.isdir(os.path.join(skins, d))), key=str.lower)
    if skin is None:
        skin = names[0] if names else None
    elif skin not in names:
        raise SystemExit(f"Skin inconnu : {skin} (disponibles : {', '.join(names)})")
    return None if skin is None else (skin, os.path.join(skins, skin))


def flatten_root(root):
    """Remonte les enfants d'un unique dummy racine (ex. « FBX: x.fbx ») au premier niveau, pose conservée."""
    while len(root.children) == 1 and root.children[0].mesh is None:
        top = root.children[0]
        for child in list(top.children):
            child.matrix = top.matrix @ child.matrix
            child.detach()
            root.add(child)
        top.detach()


def import_car(mod, out, skin=None, max_texture=2048, max_other=None, table=None):
    """Convertit le mod ; retourne (rapport, marqueurs). Lève SystemExit si la table cite un nœud absent."""
    table = table or {}
    max_other = max_texture if max_other is None else max_other
    notes = {"ignorés (ombre, LOD)": [], "ignorés (dégâts, saleté invisibles)": [], "_skip absents": []}
    chosen = pick_skin(mod, skin)
    with Kn5(find_main_kn5(mod)) as kn5:
        root = build_tree(kn5, set(table.get("_skip", [])), notes)
        collapse(root)
        keep = set(table) | set(table.get("_reparent", {}).values())
        missing = apply_map(root, table)
        if missing:
            raise SystemExit("Nœuds de la table absents du kn5 : " + ", ".join(sorted(set(missing))))
        prune(root, keep)
        flatten_root(root)
        textures = Textures(kn5, mod, chosen[1] if chosen else None, max_texture, max_other)
        report = {"skin": chosen[0] if chosen else None, "notes": notes}
        write_glb(root, kn5, textures, out, report)
        report["textureFailures"] = textures.failures
        report["textureReplacedBySkin"] = sorted(set(textures.replaced))
        names = [n.name for n in root.walk() if n.parent is not None]
        report["duplicateNames"] = sorted({n for n in names if names.count(n) > 1})
        # Les marqueurs se lisent dans l'arbre avant renommage : la table n'a renommé que des nœuds hors liste.
        report["markers"] = markers(mod, root)
    return report


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("mod")
    parser.add_argument("--out", required=True)
    parser.add_argument("--skin")
    parser.add_argument("--max-texture", type=int, default=2048)
    parser.add_argument("--max-texture-other", type=int,
                        help="plafond des textures hors carrosserie (défaut : --max-texture)")
    parser.add_argument("--map")
    parser.add_argument("--report")
    args = parser.parse_args(argv)
    table = {}
    if args.map:
        with open(args.map, encoding="utf-8") as f:
            table = json.load(f)
    report = import_car(args.mod, args.out, args.skin, args.max_texture, args.max_texture_other, table)
    text = json.dumps(report, indent=1, ensure_ascii=False)
    if args.report:
        os.makedirs(os.path.dirname(os.path.abspath(args.report)), exist_ok=True)
        with open(args.report, "w", encoding="utf-8") as f:
            f.write(text)
    print(f"{args.out} : {report['meshes']} maillages, {report['materials']} matériaux, "
          f"{report['images']} images, {report['bytes'] / 1e6:.1f} Mo, skin {report['skin']}")
    for label, values in report["notes"].items():
        if values:
            print(f"{label} : {len(values)}")
    for failure in report["textureFailures"]:
        print("texture non décodée : " + failure)
    print("marqueurs (repère GLB) : " + json.dumps(report["markers"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
