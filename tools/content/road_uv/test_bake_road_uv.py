import json
import os
import struct
import tempfile
import unittest

import numpy as np

import bake_road_uv as bake

LENGTH = 100.0


def loop_frames():
    """Boucle carrée de 25 m de côté (100 m), repères tous les 5 m, sens +x, +y, -x, -y depuis l'origine."""
    corners = [(0, 0), (25, 0), (25, 25), (0, 25), (0, 0)]
    frames = []
    for side in range(4):
        (x0, y0), (x1, y1) = corners[side], corners[side + 1]
        for k in range(5):
            t = k / 5.0
            frames.append([side * 25 + k * 5.0, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, 0.0])
    frames.append([LENGTH, 0.0, 0.0, 0.0])
    return {"version": 1, "stage": "test", "roadLengthMeters": LENGTH, "closed": True, "halfWidthMeters": 3.0,
            "glbToIso": list(np.eye(4).ravel()), "frames": frames, "checks": []}


def quad(x0, y0, x1, y1, z):
    return [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [0, 1, 2, 0, 2, 3]


def build_glb(path, tex_coord=None):
    """ROAD (positions et normales entrelacées, stride 24) avec un triangle sur la station 0 ; GRASS (carré à 20 m + un
    triangle sur la route) ; BRIDGE (tablier à 5 m)."""
    blob = bytearray()
    views, accessors = [], []

    def add_view(data, target, stride=None):
        while len(blob) % 4:
            blob.append(0)
        view = {"buffer": 0, "byteOffset": len(blob), "byteLength": len(data), "target": target}
        if stride:
            view["byteStride"] = stride
        blob.extend(data)
        views.append(view)
        return len(views) - 1

    def add_acc(view, count, acc_type, component, **extra):
        accessors.append({"bufferView": view, "componentType": component, "count": count, "type": acc_type, **extra})
        return len(accessors) - 1

    def prim_iso(points, tris, material, interleaved=False, wide=False):
        pts = np.array(points, dtype=np.float32)
        up = np.tile(np.array([[0, 0, 1]], dtype=np.float32), (len(pts), 1))  # le contrat lit les normales en ISO (matrice identité)
        bounds = {"min": pts.min(0).tolist(), "max": pts.max(0).tolist()}
        if interleaved:
            view = add_view(np.hstack([pts, up]).tobytes(), 34962, 24)
            pos = add_acc(view, len(pts), "VEC3", 5126, **bounds)
            normal = add_acc(view, len(pts), "VEC3", 5126, byteOffset=12)
        else:
            pos = add_acc(add_view(pts.tobytes(), 34962), len(pts), "VEC3", 5126, **bounds)
            normal = add_acc(add_view(up.tobytes(), 34962), len(pts), "VEC3", 5126)
        dtype, component = (np.uint32, 5125) if wide else (np.uint16, 5123)
        idx = add_acc(add_view(np.array(tris, dtype=dtype).tobytes(), 34963), len(tris), "SCALAR", component)
        return {"attributes": {"POSITION": pos, "NORMAL": normal}, "indices": idx, "material": material}

    road_pts, road_tri = quad(5, -2, 15, 2, 0.0)
    seam_pts = [(0, 3, 0.0), (2, 0, 0.0), (0, 1, 0.0)]
    road = prim_iso(road_pts + seam_pts, road_tri + [4, 5, 6], 0, interleaved=True)
    grass_pts, grass_tri = quad(45, 0, 50, 5, 0.0)
    grass = prim_iso(grass_pts + [(6, 0, 0), (8, 0, 0), (7, 1, 0)], grass_tri + [4, 5, 6], 1, wide=True)
    bridge_pts, bridge_tri = quad(8, -2, 12, 2, 5.0)
    bridge = prim_iso(bridge_pts, bridge_tri, 2)

    materials = [{"name": "ROAD"}, {"name": "GRASS"}, {"name": "BRIDGE"}]
    if tex_coord is not None:
        materials[1]["pbrMetallicRoughness"] = {"baseColorTexture": {"index": 0, "texCoord": tex_coord}}
    gltf = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0}],
            "meshes": [{"primitives": [road, grass, bridge]}], "materials": materials,
            "buffers": [{"byteLength": len(blob)}], "bufferViews": views, "accessors": accessors}
    while len(blob) % 4:
        blob.append(0)
    gltf["buffers"][0]["byteLength"] = len(blob)
    text = json.dumps(gltf, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as out:
        out.write(struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(text) + 8 + len(blob)))
        out.write(struct.pack("<II", len(text), bake.CHUNK_JSON) + text)
        out.write(struct.pack("<II", len(blob), bake.CHUNK_BIN) + bytes(blob))


