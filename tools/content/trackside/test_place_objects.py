"""Tests de place_objects sur maillages synthétiques (pile de 4, glissière courbe, poteaux). python -I tools/content/trackside/test_place_objects.py"""
import math
import os
import sys
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import place_objects as po  # noqa: E402

BOXES = {"tyre": (np.array([-0.335, 0.0, -0.33]), np.array([0.335, 0.22, 0.33])),
         "armco_rail": (np.array([-1.0, -0.1555, 0.0]), np.array([1.0, 0.1555, 0.096])),
         "armco_post": (np.array([-0.085, 0.0, -0.2]), np.array([0.085, 1.0, 0.0])),
         "fence_post": (np.array([-0.029, 0.0, -0.029]), np.array([0.029, 1.02, 0.045]))}
TINT = [1.0, 1.0, 1.0]


def road_along_x(point):
    """Route le long de +X en z = 0 : la face piste regarde vers z = 0."""
    return np.array([1.0, 0.0]), np.array([0.0, -1.0 if point[1] > 0 else 1.0])


def cylinder(cx, cz, radius, y0, y1, sides=12):
    a = np.linspace(0, 2 * math.pi, sides, endpoint=False)
    ring = np.stack([cx + radius * np.cos(a), np.zeros(sides), cz + radius * np.sin(a)], axis=1)
    low, high = ring.copy(), ring.copy()
    low[:, 1], high[:, 1] = y0, y1
    return np.concatenate([low, high])


def arc_strip(radius, length, z_center, y0, y1, samples=25):
    """Bande courbe vue du dessus (arc de cercle de rayon `radius`), d'épaisseur 0,1 m."""
    angles = np.linspace(-length / 2 / radius, length / 2 / radius, samples)
    points = []
    for a in angles:
        for r in (radius, radius + 0.1):
            for y in (y0, y1):
                points.append([r * math.sin(a), y, z_center + radius - r * math.cos(a)])
    return np.array(points)


