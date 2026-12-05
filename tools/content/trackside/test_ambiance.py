"""Budgets de triangles et niveaux de la bibliothèque d'ambiance (contrat-bord.md). python -I tools/content/trackside/test_ambiance.py"""
import json
import os
import struct
import unittest

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
LIB = os.path.join(ROOT, "content", "trackside")
BUDGETS = {
    "tent": (800, 200, 24), "canopy": (800, 200, 24), "chair": (400, 100, 12), "table": (400, 100, 12), "barbecue": (400, 100, 12),
    "flag_pole": (200, 60, 12), "brake_board_300": (80, 40, 12), "brake_board_200": (80, 40, 12), "brake_board_100": (80, 40, 12),
    "marshal_post": (1200, 300, 40), "light_tower": (800, 200, 30), "screen": (800, 200, 30),
}


def triangles(path):
    """Triangles par nœud racine LOD0..LOD2 d'un GLB."""
    with open(path, "rb") as f:
        data = f.read()
    size, = struct.unpack_from("<I", data, 12)
    doc = json.loads(data[20:20 + size])
    counts = {}
    for node in doc["nodes"]:
        if "mesh" in node and node.get("name") in ("LOD0", "LOD1", "LOD2"):
            counts[node["name"]] = sum(doc["accessors"][p["indices"]]["count"] // 3 for p in doc["meshes"][node["mesh"]]["primitives"])
    return counts


class AmbianceTests(unittest.TestCase):
    def test_budgets_de_triangles(self):
        for asset, budget in BUDGETS.items():
            path = os.path.join(LIB, asset, asset + ".glb")
            if not os.path.exists(path):
                self.skipTest(f"{asset}.glb non généré")
            counts = triangles(path)
            for lod in range(3):
                n = counts.get(f"LOD{lod}", 0)
                self.assertGreater(n, 0, f"{asset} LOD{lod} absent")
                self.assertLessEqual(n, budget[lod], f"{asset} LOD{lod}")

    def test_assets_declares(self):
        with open(os.path.join(LIB, "assets.json"), encoding="utf-8") as f:
            ids = {a["id"] for a in json.load(f)["assets"]}
        self.assertTrue(set(BUDGETS) <= ids)


if __name__ == "__main__":
    unittest.main()
