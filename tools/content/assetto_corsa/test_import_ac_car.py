"""Tests de import_ac_car.py.

Lancer : python -I -m unittest discover -s tools/assetto_corsa -p test_import_ac_car.py
Les contrôles sur la GLB importent le mod une fois (environ une minute : décodage des textures).
"""
import json
import os
import struct
import sys
import tempfile
import unittest

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
import import_ac_car as iac  # noqa: E402
from ac_visual import _Builder  # noqa: E402
from ac_car_data import ac_to_glb, floats  # noqa: E402

MOD = os.path.join(ROOT, "ac_cars", "bny_porsche_992_gt3_cup")
MAP = os.path.join(HERE, "maps", "porsche_992_gt3_cup.json")
MAX_GLB_BYTES = 60 * 1000 * 1000


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    length = struct.unpack("<I", data[12:16])[0]
    return json.loads(data[20:20 + length])


def local_matrix(node):
    return np.array(node.get("matrix", np.eye(4).T.reshape(-1).tolist())).reshape(4, 4).T


def world_positions(document):
    """nom -> position monde (repère GLB) de chaque nœud nommé."""
    result = {}

    def visit(index, parent):
        node = document["nodes"][index]
        world = parent @ local_matrix(node)
        result[node["name"]] = world[:3, 3]
        for child in node.get("children", ()):
            visit(child, world)

    for index in document["scenes"][0]["nodes"]:
        visit(index, np.eye(4))
    return result


class FakeTextures(iac.Textures):
    def __init__(self, image):
        self.cache, self.failures, self.replaced = {}, [], []
        self.max_texture = self.max_other = 0
        self._image = image

    def image(self, name):
        return self._image


class ConversionTests(unittest.TestCase):
    def test_missing_car_ini_omits_driver_eye_marker(self):
        with tempfile.TemporaryDirectory() as mod:
            markers = iac.markers(mod, iac.GNode("", np.eye(4)))
        self.assertNotIn("DriverEye", markers)

    def test_driver_eyes_axis(self):
        eyes = floats("0.3229,0.9327,-0.2467")
        glb = ac_to_glb(eyes)
        self.assertAlmostEqual(glb[0], -0.323, delta=1e-3)
        self.assertAlmostEqual(glb[1], 0.9327, delta=1e-4)
        self.assertAlmostEqual(glb[2], 0.2467, delta=1e-4)
        # La matrice de racine (x, y, z) -> (-x, y, -z) est une rotation : pas de miroir.
        self.assertAlmostEqual(np.linalg.det(iac.ROT[:3, :3]), 1.0)
        self.assertTrue(np.allclose(iac.ROT[:3, :3] @ np.array(eyes), glb))

    def test_roughness_is_one_minus_green(self):
        green = np.full((8, 8), 200, dtype=np.uint8)
        pixels = np.stack([np.full((8, 8), 90, np.uint8), green, np.full((8, 8), 30, np.uint8)], axis=-1)
        builder = _Builder()
        textures = FakeTextures(Image.fromarray(pixels, "RGB"))
        found = textures.add(builder, "maps.dds", "maps", True)
        self.assertIsNotNone(found)
        view = builder.views[builder.images[0]["bufferView"]]
        blob = b"".join(builder.chunks)[view["byteOffset"]:view["byteOffset"] + view["byteLength"]]
        import io
        out = np.asarray(Image.open(io.BytesIO(blob)).convert("RGB"), dtype=np.int32)
        self.assertAlmostEqual(float(out[..., 1].mean()), 255 - 200, delta=3)
        self.assertLess(float(out[..., 2].mean()), 3)  # métal nul

    def test_normal_green_flipped(self):
        pixels = np.zeros((8, 8, 3), np.uint8)
        pixels[..., 1] = 100
        builder = _Builder()
        textures = FakeTextures(Image.fromarray(pixels, "RGB"))
        textures.add(builder, "n.dds", "normal", True)
        view = builder.views[builder.images[0]["bufferView"]]
        blob = b"".join(builder.chunks)[view["byteOffset"]:view["byteOffset"] + view["byteLength"]]
        import io
        out = np.asarray(Image.open(io.BytesIO(blob)).convert("RGB"), dtype=np.int32)
        self.assertAlmostEqual(float(out[..., 1].mean()), 155, delta=3)

    def test_face_flip_is_per_mesh(self):
        # Un maillage à l'endroit et un à l'envers (portière gauche du kn5) : chacun décide pour lui.
        positions = np.array([[0, 0, 0], [1, 0, 0], [0, 1, 0]], np.float32)
        normals = np.array([[0, 0, 1]] * 3, np.float32)

        def mesh(order):
            return type("Mesh", (), {"positions": positions, "normals": normals, "indices": np.array([order])})()

        self.assertFalse(iac.face_flip(mesh([0, 1, 2])))
        self.assertTrue(iac.face_flip(mesh([0, 2, 1])))

    def test_roughness_from_exponent_range(self):
        self.assertTrue(0.05 <= iac.roughness_from_exponent(1000) < iac.roughness_from_exponent(10) <= 1.0)


@unittest.skipUnless(os.path.isdir(MOD), "mod AC absent")
class GlbTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.dir = tempfile.TemporaryDirectory()
        cls.path = os.path.join(cls.dir.name, "cup.glb")
        with open(MAP, encoding="utf-8") as f:
            table = json.load(f)
        cls.report = iac.import_car(MOD, cls.path, max_texture=2048, table=table)
        cls.document = read_glb(cls.path)
        cls.pos = world_positions(cls.document)

    @classmethod
    def tearDownClass(cls):
        cls.dir.cleanup()

    def test_size_and_failures(self):
        self.assertLessEqual(self.report["bytes"], MAX_GLB_BYTES)
        self.assertEqual(self.report["textureFailures"], [])
        self.assertEqual(self.report["duplicateNames"], [])

    def test_wheelbase_and_axles(self):
        fl, fr = self.pos["WheelFrontLeft"], self.pos["WheelFrontRight"]
        rl, rr = self.pos["WheelRearLeft"], self.pos["WheelRearRight"]
        self.assertAlmostEqual(((rl + rr) / 2)[2] - ((fl + fr) / 2)[2], 2.453, delta=0.03)  # contrat
        self.assertLess(fl[2], rl[2])  # roues avant en -Z
        self.assertLess(fl[0], fr[0])  # gauche = X inférieur
        # Voie visuelle des moyeux du kn5 (le contrat donne la voie physique 1,671 / 1,599 du .ini,
        # supérieure de 8,5 / 4,9 cm : le visuel d'AC n'est pas à la voie des suspensions).
        self.assertAlmostEqual(fr[0] - fl[0], 1.587, delta=0.01)
        self.assertAlmostEqual(rr[0] - rl[0], 1.551, delta=0.01)

    def test_named_nodes(self):
        for name in ("WheelFrontLeftCaliper", "WheelRearRightCaliper", "TireFrontLeft", "TireRearRight",
                     "STEER_HR", "CenterMirror", "MirrorLeft", "MirrorRight", "Display", "Wiper"):
            self.assertIn(name, self.pos)
        # Étrier au moyeu (à 0,2 m près), pas à l'origine de la voiture.
        self.assertLess(np.linalg.norm(self.pos["WheelFrontLeftCaliper"] - self.pos["WheelFrontLeft"]), 0.2)

    def test_driver_eye_marker(self):
        eye = self.report["markers"]["DriverEye"]
        self.assertLess(eye[0], 0)
        self.assertAlmostEqual(eye[0], -0.323, delta=1e-3)


if __name__ == "__main__":
    unittest.main()
