"""Tests de extract_card_trees.py sur un GLB synthétique.

Lancer : python -m unittest test_extract_card_trees  (depuis tools/assetto_corsa)
"""
import io
import json
import os
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL = os.path.join(HERE, "extract_card_trees.py")
CONFIG = os.path.join(HERE, "vegetation", "sebring.json")
ATLAS = 1000
RECTS = {  # rectangles UV en pixels (x0, y0, x1, y1)
    "live_oak": (100, 100, 400, 350),      # aspect 1.20, uc 0.25
    "laurel_oak": (100, 400, 400, 700),    # aspect 1.00
    "slender_oak": (500, 100, 600, 300),   # aspect 0.50
    "palm": (700, 100, 800, 400),          # aspect 0.33, uc 0.75
}


class GlbBuilder:
    def __init__(self):
        self.chunks = bytearray()
        self.views, self.accessors, self.materials, self.meshes, self.nodes = [], [], {}, [], []
        self.images, self.textures, self.material_list = [], [], []

    def _view(self, data):
        while len(self.chunks) % 4:
            self.chunks.append(0)
        self.views.append({"buffer": 0, "byteOffset": len(self.chunks), "byteLength": len(data)})
        self.chunks += data
        return len(self.views) - 1

    def _accessor(self, array, kind, component, extra=None):
        index = self._view(array.tobytes())
        acc = {"bufferView": index, "componentType": component, "count": len(array), "type": kind}
        acc.update(extra or {})
        self.accessors.append(acc)
        return len(self.accessors) - 1

    def image(self):
        out = io.BytesIO()
        Image.new("RGBA", (ATLAS, ATLAS), (0, 200, 0, 255)).save(out, "PNG")
        self.images.append({"bufferView": self._view(out.getvalue()), "mimeType": "image/png"})
        self.textures.append({"source": 0})

    def material(self, name, textured=False):
        mat = {"name": name, "pbrMetallicRoughness": {}}
        if textured:
            mat["pbrMetallicRoughness"]["baseColorTexture"] = {"index": 0}
        self.material_list.append(mat)
        return len(self.material_list) - 1

    def mesh(self, material, positions, uvs, faces):
        pos = np.array(positions, dtype="<f4")
        prim = {"attributes": {"POSITION": self._accessor(pos, "VEC3", 5126),
                               "TEXCOORD_0": self._accessor(np.array(uvs, dtype="<f4"), "VEC2", 5126)},
                "indices": self._accessor(np.array(faces, dtype="<u2").reshape(-1), "SCALAR", 5123),
                "material": material}
        self.meshes.append({"primitives": [prim]})
        self.nodes.append({"mesh": len(self.meshes) - 1})

    def save(self, path):
        document = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": list(range(len(self.nodes)))}],
                    "nodes": self.nodes, "meshes": self.meshes, "materials": self.material_list,
                    "textures": self.textures, "images": self.images, "accessors": self.accessors,
                    "bufferViews": self.views, "buffers": [{"byteLength": len(self.chunks)}]}
        js = json.dumps(document).encode()
        js += b" " * (-len(js) % 4)
        binary = bytes(self.chunks) + b"\0" * (-len(self.chunks) % 4)
        total = 12 + 8 + len(js) + 8 + len(binary)
        with open(path, "wb") as f:
            f.write(struct.pack("<4sII", b"glTF", 2, total))
            f.write(struct.pack("<I4s", len(js), b"JSON") + js)
            f.write(struct.pack("<I4s", len(binary), b"BIN\0") + binary)


def crossed_cards(cx, cz, y0, y1, half_width, rect):
    """Deux cartes verticales croisées, même rectangle UV : (positions, uvs, faces)."""
    u0, v0, u1, v1 = (rect[0] / ATLAS, rect[1] / ATLAS, rect[2] / ATLAS, rect[3] / ATLAS)
    positions, uvs, faces = [], [], []
    for dx, dz in ((half_width, 0), (0, half_width)):
        base = len(positions)
        positions += [(cx - dx, y0, cz - dz), (cx + dx, y0, cz + dz), (cx + dx, y1, cz + dz), (cx - dx, y1, cz - dz)]
        uvs += [(u0, v1), (u1, v1), (u1, v0), (u0, v0)]
        faces += [(base, base + 1, base + 2), (base, base + 2, base + 3)]
    return positions, uvs, faces


