"""Remplacement d'un bâtiment (replace_building) sur GLB synthétique : retrait réversible, octets stables. python -I tools/content/trackside/test_replace_building.py"""
import json
import os
import shutil
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
import glb_edit as ge  # noqa: E402
import replace_building as rb  # noqa: E402
import test_bake_road_uv as tb  # noqa: E402
from road_projection import RoadFrames  # noqa: E402

SPEC = {"asset": "tour", "materials": ["BRIDGE"], "station": 10, "radiusMeters": 20}  # BRIDGE : tablier de 2 triangles à 5 m
FOOTPRINT = {"centerXZ": [10.0, 5.0], "groundY": -3.0, "placeY": 1.5, "triangles": 2}


class ReplaceBuildingTest(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp()
        self.glb = os.path.join(self.dir, "t.glb")
        tb.build_glb(self.glb)
        self.pristine = tb.read(self.glb)
        frames = os.path.join(self.dir, "frames.json")
        with open(frames, "w") as handle:
            json.dump(tb.loop_frames(), handle)
        self.frames = RoadFrames.load(frames)
        with open(os.path.join(self.dir, "tour.footprint.json"), "w") as handle:
            json.dump(FOOTPRINT, handle)
        self.captured = []

    def tearDown(self):
        shutil.rmtree(self.dir)

    def generators(self, lot):
        build = rb.generate_factory(lot, self.frames, self.dir, log=lambda *_: None)

        def generate(original, edits):
            build(original, edits)
            self.captured.append(edits.extra_instances)
        return [generate]

    def test_removal_is_reversible_and_stable(self):
        lot = {"buildings": [SPEC]}
        stats = ge.apply(self.glb, self.generators(lot))
        self.assertEqual((stats["trianglesRemoved"], stats["primitivesEmptied"], stats["trianglesAdded"]), (2, 1, 0))
        tb.check_valid(self, self.glb)
        first = tb.read(self.glb)
        ge.apply(self.glb, self.generators(lot))
        self.assertEqual(tb.read(self.glb), first)  # deux passes, mêmes octets
        ge.restore_file(self.glb)
        self.assertEqual(tb.read(self.glb), self.pristine)

    def test_instance_on_footprint(self):
        ge.apply(self.glb, self.generators({"buildings": [SPEC]}))
        item, = self.captured[0]
        self.assertEqual((item["asset"], item["x"], item["y"], item["z"], item["yawDeg"], item["tint"]), ("tour", 10.0, 1.5, 5.0, 0.0, [1.0, 1.0, 1.0]))

    def test_other_station_keeps_original(self):
        far = dict(SPEC, station=70, radiusMeters=5)  # le tablier est à la station 10 : rien n'est retiré, l'écart au relevé est signalé
        with self.assertRaises(ValueError):
            ge.apply(self.glb, self.generators({"buildings": [far]}))
        self.assertEqual(tb.read(self.glb), self.pristine)

    def test_no_key_no_generator(self):
        self.assertIsNone(rb.generate_factory({}, self.frames, self.dir))


if __name__ == "__main__":
    unittest.main()
