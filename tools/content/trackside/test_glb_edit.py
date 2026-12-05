"""Tests de glb_edit, du profil Python et de la grille de vibreurs sur GLB synthétique. python -I tools/content/trackside/test_glb_edit.py"""
import copy
import json
import math
import os
import shutil
import tempfile
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
import sys  # noqa: E402

sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import bake_road_uv as bru  # noqa: E402
import glb_edit as ge  # noqa: E402
import kerb_profile as kp  # noqa: E402
import kerb_teeth_mesh as kt  # noqa: E402
import test_bake_road_uv as tb  # noqa: E402
from road_projection import RoadFrames  # noqa: E402


def load_gltf(path):
    glb = bru.Glb(path)
    try:
        return copy.deepcopy(glb.gltf)
    finally:
        glb.close()


def generator(original, edits):
    """Retire le triangle de couture de ROAD (primitive 0, ligne 2), vide BRIDGE (primitive 2), ajoute un triangle GRASS."""
    edits.remove_triangles(0, 0, [2])
    edits.remove_triangles(0, 2, [0, 1])
    pos = [[0, 0, 0], [1, 0, 0], [0, 0, 1]]
    edits.add_primitive(0, 1, pos, [[0, 1, 0]] * 3, [[0, 0], [1, 0], [0, 1]], [0, 1, 2])


class ProfileTest(unittest.TestCase):
    """Valeurs de référence de contrat-profil.md (λ 0,30 ; H 0,008 ; W 0,45 ; Len 10 ; a 0,10 ; w 0,12)."""

    def sample(self, s, d=0.0, a=0.10, w=0.12, theta=0.0):
        return kp.footprint_sample(s, d, 10.0, 0.30, 0.008, 0.0, 0.45, a, w, theta)

    def test_reference_values(self):
        cases = [((1.50,), 0.0023460, 0.0), ((1.575,), 0.0040000, 0.034641), ((1.65,), 0.0056540, 0.0),
                 ((1.65, 0.0, 0.0, 0.0), 0.0080000, 0.0), ((1.65, 0.45), 0.0028270, 0.0), ((1.65, 0.57), 0.0, 0.0),
                 ((0.15,), 0.0028270, 0.0), ((1.65, 0.0, 0.10, 0.12, math.pi / 2), 0.0049355, 0.0)]
        for args, height, slope in cases:
            got = self.sample(*args)
            self.assertAlmostEqual(got[0], height, delta=1e-6, msg=str(args))
            self.assertAlmostEqual(got[1], slope, delta=1e-5, msg=str(args))

    def test_visual_profile(self):
        self.assertAlmostEqual(kp.visual_height(1.5, 0.30, 0.008), 0.0, delta=1e-12)
        self.assertAlmostEqual(kp.visual_height(1.575, 0.30, 0.008), 0.004, delta=1e-12)
        self.assertAlmostEqual(kp.visual_height(1.65, 0.30, 0.008), 0.008, delta=1e-12)
        self.assertAlmostEqual(kp.visual_height(1.575, 0.30, 0.008, 0.075), 0.008, delta=1e-12)  # phase : décalage de λ/4
        self.assertAlmostEqual(kp.end_taper(0.15, 10.0, 0.30), 0.5, delta=1e-12)
        self.assertAlmostEqual(kp.lateral_blend(0.45, 0.45), 0.0, delta=1e-12)
        self.assertAlmostEqual(kp.joint_depth(1.2), kp.JOINT_DEPTH, delta=1e-12)
        self.assertAlmostEqual(kp.joint_depth(0.6), 0.0, delta=1e-12)


