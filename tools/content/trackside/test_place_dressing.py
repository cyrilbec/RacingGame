"""Tests de place_dressing sur un circuit synthétique (route droite le long de +X, mur à 20 m). python -I tools/content/trackside/test_place_dressing.py"""
import json
import os
import sys
import tempfile
import unittest

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "road_uv"))
sys.path.insert(0, os.path.join(HERE, ".."))
import place_dressing as pd  # noqa: E402
import place_objects as po  # noqa: E402
from road_projection import RoadFrames  # noqa: E402

LENGTH = 400.0
WALL_Y = 20.0


def frames():
    rows = [[s, s, 0.0, 0.0] for s in np.arange(0.0, LENGTH + 1.0, 2.0)]
    return RoadFrames({"stage": "synthetic", "roadLengthMeters": LENGTH, "closed": False, "halfWidthMeters": 12.0,
                       "glbToIso": list(np.eye(4).reshape(-1)), "frames": rows, "checks": []})


def quad(x0, x1, y0, y1, z):
    a, b, c, d = [x0, y0, z], [x1, y0, z], [x1, y1, z], [x0, y1, z]
    return [[a, b, c], [a, c, d]]


def ground(roof=False):
    tris = quad(-50, 450, -200, 200, 0.0) + quad(-50, 450, -12, 12, 0.0)     # herbe, puis bande de piste (matériau en dur)
    ids = [0, 0, 1, 1]
    if roof:
        tris += quad(100, 200, 25, 60, 5.0)                                    # un toit au-dessus de l'herbe
        ids += [0, 0]
    return pd.Ground(np.array(tris, dtype=np.float64), ids, ["grass", "asphalt"], {"asphalt"})


def obstacles(wall=True):
    boxes = []
    if wall:
        boxes.append({"center": {"x": 200.0, "y": WALL_Y, "z": 1.0}, "right": {"x": 1.0, "y": 0.0, "z": 0.0},
                      "up": {"x": 0.0, "y": 0.0, "z": 1.0}, "front": {"x": 0.0, "y": 1.0, "z": 0.0},
                      "halfSize": {"x": 200.0, "y": 0.2, "z": 1.0}})
    return pd.Obstacles(boxes)


def zone(**kw):
    base = {"asset": "chair", "stationStart": 20, "stationEnd": 380, "side": "left", "offsetMin": 14, "offsetMax": 40, "count": 60, "seed": 7}
    base.update(kw)
    return base


def run(zones, wall=True, roof=False, existing=()):
    return pd.generate(pd.Axis(frames()), ground(roof), obstacles(wall), {"zones": zones}, existing, log=lambda *_: None)


def iso_y(item):
    return -item["x"]   # Godot x = -y ISO


def iso_x(item):
    return -item["z"]


