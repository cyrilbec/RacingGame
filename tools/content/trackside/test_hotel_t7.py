"""Budgets de triangles et écart d'emprise de l'hôtel généré (contrat-hotel.md). python -I tools/content/trackside/test_hotel_t7.py"""
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import check_building_footprint as cbf  # noqa: E402

GLB = os.path.join(cbf.ROOT, "content", "trackside", "hotel_t7", "hotel_t7.glb")


@unittest.skipUnless(os.path.exists(GLB), "hotel_t7.glb non généré")
class HotelTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.counts, cls.p95, cls.worst, _ = cbf.measure("hotel_t7")

    def test_budgets_de_triangles(self):
        for lod, (count, budget) in enumerate(zip(self.counts, cbf.BUDGETS["hotel_t7"])):
            self.assertLessEqual(count, budget, f"LOD{lod}")
            self.assertGreater(count, 0, f"LOD{lod}")

    def test_ecart_d_emprise_p95(self):
        self.assertLess(self.p95, 0.5)


if __name__ == "__main__":
    unittest.main()