def read(path):
    with open(path, "rb") as handle:
        return handle.read()


def check_valid(test, path):
    data = read(path)
    magic, version, total = struct.unpack_from("<III", data, 0)
    test.assertEqual((magic, version, total), (0x46546C67, 2, len(data)))
    offset, kinds, gltf = 12, [], None
    bin_length = 0
    while offset < len(data):
        length, kind = struct.unpack_from("<II", data, offset)
        test.assertEqual(length % 4, 0)
        test.assertLessEqual(offset + 8 + length, len(data))
        if kind == bake.CHUNK_JSON:
            gltf = json.loads(data[offset + 8:offset + 8 + length])
        else:
            bin_length = length
        kinds.append(kind)
        offset += 8 + length
    test.assertEqual(offset, len(data))
    test.assertEqual(kinds, [bake.CHUNK_JSON, bake.CHUNK_BIN])
    test.assertLessEqual(gltf["buffers"][0]["byteLength"], bin_length)
    for view in gltf["bufferViews"]:
        test.assertLessEqual(view["byteOffset"] + view["byteLength"], bin_length)
        test.assertEqual(view["byteOffset"] % 4, 0)
    for acc in gltf["accessors"]:
        view = gltf["bufferViews"][acc["bufferView"]]
        size = bake.NCOMP[acc["type"]] * np.dtype(bake.DTYPES[acc["componentType"]]).itemsize
        test.assertLessEqual(acc.get("byteOffset", 0) + (acc["count"] - 1) * view.get("byteStride", size) + size, view["byteLength"])
    return gltf


class BakeTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = self.tmp.name
        self.frames = os.path.join(self.dir, "road_frames.json")
        with open(self.frames, "w") as handle:
            json.dump(loop_frames(), handle)
        self.glb = os.path.join(self.dir, "t.glb")
        self.materials = os.path.join(self.dir, "road_materials.json")

    def tearDown(self):
        self.tmp.cleanup()

    def run_bake(self):
        return bake.bake(self.glb, self.frames, self.materials, log=lambda *_: None)

    def test_bake(self):
        build_glb(self.glb)
        check_valid(self, self.glb)
        self.run_bake()
        gltf = check_valid(self, self.glb)
        with open(self.materials) as handle:
            doc = json.load(handle)
        self.assertEqual([(m["name"], m["kind"]) for m in doc["materials"]], [("ROAD", "road")])
        self.assertEqual(doc["roadLengthMeters"], LENGTH)

        glb = bake.Glb(self.glb)
        try:
            prims = gltf["meshes"][0]["primitives"]
            road, grass, bridge = prims
            self.assertIn("TEXCOORD_1", road["attributes"])
            self.assertNotIn("TEXCOORD_1", bridge["attributes"])
            # GRASS : reçoit TEXCOORD_1 (un triangle sur la route), carré à 20 m en sentinelle.
            uv = bake.read_accessor(glb, grass["attributes"]["TEXCOORD_1"])
            np.testing.assert_allclose(uv[:4], [[-1, 1000]] * 4)
            self.assertTrue((uv[4:, 1] < 500).all())
            # ROAD : triangle de couture dupliqué, stations dans [95, 105].
            pos = bake.read_accessor(glb, road["attributes"]["POSITION"])
            self.assertEqual(len(pos), 7 + 3)
            uv = bake.read_accessor(glb, road["attributes"]["TEXCOORD_1"])
            stations = uv[7:, 0]
            self.assertTrue(((stations >= 95) & (stations <= 105)).all(), stations)
            np.testing.assert_allclose(sorted(stations), [97, 99, 102], atol=0.01)
            idx = bake.read_accessor(glb, road["indices"])[:, 0]
            self.assertEqual(sorted(idx[-3:]), [7, 8, 9])
            # La bande de route garde des stations d'origine.
            self.assertTrue(((uv[:4, 0] >= 4.99) & (uv[:4, 0] <= 15.01)).all())
        finally:
            glb.close()

    def test_second_bake_is_identical(self):
        build_glb(self.glb)
        self.run_bake()
        first = read(self.glb), read(self.materials)
        self.run_bake()
        self.assertEqual(first, (read(self.glb), read(self.materials)))

    def test_refuses_existing_texcoord_1(self):
        build_glb(self.glb, tex_coord=1)
        before = read(self.glb)
        with self.assertRaises(bake.Refusal) as caught:
            self.run_bake()
        self.assertIn("TEXCOORD_1 déjà utilisé par GRASS", str(caught.exception))
        self.assertEqual(before, read(self.glb))


if __name__ == "__main__":
    unittest.main()
