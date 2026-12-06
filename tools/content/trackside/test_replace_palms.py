"""Tests de replace_palms (et du détachement des maillages vidés de glb_edit) sur un circuit synthétique.

python -I tools/content/trackside/test_replace_palms.py
"""
import json
import os
import shutil
import struct
import sys
import tempfile
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
import glb_edit  # noqa: E402
import replace_palms  # noqa: E402

SPEC = {"trunks": ["Trunk"], "crowns": ["Crown"], "sabalBelowM": 11.0, "attachM": 5.0}
MATERIALS = ["Trunk", "Crown", "Ground"]


def box(x, y0, y1, z, half):
    corners = [(x + dx * half, y, z + dz * half) for y in (y0, y1) for dx, dz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    faces = [(0, 1, 5), (0, 5, 4), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 0, 4), (3, 4, 7)]
    return corners, faces


def merge(*shapes):
    points, faces = [], []
    for p, f in shapes:
        faces += [tuple(i + len(points) for i in t) for t in f]
        points += p
    return points, faces


def write_glb(path, meshes):
    """meshes : liste de listes de primitives (matériau, (sommets, faces))."""
    gltf = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": list(range(len(meshes)))}],
            "nodes": [{"mesh": i, "name": "n%d" % i} for i in range(len(meshes))], "meshes": [], "accessors": [], "bufferViews": [],
            "materials": [{"name": n} for n in MATERIALS], "buffers": [{"byteLength": 0}]}
    blob = bytearray()

    def add(array, kind, component, extra=None):
        data = array.tobytes()
        gltf["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(data)})
        gltf["accessors"].append(dict({"bufferView": len(gltf["bufferViews"]) - 1, "componentType": component,
                                       "count": len(array) if kind != "SCALAR" else array.size, "type": kind}, **(extra or {})))
        blob.extend(data + b"\0" * (-len(data) % 4))
        return len(gltf["accessors"]) - 1

    for primitives in meshes:
        out = []
        for material, (points, faces) in primitives:
            p = np.asarray(points, dtype="<f4")
            position = add(p, "VEC3", 5126, {"min": p.min(axis=0).tolist(), "max": p.max(axis=0).tolist()})
            indices = add(np.asarray(faces, dtype="<u4").reshape(-1), "SCALAR", 5125)
            out.append({"attributes": {"POSITION": position}, "indices": indices, "material": MATERIALS.index(material)})
        gltf["meshes"].append({"primitives": out})
    gltf["buffers"][0]["byteLength"] = len(blob)
    text = json.dumps(gltf, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as out:
        out.write(struct.pack("<III", 0x46546C67, 2, 28 + len(text) + len(blob)))
        out.write(struct.pack("<II", len(text), 0x4E4F534A) + text)
        out.write(struct.pack("<II", len(blob), 0x004E4942) + bytes(blob))


def read(path):
    with open(path, "rb") as handle:
        return handle.read()


class PalmTest(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp()
        self.glb = os.path.join(self.dir, "t.glb")
        ground = ([(-100, 1, -100), (100, 1, -100), (100, 1, 100), (-100, 1, 100)], [(0, 1, 2), (0, 2, 3)])
        write_glb(self.glb, [
            [("Trunk", merge(box(20, 1, 15, 0, 0.3), box(30, 1, 7, 10, 0.2), box(30.1, 1, 6, 10, 0.2)))],  # grand, petit, doublon
            [("Crown", merge(box(20.5, 14, 16, 0, 1.5), box(30, 6.5, 8, 10, 1.0)))],
            [("Crown", box(60, 9, 12, -20, 1.0)), ("Ground", ground)],  # couronne sans tronc, maillage mixte
        ])
        with open(os.path.join(self.dir, "route.json"), "w") as handle:
            json.dump({"frames": [{"center": {"x": -z, "y": 0.0, "z": 0.0}} for z in range(-50, 51, 5)]}, handle)
        self.vegetation = os.path.join(self.dir, "vegetation.json")
        existing = '{"species": "sabal", "variant": 0, "x": 5.0, "y": 0.0, "z": 5.0, "yawDeg": 1.0, "heightM": 5.0, "rMaxM": 2.0}'
        with open(self.vegetation, "wb") as handle:
            handle.write(('{\r\n  "schemaVersion": 1,\r\n  "clearanceM": 2.0,\r\n  "trees": [\r\n    %s\r\n  ]\r\n}\r\n' % existing).encode())
        self.existing, self.pristine_vegetation = existing, read(self.vegetation)

    def tearDown(self):
        shutil.rmtree(self.dir)

    def apply(self):
        return glb_edit.apply(self.glb, [replace_palms.generate_factory(self.dir, {"palms": SPEC}, log=lambda *_: None)])

    def test_palms_replaced_twice_same_bytes_and_restore(self):
        glb_edit.restore_file(self.glb)  # forme canonique du JSON
        pristine = read(self.glb)
        stats = self.apply()
        first, first_vegetation = read(self.glb), read(self.vegetation)
        self.apply()
        self.assertEqual(first, read(self.glb))
        self.assertEqual(first_vegetation, read(self.vegetation))
        self.assertEqual(stats["trianglesRemoved"], 8 * 6)
        self.assertIn(("    %s,\r\n" % self.existing).encode(), first_vegetation)

        trees = json.loads(first_vegetation)["trees"][1:]
        self.assertEqual([t["species"] for t in trees], ["washingtonia", "sabal", "washingtonia"])
        for tree, (x, y, z, height) in zip(trees, [(20, 1, 0, 15), (30, 1, 10, 7), (60, 1, -20, 11)]):
            self.assertLess(np.hypot(tree["x"] - x, tree["z"] - z), 0.3)
            self.assertAlmostEqual(tree["y"], y, delta=0.01)  # le dernier : rattaché au sol
            self.assertAlmostEqual(tree["heightM"], height, delta=0.01)
        self.assertAlmostEqual(trees[0]["rMaxM"], 20 - 2.0 - replace_palms.ROAD_MARGIN_M, delta=0.01)

        current = bru.Glb(self.glb)
        try:
            self.assertEqual(["mesh" in n for n in current.gltf["nodes"]], [False, False, True])
            self.assertTrue(all(m["primitives"] for m in current.gltf["meshes"]))
            self.assertEqual([p["material"] for p in current.gltf["meshes"][2]["primitives"]], [MATERIALS.index("Ground")])
        finally:
            current.close()
        glb_edit.restore_file(self.glb)
        self.assertEqual(pristine, read(self.glb))
        replace_palms.rewrite(self.dir, [])
        self.assertEqual(self.pristine_vegetation, read(self.vegetation))

    def test_without_key(self):
        self.assertIsNone(replace_palms.generate_factory(self.dir, {}))


if __name__ == "__main__":
    unittest.main()