def box_trunk(cx, cz, y0, y1):
    positions, faces = [], []
    for dx, dz in ((0.2, 0), (0, 0.2)):
        base = len(positions)
        positions += [(cx - dx, y0, cz - dz), (cx + dx, y0, cz + dz), (cx + dx, y1, cz + dz), (cx - dx, y1, cz - dz)]
        faces += [(base, base + 1, base + 2), (base, base + 2, base + 3)]
    return positions, [(0, 0)] * len(positions), faces


def star_cards(cx, cz, y0, y1, radius):
    """Trois cartes en étoile autour de l'axe vertical, chaque triangle avec ses propres sommets."""
    positions, faces = [], []
    for angle in (0.0, 2.1, 4.2):
        ox, oz = cx + radius * np.cos(angle), cz + radius * np.sin(angle)
        quad = [(cx, y0, cz), (ox, y0, oz), (ox, y1, oz), (cx, y1, cz)]
        for tri in ((0, 1, 2), (0, 2, 3)):
            faces.append(tuple(len(positions) + i for i in range(3)))
            positions += [quad[i] for i in tri]
    return positions, [(0, 0)] * len(positions), faces


def tube(cx, cz, y0, y1, segments=40, radius=0.3):
    """Tronc 3D fermé sur le côté : 2 x segments triangles."""
    positions, faces = [], []
    for k in range(segments):
        a = 2 * np.pi * k / segments
        positions += [(cx + radius * np.cos(a), y0, cz + radius * np.sin(a)), (cx + radius * np.cos(a), y1, cz + radius * np.sin(a))]
    for k in range(segments):
        a, b, c, d = 2 * k, 2 * k + 1, (2 * k + 2) % (2 * segments), (2 * k + 3) % (2 * segments)
        faces += [(a, c, d), (a, d, b)]
    return positions, [(0, 0)] * len(positions), faces


# (id, x Godot, z Godot, rectangle) ; la bande d'asphalte occupe x in [-5, 5], z in [-200, 0]
CARD_TREES = [
    ("a", 30.0, -50.0, "live_oak"),       # d = 30  -> live_oak
    ("b", -30.0, -80.0, "laurel_oak"),    # d = 30  -> laurel_oak
    ("c", 40.0, -120.0, "slender_oak"),   # d = 40  -> slender_oak
    ("d", 50.0, -60.0, "palm"),           # palmier en cartes (aspect 0.33) -> washingtonia
    ("e", 14.0, -150.0, "live_oak"),      # d = 14, rMax = 1 < 2.5 -> slender_oak
    ("f", 8.0, -170.0, "live_oak"),       # d = 8 < 12 -> retiré
]


