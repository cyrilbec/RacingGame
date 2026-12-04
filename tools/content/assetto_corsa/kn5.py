"""Lecteur minimal de fichiers Assetto Corsa .kn5 (géométrie et noms de nœuds).

Les textures ne sont pas décodées : elles sont sautées. Seuls les nœuds, leurs
matrices locales et les maillages (positions, normales, UV, indices) sont lus.
Les maillages skinnés sont ignorés (ils ne servent pas aux circuits).
"""
import mmap
import struct
from dataclasses import dataclass, field

import numpy as np


@dataclass
class Kn5Material:
    name: str
    shader: str
    properties: dict = field(default_factory=dict)
    textures: dict = field(default_factory=dict)
    vectors: dict = field(default_factory=dict)  # propriété -> (x, y, z) : le vec3 qui suit la valeur scalaire
    alpha_blend: int = 0
    alpha_tested: bool = False


@dataclass
class Kn5Node:
    kind: int  # 1 dummy, 2 mesh, 3 skinned
    name: str
    matrix: np.ndarray = None  # 4x4, convention colonne-vecteur (translation en [:3, 3])
    children: list = field(default_factory=list)
    positions: np.ndarray = None
    normals: np.ndarray = None
    uvs: np.ndarray = None
    indices: np.ndarray = None
    material_id: int = -1
    visible: bool = True


class _Reader:
    def __init__(self, data):
        self.data, self.pos = data, 0

    def take(self, n):
        chunk = self.data[self.pos:self.pos + n]
        if len(chunk) != n:
            raise ValueError("Fichier KN5 tronqué")
        self.pos += n
        return chunk

    def i32(self):
        return struct.unpack("<i", self.take(4))[0]

    def u8(self):
        return self.take(1)[0]

    def f32(self):
        return struct.unpack("<f", self.take(4))[0]

    def string(self):
        return self.take(self.i32()).decode("utf-8", "replace")

    def skip(self, n):
        if self.pos + n > len(self.data):
            raise ValueError("Fichier KN5 tronqué")
        self.pos += n


class Kn5:
    def __init__(self, path, keep_mesh=None):
        """`keep_mesh(nom)` filtre les maillages dont on charge les sommets ; les autres
        restent des nœuds sans géométrie (utile pour ignorer le décor visuel volumineux)."""
        self._keep = keep_mesh or (lambda name: True)
        self._stream = open(path, "rb")
        self._data = mmap.mmap(self._stream.fileno(), 0, access=mmap.ACCESS_READ)
        try:
            self._parse(path, _Reader(self._data))
        except BaseException:
            self.close()
            raise

    def close(self):
        self._data.close()
        self._stream.close()

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()

    def texture_bytes(self, name):
        """Octets bruts (DDS, PNG ou JPEG) d'une texture embarquée, ou None."""
        found = self.textures.get(name)
        return None if found is None else bytes(self._data[found[0]:found[0] + found[1]])

    def _parse(self, path, r):
        if r.take(6) != b"sc6969":
            raise ValueError(f"{path}: pas un fichier KN5")
        self.version = r.i32()
        if self.version > 5:
            r.i32()
        self.texture_names, self.textures = [], {}
        for _ in range(r.i32()):
            r.i32()
            name = r.string()
            size = r.i32()
            self.texture_names.append(name)
            self.textures[name] = (r.pos, size)
            r.skip(size)
        self.materials = [self._material(r) for _ in range(r.i32())]
        self.root = self._node(r)
        # Marqueur de fin des kn5 de mods récents (v6) ; le reste doit être vide.
        if r.pos != len(r.data) and bytes(r.data[r.pos:]) != b"AC_CENTRALE_DECRYPT":
            raise ValueError(f"{path}: {len(r.data) - r.pos} octets non lus (version {self.version})")

    def _material(self, r):
        material = Kn5Material(r.string(), r.string())
        material.alpha_blend = r.u8()
        if self.version > 2:
            material.alpha_tested = bool(r.u8())
            r.i32()
        for _ in range(r.i32()):
            name = r.string()
            material.properties[name] = struct.unpack("<f", r.take(4))[0]
            r.skip(8)  # vec2
            material.vectors[name] = struct.unpack("<3f", r.take(12))
            r.skip(16)  # vec4
        for _ in range(r.i32()):
            sampler, _slot = r.string(), r.i32()
            material.textures[sampler] = r.string()
        return material

    def _node(self, r):
        kind, name, children, _active = r.i32(), r.string(), r.i32(), r.u8()
        node = Kn5Node(kind, name)
        if kind == 1:
            node.matrix = np.frombuffer(r.take(64), "<f4").reshape(4, 4).T.astype(np.float64)
        elif kind == 2:
            r.u8()
            node.visible = bool(r.u8())
            if self.version > 3:
                r.u8()
            count = r.i32()
            keep = self._keep(name)
            if keep:
                vertices = np.frombuffer(r.take(count * 44), "<f4").reshape(count, 11).copy()
                node.positions, node.normals, node.uvs = vertices[:, :3], vertices[:, 3:6], vertices[:, 6:8]
            else:
                r.skip(count * 44)
            index_count = r.i32()
            if keep:
                node.indices = np.frombuffer(r.take(index_count * 2), "<u2").reshape(-1, 3).copy()
            else:
                r.skip(index_count * 2)
            node.material_id = r.i32()
            r.skip(4 + 8 + 12 + 4 + 1)  # couche, LOD, sphère englobante, drapeau de rendu
            node.matrix = np.eye(4)
        elif kind == 3:
            raise ValueError(f"Maillage skinné non pris en charge : {name}")
        else:
            raise ValueError(f"Type de nœud KN5 inconnu {kind} ({name})")
        node.children = [self._node(r) for _ in range(children)]
        return node

    def walk(self):
        """Parcourt les nœuds en donnant (nœud, matrice monde 4x4)."""
        stack = [(self.root, np.eye(4))]
        while stack:
            node, parent = stack.pop()
            world = parent @ node.matrix if node.kind == 1 else parent
            yield node, world
            stack.extend((child, world) for child in reversed(node.children))