class PlaceDressingTest(unittest.TestCase):
    def test_only_behind_the_wall_and_off_the_road(self):
        found = run([zone()])
        self.assertGreater(len(found), 20)
        for item in found:
            self.assertGreater(iso_y(item), WALL_Y + 0.2)        # derrière le mur (le premier obstacle vu de l'axe)
            self.assertGreaterEqual(abs(iso_y(item)), 12.0 + pd.EDGE_MARGIN)

    def test_no_obstacle_means_rejected(self):
        self.assertEqual(run([zone()], wall=False), [])
        self.assertEqual(run([zone(side="right")]), [])           # de l'autre côté, aucun mur

    def test_brake_boards_exempt_but_four_metres_from_edge(self):
        found = run([zone(asset="brake_board_300", side="right", offsetMin=16, offsetMax=19, count=10, yaw="oncoming")], wall=False)
        self.assertEqual(len(found), 10)
        for item in found:
            self.assertGreaterEqual(abs(iso_y(item)), 16.0)
        self.assertEqual(run([zone(asset="brake_board_300", side="right", offsetMin=13, offsetMax=15, count=10)], wall=False), [])

    def test_hard_surface_and_cover_rejected(self):
        under = [i for i in run([zone(offsetMin=26, offsetMax=40, stationStart=100, stationEnd=200, count=200)], roof=True)
                 if 100 <= iso_x(i) <= 200 and 25 <= iso_y(i) <= 60]
        self.assertEqual(under, [])                                              # sous le toit : abandonné
        self.assertGreater(len(run([zone(offsetMin=26, offsetMax=40, stationStart=100, stationEnd=200, count=200)], roof=False)), 20)
        ctx = pd.Context(pd.Axis(frames()), ground(), obstacles(), [])
        self.assertIsNone(ctx.valid("chair", np.array([100.0, 5.0])))           # asphalte (et trop près du bord)
        self.assertIsNotNone(ctx.valid("chair", np.array([100.0, 30.0])))

    def test_spacing(self):
        found = run([zone(count=300, offsetMin=22, offsetMax=30, stationStart=20, stationEnd=80)])
        pts = np.array([[i["x"], i["z"]] for i in found])
        for i in range(len(pts)):
            d = np.linalg.norm(pts - pts[i], axis=1)
            d[i] = 1e9
            self.assertGreaterEqual(d.min(), pd.SPACING - 1e-9)
        near = run([zone(count=300, offsetMin=22, offsetMax=30, stationStart=20, stationEnd=80)], existing=[(-26.0, -50.0)])
        self.assertTrue(all(np.hypot(i["x"] + 26.0, i["z"] + 50.0) >= pd.SPACING for i in near))

    def test_same_bytes(self):
        zones = [zone(), zone(asset="tent", clusters=3, spread=8, seed=9, count=40),
                 {"camps": {"stationStart": 40, "stationEnd": 300, "side": "left", "offsetMin": 25, "offsetMax": 45, "clusters": 3, "spread": 8,
                            "seed": 3, "members": [{"asset": "tent", "each": [2, 4]}, {"asset": "chair", "each": [2, 5]}]}}]
        with tempfile.TemporaryDirectory() as folder:
            sizes = []
            for k in range(2):
                path = os.path.join(folder, "dressing%d.json" % k)
                po.write_instances(path, run(zones))
                with open(path, "rb") as handle:
                    sizes.append(handle.read())
            self.assertEqual(sizes[0], sizes[1])
            self.assertGreater(len(json.loads(sizes[0])["instances"]), 30)

    def test_rows(self):
        # premier rang parallèle à la route à 30 m côté gauche (ISO y = 30 -> Godot x = -30), le long de ISO x 100..140
        rows = {"start": [-30.0, 1.0, -100.0], "end": [-30.0, 1.4, -140.0], "count": 5, "step": 0.65, "rise": 0.22, "pitch": 0.8}
        z = {"asset": "person_sit_a", "seed": 11, "rows": rows}
        found = run([z])
        self.assertEqual(len(found), 5 * 50)
        self.assertEqual(sorted({round(iso_y(i), 3) for i in found}), [round(30.0 + 0.65 * k, 3) for k in range(5)])   # marche
        for item in found:
            row = round((iso_y(item) - 30.0) / 0.65)
            self.assertAlmostEqual(item["y"], 1.0 + 0.4 * (iso_x(item) - 100.0) / 40.0 + 0.22 * row, delta=1e-9)       # hauteur
            self.assertTrue(100.0 <= iso_x(item) <= 140.0)                                                             # départ, arrivée
            _, z_axis = po.local_axes(item["yawDeg"])
            self.assertGreater(z_axis[0], 0.98)                                                                        # face à la piste
        self.assertEqual(run([z]), found)                                                                              # mêmes tirages
        some = len(run([dict(z, rows=dict(rows, keep=0.5))]))
        self.assertTrue(80 < some < 170)
        capped = len(run([dict(z, rows=dict(rows, cap=50))]))                                                          # plafond : 50 places sur 250
        self.assertTrue(20 < capped < 90)
        self.assertEqual(run([dict(z, rows=dict(rows, cap=10000))]), found)                                            # plafond large : sans effet
        self.assertEqual(run([z], wall=False), [])                                                                     # sans obstacle
        far = pd.generate(pd.Axis(frames()), ground(), obstacles(), {"personMinAxisMeters": 31.0, "zones": [z]}, log=lambda *_: None)
        self.assertEqual(len(far), 3 * 50)                                                                             # rangs 0 et 1 trop près
        self.assertTrue(all(iso_y(i) >= 31.0 for i in far))

    def test_person_limit_spares_other_objects(self):
        config = {"personMinAxisMeters": 30.0, "zones": [zone(count=80, offsetMin=22, offsetMax=45), zone(asset="person_stand_a", seed=8, count=80, offsetMin=22, offsetMax=45)]}
        found = pd.generate(pd.Axis(frames()), ground(), obstacles(), config, log=lambda *_: None)
        self.assertTrue(all(iso_y(i) >= 30.0 for i in found if i["asset"] == "person_stand_a"))
        self.assertTrue(any(iso_y(i) < 30.0 for i in found if i["asset"] == "chair"))

    def test_ground_window(self):
        tris = quad(-50, 450, -200, 200, 0.0) + quad(-50, 450, 22, 200, 8.0)      # herbe, puis butte à 8 m au-dessus de l'axe
        raised = pd.Ground(np.array(tris, dtype=np.float64), [0, 0, 0, 0], ["grass"], set())
        def count(**kw):
            config = {"zones": [zone(offsetMin=26, offsetMax=40, count=60, **kw)]}
            return len(pd.generate(pd.Axis(frames()), raised, obstacles(), config, log=lambda *_: None))
        self.assertEqual(count(), 0)                                               # fenêtre par défaut : la butte est hors de portée
        self.assertGreater(count(groundWindow=[-2, 10]), 20)
        found = pd.generate(pd.Axis(frames()), raised, obstacles(), {"zones": [zone(offsetMin=26, offsetMax=40, groundWindow=[-2, 10])]}, log=lambda *_: None)
        self.assertTrue(all(abs(i["y"] - 8.0) < 1e-6 for i in found))

    def test_yaw_modes(self):
        found = run([zone(yaw="facing", count=5)])
        for item in found:
            _, z_axis = po.local_axes(item["yawDeg"])
            self.assertGreater(z_axis[0], 0.99)                       # la piste est vers -y ISO = +x Godot
        found = run([zone(yaw="road", count=5)])
        for item in found:
            x_axis, _ = po.local_axes(item["yawDeg"])
            self.assertAlmostEqual(abs(x_axis[1]), 1.0, delta=1e-6)   # route le long de +X ISO = -Z Godot


if __name__ == "__main__":
    unittest.main()