def build_stage(root, swap_axis=False):
    root = Path(root)
    root.mkdir(parents=True, exist_ok=True)
    glb = GlbBuilder()
    glb.image()
    trees = glb.material("TREES_SEBRING_1", textured=True)
    bark = glb.material("PALMTREEBARK_1")
    glb.material("SEBRING_PALMSBRIDGE_1", textured=True)
    asphalt = glb.material("ac_ml_27")
    positions, uvs, faces = [], [], []
    for _, x, z, name in CARD_TREES:
        p, u, f = crossed_cards(x, z, 1.0 + 0.5 * (name == "palm"), 9.0 if name != "palm" else 11.0, 3.0, RECTS[name])
        faces += [tuple(i + len(positions) for i in tri) for tri in f]
        positions += p
        uvs += u
    glb.mesh(trees, positions, uvs, faces)
    p, u, f = box_trunk(-40.0, -150.0, 0.5, 8.0)
    glb.mesh(bark, p, u, f)
    glb.mesh(asphalt, [(-5, 0, 0), (5, 0, 0), (5, 0, -200), (-5, 0, -200)], [(0, 0)] * 4, [(0, 1, 2), (0, 2, 3)])
    glb.save(root / "stage.glb")
    # axe ISO droit : x ISO = -z Godot, y ISO = -x Godot (ici x Godot = 0)
    frames = []
    for station in range(0, 201, 10):
        x_iso, y_iso = float(station), 0.0
        if swap_axis:
            x_iso, y_iso = y_iso, x_iso
        frames.append({"station": float(station), "center": {"x": x_iso, "y": y_iso, "z": 0.0},
                       "forward": {"x": 1.0, "y": 0.0}})
    (root / "route.json").write_text(json.dumps({"frames": frames}), "utf-8")
    (root / "stage.json").write_text(json.dumps({"rubber": {"halfWidthMeters": 12}}), "utf-8")
    return root