class EditTest(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp()
        self.glb = os.path.join(self.dir, "t.glb")
        tb.build_glb(self.glb)
        self.pristine = tb.read(self.glb)
        self.original = load_gltf(self.glb)
        self.frames = os.path.join(self.dir, "frames.json")
        with open(self.frames, "w") as handle:
            json.dump(tb.loop_frames(), handle)
        self.materials = os.path.join(self.dir, "materials.json")

    def tearDown(self):
        shutil.rmtree(self.dir)

    def bake(self):
        bru.bake(self.glb, self.frames, self.materials, log=lambda *_: None)

    def test_apply_changes_and_restore_is_original(self):
        stats = ge.apply(self.glb, [generator])
        self.assertEqual((stats["trianglesRemoved"], stats["trianglesAdded"], stats["primitivesEmptied"]), (3, 1, 1))
        tb.check_valid(self, self.glb)
        edited = load_gltf(self.glb)
        self.assertEqual(len(edited["meshes"][0]["primitives"]), 3)  # BRIDGE retirée, primitive ajoutée
        self.assertNotEqual(edited, self.original)
        ge.original_state(edited)
        self.assertEqual(edited, self.original)  # JSON glTF d'origine
        ge.restore_file(self.glb)
        self.assertEqual(tb.read(self.glb), self.pristine)

    def test_two_applications_same_bytes(self):
        ge.apply(self.glb, [generator])
        first = tb.read(self.glb)
        ge.apply(self.glb, [generator])
        self.assertEqual(tb.read(self.glb), first)

    def test_chain_with_existing_road_uv_bake(self):
        self.bake()
        baked = tb.read(self.glb)
        ge.apply(self.glb, [generator])
        tb.check_valid(self, self.glb)
        self.bake()
        tb.check_valid(self, self.glb)
        chained = tb.read(self.glb)
        ge.apply(self.glb, [generator])  # le GLB porte à la fois trackside et roadUvBake
        self.bake()
        self.assertEqual(tb.read(self.glb), chained)
        ge.restore_file(self.glb)
        self.assertEqual(tb.read(self.glb), self.pristine)
        self.bake()
        self.assertEqual(tb.read(self.glb), baked)

    def test_added_primitive_is_baked_and_excluded_from_materials(self):
        ge.apply(self.glb, [generator])
        self.bake()
        gltf = load_gltf(self.glb)
        added = gltf["meshes"][0]["primitives"][-1]
        self.assertTrue(added["extras"]["trackside"])
        self.assertIn("TEXCOORD_1", added["attributes"])

    def test_nothing_requested_leaves_original(self):
        ge.apply(self.glb, [])
        self.assertEqual(tb.read(self.glb), self.pristine)


class KerbMeshTest(unittest.TestCase):
    def setUp(self):
        tris = np.array([[[-1, -2, 0.2], [13, -2, 0.2], [13, 2, 0.2]], [[-1, -2, 0.2], [13, 2, 0.2], [-1, 2, 0.2]]], dtype=np.float64)
        uv = np.array([[[0, 0], [14, 0], [14, 1]], [[0, 0], [14, 1], [0, 1]]], dtype=np.float64)
        self.surface = kt.TeethSurface(tris, uv)
        self.strip = {"id": "t", "halfWidthMeters": 0.45, "pitchMeters": 0.30, "heightMeters": 0.008, "phaseMeters": 0.0,
                      "points": [[float(x), 0.0] for x in range(0, 11)]}

    def test_samples_and_heights(self):
        s = kt.sample_positions(10.0, 0.30)
        self.assertTrue((np.diff(s) > 0).all())
        self.assertEqual((s[0], s[-1]), (0.0, 10.0))
        self.assertLessEqual(np.diff(s).max(), 1.25 * 0.30 / 12)  # pas λ/12, un peu plus autour des joints
        grid = kt.build_strip(self.strip, self.surface, lambda *_: None)
        z = grid["z"]
        self.assertTrue(grid["valid"].all())
        self.assertAlmostEqual(np.nanmax(z), 0.2 + 0.001 + 0.008, delta=1e-4)
        self.assertGreaterEqual(np.nanmin(z), 0.2 + 0.001 - kp.JOINT_DEPTH - 1e-9)
        self.assertAlmostEqual(z[0, 0], 0.201, delta=1e-9)  # bout et bord : pas de dent
        positive = (grid["u"][:, 0] > 0).all()  # u croît avec s sur ce maillage
        self.assertTrue(positive)

    def test_mesh_faces_up_and_covers(self):
        grid = kt.build_strip(self.strip, self.surface, lambda *_: None)
        pos, nor, u, tri, cell = kt.grid_mesh(grid)
        edge1, edge2 = pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]
        self.assertTrue((np.cross(edge1, edge2)[:, 2] > 0).all())
        self.assertTrue((nor[:, 2] > 0.9).all())
        inside = np.array([[5.0, 0.1], [5.0, 0.5], [-0.01, 0.0], [10.5, 0.0]])
        self.assertEqual(kt.covered(grid, cell, inside).tolist(), [True, False, True, False])


if __name__ == "__main__":
    unittest.main()
