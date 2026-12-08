"""Tests de bake_acoustics (scènes synthétiques, sans .glb). python -I -m unittest tools/content/acoustics/test_bake_acoustics.py"""
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bake_acoustics as ba  # noqa: E402

CELL = 2.0


def quad(p0, p1, p2, p3):
    return np.array([[p0, p1, p2], [p0, p2, p3]], dtype=float)


def ground(extent=70.0):
    return quad((-extent, -extent, 0), (extent, -extent, 0), (extent, extent, 0), (-extent, extent, 0))


def wall(x, y0, y1, height):
    return quad((x, y0, 0), (x, y1, 0), (x, y1, height), (x, y0, height))


def axis(length=60.0):
    return np.array([[0.0, y, 0.0] for y in np.arange(-length, length + 1, 2.0)])


def cell_at(layers, name, x, y):
    size = layers.cell_size
    return int(layers.arrays[name][int((y - layers.origin_y) // size), int((x - layers.origin_x) // size)])


class BakeTests(unittest.TestCase):
    def test_open_field(self):
        layers = ba.bake(ground(), axis(), [], CELL)
        self.assertEqual(cell_at(layers, "open", 1, 1), 255)
        self.assertEqual(cell_at(layers, "meanDist", 1, 1), 255)
        self.assertEqual(cell_at(layers, "cover", 1, 1), 0)
        self.assertEqual(cell_at(layers, "coverHeight", 1, 1), 255)
        self.assertEqual(int(layers.arrays["material"].max()), 0)

    def test_wall_on_one_side(self):
        # Cellules de 1 m : le mur à x = 5,5 est à 5 m du centre (0,5 ; 0,5) de la cellule testée.
        tris = np.concatenate([ground(), wall(5.5, -3.0, 4.0, 4.0)])
        layers = ba.bake(tris, axis(), [], 1.0)
        opened = cell_at(layers, "open", 0.5, 0.5) / 255
        self.assertTrue(11 / 16 - 0.03 <= opened <= 13 / 16 + 0.03, opened)
        mean_dist = cell_at(layers, "meanDist", 0.5, 0.5) * 0.25
        self.assertTrue(4.5 <= mean_dist <= 5.5, mean_dist)
        mean_height = cell_at(layers, "meanHeight", 0.5, 0.5) * 0.25
        self.assertTrue(3.5 <= mean_height <= 4.0, mean_height)
        self.assertEqual(cell_at(layers, "material", 5.5, 0.5), ba.CONCRETE)

    def test_canyon(self):
        tris = np.concatenate([ground(), wall(-8.0, -70, 70, 4.0), wall(8.0, -70, 70, 4.0)])
        layers = ba.bake(tris, axis(), [], CELL)
        self.assertLessEqual(cell_at(layers, "open", 1, 1) / 255, 0.3)

    def test_bridge(self):
        slab = quad((-15, -6, 6), (15, -6, 6), (15, 6, 6), (-15, 6, 6))
        layers = ba.bake(np.concatenate([ground(), slab]), axis(), [], CELL)
        self.assertGreater(cell_at(layers, "cover", 1, 1) / 255, 0.5)
        self.assertEqual(cell_at(layers, "cover", 1, 21), 0)
        self.assertAlmostEqual(cell_at(layers, "coverHeight", 1, 1) * 0.25, 6.0, delta=0.5)

    def test_trackside_tyre(self):
        tyre = ba.Solid(8.0, 1.0, 1.0, 0.0, 0.45, 0.45, 1.0, ba.TYRES)
        layers = ba.bake(ground(), axis(), [tyre], CELL)
        self.assertEqual(cell_at(layers, "material", 8.0, 1.0), ba.TYRES)
        self.assertGreater(cell_at(layers, "meanHeight", 1, 1), 0)

    def test_stage_files(self):
        with tempfile.TemporaryDirectory() as folder:
            stage = Path(folder)
            (stage / "trackside.json").write_text(
                '{"instances":[{"asset":"tyre","x":-1,"y":0,"z":-8,"yawDeg":0},{"asset":"pole","x":0,"y":0,"z":0}]}')
            solids, ignored = ba.solids_from_stage(stage)
            self.assertEqual(len(solids), 1)
            self.assertEqual((solids[0].x, solids[0].y, solids[0].z_top, solids[0].material), (8.0, 1.0, 1.0, ba.TYRES))
            self.assertEqual(ignored, {})

    def test_write_and_read(self):
        layers = ba.bake(ground(), axis(), [], CELL)
        with tempfile.TemporaryDirectory() as folder:
            ba.write_outputs(folder, layers, "x.glb")
            header, arrays = ba.read_outputs(folder)
        self.assertEqual((header["version"], header["cellSizeMeters"], header["width"], header["height"]),
                         (1, CELL, layers.width, layers.height))
        self.assertEqual(header["layers"], list(ba.LAYERS))
        for name in ba.LAYERS:
            np.testing.assert_array_equal(arrays[name], layers.arrays[name])

    def test_alignment_fails_when_shifted(self):
        with self.assertRaises(ba.AlignmentError):
            ba.bake(ground() + [0, 0, 5.0], axis(), [], CELL)

    def test_glb_reader_round_trip(self):
        sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "assetto_corsa"))
        try:
            from import_ac_track import write_visual_glb
        except Exception as error:  # dépendances de l'importeur absentes
            self.skipTest(str(error))
        tris = np.concatenate([ground(), wall(5.5, -3.0, 4.0, 4.0)])
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "t.glb"
            write_visual_glb(path, [((0.5, 0.5, 0.5), tris)])
            read = np.concatenate(list(ba.iter_glb_triangles(path, block=3)))
        key = lambda t: sorted(map(tuple, np.round(t.reshape(-1, 9), 3).tolist()))
        self.assertEqual(len(read), len(tris))
        self.assertEqual(sorted(map(lambda r: tuple(sorted(r)), key(read))), sorted(map(lambda r: tuple(sorted(r)), key(tris))))

    def test_report(self):
        layers = ba.bake(ground(), axis(), [], CELL)
        self.assertIn("Part de l'axe", ba.report(layers))


if __name__ == "__main__":
    unittest.main()