class TestExtractCardTrees(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self._tmp.cleanup)
        self.tmp = Path(self._tmp.name)

    def run_tool(self, stage, *extra):
        result = subprocess.run([sys.executable, "-I", TOOL, "--stage", str(stage), "--config", CONFIG, *extra],
                                capture_output=True, text=True, encoding="utf-8", errors="replace")
        return result.returncode, result.stdout + result.stderr

    def extract(self):
        stage = build_stage(self.tmp / "stage")
        report = self.tmp / "report.json"
        code, output = self.run_tool(stage, "--report", str(report), "--sheet", str(self.tmp / "sheet.png"))
        self.assertEqual(code, 0, output)
        data = json.loads((stage / "vegetation.json").read_text("utf-8"))
        return stage, data, json.loads(report.read_text("utf-8"))

    def tree_at(self, data, x, z):
        found = [t for t in data["trees"] if abs(t["x"] - x) < 0.5 and abs(t["z"] - z) < 0.5]
        self.assertEqual(len(found), 1, (x, z, data["trees"]))
        return found[0]

    def test_species_foot_and_radius(self):
        _, data, report = self.extract()
        self.assertEqual(data["schemaVersion"], 1)
        self.assertEqual(data["replacesMaterials"], ["TREES_SEBRING_1", "SEBRING_PALMSBRIDGE_1", "PALMTREEBARK_1"])
        a = self.tree_at(data, 30, -50)
        self.assertEqual(a["species"], "live_oak")
        self.assertAlmostEqual(a["y"], 0.8, places=2)  # min y - 0,2
        self.assertAlmostEqual(a["heightM"], 8.0, places=2)
        self.assertAlmostEqual(a["rMaxM"], 16.5, places=2)  # 30 - 12 - 1,5
        self.assertEqual(self.tree_at(data, -30, -80)["species"], "laurel_oak")
        self.assertEqual(self.tree_at(data, 40, -120)["species"], "slender_oak")
        self.assertEqual(self.tree_at(data, 50, -60)["species"], "washingtonia")
        palm = self.tree_at(data, -40, -150)
        self.assertEqual(palm["species"], "washingtonia")
        self.assertAlmostEqual(palm["heightM"], 9.0, places=2)  # tronc 7,5 + 1,5
        self.assertAlmostEqual(palm["y"], 0.5, places=2)
        for t in data["trees"]:
            self.assertIn(t["variant"], (0, 1, 2))
        keys = [(t["x"], t["z"]) for t in data["trees"]]
        self.assertEqual(keys, sorted(keys))
        self.assertEqual(report["total"], 6)

    def test_clearance(self):
        _, data, report = self.extract()
        self.assertEqual(len(data["trees"]), 6)  # 7 arbres moins 1 retiré
        self.assertFalse([t for t in data["trees"] if abs(t["x"] - 8) < 0.5])
        e = self.tree_at(data, 14, -150)
        self.assertEqual(e["species"], "slender_oak")
        self.assertAlmostEqual(e["rMaxM"], 1.0, places=2)
        self.assertEqual(report["removedOnRoad"], 1)
        self.assertEqual(report["flippedToSlender"], 1)
        self.assertLess(report["roadCheckMedianM"], 8)

    def test_deterministic(self):
        stage, _, _ = self.extract()
        first = (stage / "vegetation.json").read_bytes()
        code, output = self.run_tool(stage)
        self.assertEqual(code, 0, output)
        self.assertEqual(first, (stage / "vegetation.json").read_bytes())

    def test_sheet_written(self):
        self.extract()
        self.assertTrue((self.tmp / "sheet.png").stat().st_size > 0)

    def test_fixed_species_per_atlas(self):
        stage = build_stage(self.tmp / "fixed")
        config = self.tmp / "fixed.json"
        config.write_text(json.dumps({"cards": ["TREES_SEBRING_1"], "cardSpecies": {"TREES_SEBRING_1": "sabal"},
                                      "minHeightM": 8.5, "roadCheck": "ac_ml_27"}), "utf-8")
        result = subprocess.run([sys.executable, "-I", TOOL, "--stage", str(stage), "--config", str(config),
                                 "--sheet", str(self.tmp / "fixed.png")], capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        data = json.loads((stage / "vegetation.json").read_text("utf-8"))
        self.assertEqual(data["replacesMaterials"], ["TREES_SEBRING_1"])
        self.assertEqual({t["species"] for t in data["trees"]}, {"sabal"})
        self.assertEqual(len(data["trees"]), 1)  # seul le palmier en cartes (11 m) passe minHeightM
        self.assertTrue((self.tmp / "fixed.png").stat().st_size > 0)

    def run_inventory(self, stage, csp_text):
        csp = self.tmp / "tree_pos_3D.txt"
        csp.write_text(csp_text, "utf-8")
        report = self.tmp / "inventory.json"
        result = subprocess.run([sys.executable, "-I", TOOL, "--stage", str(stage), "--inventory", "--csp-list", str(csp),
                                 "--report", str(report)], capture_output=True, text=True, encoding="utf-8", errors="replace")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        return csp, json.loads(report.read_text("utf-8"))

    def test_csp_line(self):
        line = "tree:palmtrees.bin;\t622.09,2.42,-82.58;\t\t\tsize= 1.00;\t \tcolor= 0.27,0.26,0.29;\n"
        csp, report = self.run_inventory(build_stage(self.tmp / "csp"), "\n" + line + "; commentaire\n")
        sys.path.insert(0, HERE)
        self.addCleanup(sys.path.remove, HERE)
        from extract_card_trees import read_csp_list
        self.assertEqual(read_csp_list(csp), [{"name": "palmtrees", "x": -82.58, "y": 2.42, "z": -622.09, "size": 1.0}])
        self.assertEqual(report["cspTrees"], 1)

    def test_inventory_kinds_and_matches(self):
        stage = self.tmp / "inv"
        stage.mkdir()
        glb = GlbBuilder()
        leaf, star, trunk, bush = (glb.material(n) for n in ("Palm_Leaves", "trees_star", "PalmTrunk", "Bush_Leaf"))
        for material, x in ((leaf, 10.0), (leaf, 50.0)):
            glb.mesh(material, *crossed_cards(x, -20.0, 0.0, 8.0, 1.0, (0, 0, 100, 100)))
        glb.mesh(star, *star_cards(70.0, -20.0, 0.0, 9.0, 3.0))
        glb.mesh(trunk, *tube(30.0, -20.0, 0.0, 10.0))
        glb.mesh(bush, *crossed_cards(90.0, -20.0, 0.0, 1.5, 1.0, (0, 0, 100, 100)))
        for name in ("streetsigns1.001", "wall"):  # « street » ne compte pas comme « tree »
            glb.mesh(glb.material(name), *crossed_cards(110.0, -20.0, 0.0, 8.0, 1.0, (0, 0, 100, 100)))
        glb.save(stage / "stage.glb")
        # Godot (x, z) = (z AC, -x AC) : (12.9, -20) à 2,9 m du premier groupe, (53.1, -20) à 3,1 m du second
        _, report = self.run_inventory(stage, "tree:palmtrees.bin; 20,0,12.9; size= 1.00;\n"
                                              "tree:elmtrees.bin; 20,0,53.1; size= 1.00;\n")
        self.assertEqual(sorted(report["materials"]), ["Bush_Leaf", "PalmTrunk", "Palm_Leaves", "trees_star"])
        self.assertEqual(report["materials"]["Palm_Leaves"], {"groups": 2, "medianTrianglesPerGroup": 4.0,
                                                              "medianHeightM": 8.0, "kind": "carte"})
        self.assertEqual(report["materials"]["trees_star"]["groups"], 1)  # étoile soudée : un seul arbre
        self.assertEqual(report["materials"]["PalmTrunk"]["kind"], "3D")
        self.assertEqual(report["materials"]["Bush_Leaf"]["kind"], "petit")
        self.assertEqual(report["cardMaterials"], ["Palm_Leaves", "trees_star"])
        self.assertEqual((report["kn5Groups"], report["cardGroups"], report["groups3D"]), (5, 3, 1))
        self.assertEqual((report["cspTrees"], report["cspMatched"], report["kn5Matched"]), (2, 1, 1))
        self.assertEqual(report["rule"], "R2")
        self.assertFalse((stage / "vegetation.json").exists())

    def test_weld_joins_star_cards(self):
        sys.path.insert(0, HERE)
        self.addCleanup(sys.path.remove, HERE)
        from extract_card_trees import components
        pos, _, faces = star_cards(0.0, 0.0, 0.0, 9.0, 3.0)
        pos, faces = np.array(pos, dtype=np.float64), np.array(faces)
        self.assertEqual(len(components(pos, faces)), 6)
        self.assertEqual([n for _, n in components(pos, faces, weld=True)], [6])

    def run_config(self, stage, config):
        path = self.tmp / "config.json"
        path.write_text(json.dumps(config), "utf-8")
        result = subprocess.run([sys.executable, "-I", TOOL, "--stage", str(stage), "--config", str(path)],
                                capture_output=True, text=True, encoding="utf-8", errors="replace")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        return json.loads((stage / "vegetation.json").read_text("utf-8"))

    def test_snap_to_ground(self):
        stage = build_stage(self.tmp / "snap")
        glb = GlbBuilder()
        glb.image()
        card = glb.material("card", textured=True)
        asphalt = glb.material("ac_ml_27")
        grass = glb.material("grass")
        for x in (30.0, 60.0, 90.0):  # pieds des cartes à y = 5
            glb.mesh(card, *crossed_cards(x, -50.0, 5.0, 13.0, 3.0, RECTS["live_oak"]))
        glb.mesh(asphalt, [(-5, 0, 0), (5, 0, 0), (5, 0, -200), (-5, 0, -200)], [(0, 0)] * 4, [(0, 1, 2), (0, 2, 3)])
        # sol à 1 m sous le premier arbre, à 4,6 m sous le deuxième (sous le seuil : inchangé), rien sous le troisième
        for x, y in ((30.0, 1.0), (60.0, 4.6)):
            glb.mesh(grass, [(x - 4, y, -46), (x + 4, y, -46), (x + 4, y, -54), (x - 4, y, -54)], [(0, 0)] * 4,
                     [(0, 1, 2), (0, 2, 3)])
        glb.save(stage / "stage.glb")
        config = {"cards": ["card"], "cardSpecies": {"card": "sabal"}, "roadCheck": "ac_ml_27"}
        self.assertEqual([t["y"] for t in self.run_config(stage, config)["trees"]], [4.8, 4.8, 4.8])
        data = self.run_config(stage, dict(config, snapToGroundM=0.5))
        self.assertEqual([t["y"] for t in data["trees"]], [0.8, 4.8, 4.8])
        self.assertEqual({t["heightM"] for t in data["trees"]}, {8.0})

    def test_weld_cards_config(self):
        stage = build_stage(self.tmp / "star")
        glb = GlbBuilder()
        glb.image()
        star = glb.material("star", textured=True)
        asphalt = glb.material("ac_ml_27")
        # étoile large : les centres des triangles non soudés se répartissent à plus de MERGE_M
        glb.mesh(star, *star_cards(40.0, -50.0, 0.0, 9.0, 6.0))
        glb.mesh(asphalt, [(-5, 0, 0), (5, 0, 0), (5, 0, -200), (-5, 0, -200)], [(0, 0)] * 4, [(0, 1, 2), (0, 2, 3)])
        glb.save(stage / "stage.glb")
        config = {"cards": ["star"], "cardSpecies": {"star": "sabal"}, "roadCheck": "ac_ml_27"}
        self.assertGreater(len(self.run_config(stage, config)["trees"]), 1)
        self.assertEqual(len(self.run_config(stage, dict(config, weldCards=True))["trees"]), 1)

    def test_null_card_species_classified_by_thresholds(self):
        stage = build_stage(self.tmp / "null")
        with open(CONFIG, encoding="utf-8") as f:
            thresholds = json.load(f)["thresholds"]
        data = self.run_config(stage, {"cards": ["TREES_SEBRING_1"], "cardSpecies": {"TREES_SEBRING_1": None},
                                       "roadCheck": "ac_ml_27", "thresholds": thresholds})
        self.assertEqual(self.tree_at(data, 30, -50)["species"], "live_oak")
        self.assertEqual(self.tree_at(data, -30, -80)["species"], "laurel_oak")
        self.assertEqual(self.tree_at(data, 40, -120)["species"], "slender_oak")
        self.assertEqual(self.tree_at(data, 50, -60)["species"], "washingtonia")

    def test_card_regions_and_bush_material(self):
        stage = build_stage(self.tmp / "regions")
        glb = GlbBuilder()
        glb.image()
        card = glb.material("card", textured=True)
        bush = glb.material("bush", textured=True)
        asphalt = glb.material("ac_ml_27")
        glb.mesh(card, *crossed_cards(30.0, -50.0, 0.0, 8.0, 3.0, RECTS["slender_oak"]))  # centre (0.55, 0.2) : région conifère
        glb.mesh(card, *crossed_cards(60.0, -50.0, 0.0, 8.0, 3.0, RECTS["live_oak"]))     # hors région : classé par UV
        glb.mesh(bush, *crossed_cards(-30.0, -50.0, 0.0, 2.5, 1.0, RECTS["live_oak"]))    # avant les arbres par la position
        glb.mesh(bush, *crossed_cards(-60.0, -50.0, 0.0, 0.5, 1.0, RECTS["live_oak"]))    # sous la hauteur propre au buisson
        glb.mesh(asphalt, [(-5, 0, 0), (5, 0, 0), (5, 0, -200), (-5, 0, -200)], [(0, 0)] * 4, [(0, 1, 2), (0, 2, 3)])
        glb.save(stage / "stage.glb")
        with open(CONFIG, encoding="utf-8") as f:
            thresholds = json.load(f)["thresholds"]
        config = {"cards": ["card", "bush"], "cardSpecies": {"card": None, "bush": "scrub"}, "minHeightM": 4.0,
                  "roadCheck": "ac_ml_27", "thresholds": thresholds}
        plain = self.run_config(stage, config)
        self.assertEqual([t["species"] for t in plain["trees"]], ["slender_oak", "live_oak"])  # sans clé : buissons à 4 m, aucun
        regions = [{"material": "card", "species": "slash_pine", "box": [0.5, 0.0, 0.75, 0.5]}]
        data = self.run_config(stage, dict(config, cardRegions=regions, minHeightByMaterialM={"bush": 1.0}))
        self.assertEqual(data["replacesMaterials"], ["card", "bush"])
        self.assertEqual([t["species"] for t in data["trees"]], ["slash_pine", "live_oak", "scrub"])
        # les arbres gardent rang, variante et lacet : seule l'essence change
        for before, after in zip(plain["trees"], data["trees"]):
            self.assertEqual({k: v for k, v in before.items() if k != "species"}, {k: v for k, v in after.items() if k != "species"})
        self.assertAlmostEqual(data["trees"][2]["x"], -30.0, places=1)
        self.assertAlmostEqual(data["trees"][2]["heightM"], 2.5, places=2)

    def test_late_cards_keep_existing_ranks(self):
        stage = build_stage(self.tmp / "late")
        glb = GlbBuilder()
        glb.image()
        card = glb.material("card", textured=True)
        late = glb.material("late", textured=True)
        asphalt = glb.material("ac_ml_27")
        glb.mesh(card, *crossed_cards(30.0, -50.0, 0.0, 8.0, 3.0, RECTS["live_oak"]))
        glb.mesh(card, *crossed_cards(60.0, -50.0, 0.0, 8.0, 3.0, RECTS["live_oak"]))
        glb.mesh(late, *crossed_cards(-30.0, -50.0, 0.0, 8.0, 3.0, RECTS["live_oak"]))  # avant les autres par la position
        glb.mesh(asphalt, [(-5, 0, 0), (5, 0, 0), (5, 0, -200), (-5, 0, -200)], [(0, 0)] * 4, [(0, 1, 2), (0, 2, 3)])
        glb.save(stage / "stage.glb")
        with open(CONFIG, encoding="utf-8") as f:
            thresholds = json.load(f)["thresholds"]
        config = {"cards": ["card"], "cardSpecies": {"card": "live_oak"}, "minHeightM": 4.0,
                  "roadCheck": "ac_ml_27", "thresholds": thresholds}
        before = self.run_config(stage, config)["trees"]
        data = self.run_config(stage, dict(config, cards=["card", "late"], cardSpecies={"card": "live_oak", "late": "laurel_oak"},
                                           lateCards=["late"]))
        self.assertEqual(data["trees"][:2], before)
        self.assertEqual([t["species"] for t in data["trees"]], ["live_oak", "live_oak", "laurel_oak"])
        self.assertAlmostEqual(data["trees"][2]["x"], -30.0, places=1)

    def test_clearance_override(self):
        stage = build_stage(self.tmp / "clear")
        with open(CONFIG, encoding="utf-8") as f:
            config = json.load(f)
        without = self.run_config(stage, config)
        self.assertNotIn("clearanceM", without)
        self.assertFalse([t for t in without["trees"] if abs(t["x"] - 8) < 0.5])
        data = self.run_config(stage, dict(config, clearanceM=2.0))
        self.assertEqual(data["clearanceM"], 2.0)
        self.assertEqual(list(data)[:2], ["schemaVersion", "clearanceM"])
        self.assertAlmostEqual(self.tree_at(data, 8, -170)["rMaxM"], 4.5, places=2)  # 8 - 2 - 1,5

    def test_rule_choice(self):
        sys.path.insert(0, HERE)
        self.addCleanup(sys.path.remove, HERE)
        from extract_card_trees import choose_rule, material_kind
        self.assertEqual(choose_rule(3), "R2")
        self.assertEqual(choose_rule(0), "AUCUN")
        self.assertEqual(material_kind(64, 4.0), "carte")
        self.assertEqual(material_kind(65, 12.0), "3D")
        self.assertEqual(material_kind(4792, 3.8), "petit")

    def test_inverted_axis_fails(self):
        stage = build_stage(self.tmp / "bad", swap_axis=True)
        code, output = self.run_tool(stage)
        self.assertNotEqual(code, 0)
        self.assertIn("repère", output)
        self.assertFalse((stage / "vegetation.json").exists())


if __name__ == "__main__":
    unittest.main()
