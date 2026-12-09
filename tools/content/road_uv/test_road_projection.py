import os
import unittest

import numpy as np

import road_projection as rp

HERE = os.path.dirname(os.path.abspath(__file__))


def straight_road():
    xs = np.arange(0, 101, 10.0)
    return rp.RoadFrames({
        "stage": "test", "roadLengthMeters": 100.0, "closed": False, "halfWidthMeters": 10.0,
        "glbToIso": list(np.eye(4).ravel()),
        "frames": [[x, x, 0.0, 0.0] for x in xs], "checks": []})


class RoadProjectionTest(unittest.TestCase):
    def test_straight_road_left_and_right(self):
        s, o, d = rp.project(np.array([[50.0, 2.0, 0.0], [50.0, -3.0, 0.0]]), straight_road())
        np.testing.assert_allclose(s, [50, 50], atol=1e-9)
        np.testing.assert_allclose(o, [2, -3], atol=1e-9)
        np.testing.assert_allclose(d, [2, 3], atol=1e-9)

    def test_road_height(self):
        frames = straight_road()
        frames.frames[:, 3] = frames.frames[:, 0] * 0.1
        self.assertAlmostEqual(float(rp.road_height(55.0, frames)), 5.5)

    def test_sebring_checks_within_one_millimetre(self):
        frames = rp.RoadFrames.load(os.path.join(HERE, "fixtures", "sebring_road_frames.json"))
        self.assertEqual(len(frames.checks), 200)
        s, o, _ = rp.project(frames.checks[:, :3], frames)
        self.assertLessEqual(np.abs(s - frames.checks[:, 3]).max(), 1e-3)
        self.assertLessEqual(np.abs(o - frames.checks[:, 4]).max(), 1e-3)


if __name__ == "__main__":
    unittest.main()