class PlaceObjectsTest(unittest.TestCase):
    def test_pile_of_four(self):
        verts = cylinder(10.0, 5.0, 0.30, 0.0, 0.88)
        found = po.tyre_instances(verts, BOXES, TINT)
        self.assertEqual(len(found), 4)
        ys = sorted(i["y"] for i in found)
        np.testing.assert_allclose(ys, [0.0, 0.22, 0.44, 0.66], atol=1e-6)
        for item in found:
            self.assertAlmostEqual(item["x"], 10.0, delta=0.05)
            self.assertAlmostEqual(item["z"], 5.0, delta=0.05)
            self.assertAlmostEqual(item["scale"][1], 1.0, delta=1e-6)
        self.assertLess(po.footprint_gap(verts[:, [0, 2]], found), 0.15)

    def test_single_and_cluster(self):
        single = po.tyre_instances(cylinder(0.0, 0.0, 0.25, 0.0, 0.26), BOXES, TINT)
        self.assertEqual(len(single), 1)
        self.assertAlmostEqual(single[0]["scale"][1], 0.26 / 0.22, delta=1e-6)
        cluster = np.concatenate([cylinder(0.0, 0.0, 0.3, 0.0, 0.44), cylinder(0.62, 0.0, 0.3, 0.0, 0.44)])
        found = po.tyre_instances(cluster, BOXES, TINT)
        self.assertEqual(len(found), 4)  # 2 cellules x 2 tranches
        self.assertLess(po.footprint_gap(cluster[:, [0, 2]], found), 0.15)

    def test_wide_cell_needs_max_cell(self):
        wide = cylinder(0.0, 0.0, 0.44, 0.0, 0.88)  # pile de 0,88 m de diamètre (Road Atlanta)
        self.assertIsNone(po.tyre_instances(wide, BOXES, TINT))
        found = po.tyre_instances(wide, BOXES, TINT, (0.30, 0.95))
        self.assertEqual(len(found), 4)
        self.assertLess(po.footprint_gap(wide[:, [0, 2]], found), 0.15)

    def test_daytona_shapes(self):
        """Pneu isolé de 0,72 x 0,20 (Daytona) : une instance, emprise < 0,15 m ; rondelle plate (< 0,1 m) et sangle de 1,5 x 3,3 m : conservées."""
        tyre = cylinder(0.0, 0.0, 0.36, 0.0, 0.20, 16)
        found = po.tyre_instances(tyre, BOXES, TINT, (0.30, 0.95))
        self.assertEqual(len(found), 1)
        self.assertLess(po.footprint_gap(tyre[:, [0, 2]], found), 0.15)
        self.assertIsNone(po.tyre_instances(cylinder(0.0, 0.0, 0.31, 0.0, 0.08), BOXES, TINT, (0.30, 0.95)))
        strap = np.array([[0, 0, 0], [1.5, 0, 0], [1.5, 0.84, 3.3], [0, 0.84, 3.3]], dtype=float)
        self.assertIsNone(po.tyre_instances(strap, BOXES, TINT, (0.30, 0.95)))

    def test_wall_is_not_tyres(self):
        wall = np.array([[0, 0, 0], [50, 0, 0], [50, 1.5, 3], [0, 1.5, 3]], dtype=float)
        self.assertIsNone(po.tyre_instances(wall, BOXES, TINT))

    def test_curved_rail(self):
        verts = arc_strip(30.0, 12.0, 4.0, 0.1, 0.5)
        found = po.rail_instances(verts, BOXES, TINT, road_along_x)
        self.assertEqual(len(found), 6)
        for item in found:
            self.assertAlmostEqual(item["scale"][0], 1.0, delta=0.02)  # 12 m / 6 = 2 m
            self.assertAlmostEqual(item["scale"][1], 0.4 / 0.311, delta=0.01)
            self.assertAlmostEqual(item["y"], 0.3, delta=1e-6)
            self.assertAlmostEqual(local_z(item)[1], -1.0, delta=0.05)  # face +Z vers la route (z = 0, donc z décroissant)
        yaws = [item["yawDeg"] for item in found]
        self.assertGreater(abs(yaws[-1] - yaws[0]), 10.0)  # la courbe se suit
        self.assertLess(po.footprint_gap(verts[:, [0, 2]], found), 0.15)

    def test_armco_rails_disabled(self):
        verts = arc_strip(30.0, 12.0, 4.0, 0.1, 0.5)
        active, found, _ = po.classify("armco", "x", verts, BOXES, TINT, road_along_x, armco_rails=False)
        self.assertEqual((active, found), ("armco_rail", None))  # lisse d'origine conservée
        self.assertEqual(len(po.classify("armco", "x", verts, BOXES, TINT, road_along_x)[1]), 6)
        post = cylinder(3.0, 2.0, 0.05, 0.0, 1.19, sides=8)
        self.assertEqual(len(po.classify("armco", "x", post, BOXES, TINT, road_along_x, armco_rails=False)[1]), 1)

    def test_post_and_fence(self):
        post = cylinder(3.0, 2.0, 0.05, 0.0, 1.19, sides=8)
        found = po.post_instance(post, BOXES, TINT, road_along_x, "armco_post")
        self.assertEqual(len(found), 1)
        self.assertAlmostEqual(found[0]["scale"][1], 1.19, delta=1e-6)
        self.assertLess(po.footprint_gap(post[:, [0, 2]], found), 0.15)
        low = cylinder(3.0, 2.0, 0.05, 0.0, 0.3, sides=8)
        self.assertIsNone(po.post_instance(low, BOXES, TINT, road_along_x, "armco_post"))
        fence = cylinder(1.0, 1.0, 0.03, 0.0, 2.4, sides=6)
        found = po.fence_instance(fence, BOXES, TINT)
        self.assertEqual(len(found), 1)
        self.assertAlmostEqual(found[0]["scale"][1], 2.4 / 1.02, delta=1e-6)
        self.assertIsNone(po.fence_instance(cylinder(1.0, 1.0, 0.03, 0.0, 0.5, sides=6), BOXES, TINT))

    def test_yaw_convention(self):
        for direction in ((1.0, 0.0), (0.0, 1.0), (-0.6, 0.8)):
            x_axis, _ = po.local_axes(po.yaw_from_x(np.array(direction)))
            np.testing.assert_allclose(x_axis, direction, atol=1e-9)
            _, z_axis = po.local_axes(po.yaw_from_z(np.array(direction)))
            np.testing.assert_allclose(z_axis, direction, atol=1e-9)

    def test_embedded_image_name(self):
        gltf = {"textures": [{"source": 0}, {"source": 1}], "images": [{"bufferView": 3, "mimeType": "image/png"}, {"uri": "a_tyre.png"}]}
        material = lambda index: {"pbrMetallicRoughness": {"baseColorTexture": {"index": index}}}  # noqa: E731
        self.assertEqual(po.image_name(gltf, material(0)), "IMAGE0")
        self.assertEqual(po.image_name(gltf, material(1)), "A_TYRE")
        self.assertEqual(po.image_name(gltf, {}), "")

    def test_components(self):
        faces = np.array([[0, 1, 2], [2, 3, 4], [5, 6, 7]])
        labels = po.label_components(faces, np.arange(8))
        self.assertEqual(labels[0], labels[1])
        self.assertNotEqual(labels[0], labels[2])


def local_z(item):
    return po.local_axes(item["yawDeg"])[1]


if __name__ == "__main__":
    unittest.main()
