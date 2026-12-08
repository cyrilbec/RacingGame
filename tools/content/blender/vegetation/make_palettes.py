"""Palettes d'automne du plan 91 : content/vegetation/palettes/<id>.png, 256x1, sRGB.

Abscisse = luminance du feuillage d'été (0 à 1), couleur = teinte d'automne correspondante (les feuilles sombres
d'été donnent les teintes profondes, les claires les teintes vives). Sans Blender ni bibliothèque tierce :

    python -I tools/content/blender/vegetation/make_palettes.py

Références (photos d'automne, observation seulement, jamais copiées ; sources dans content/vegetation/README.md) :
tulipier de Virginie jaune d'or franc ; liquidambar mêlant rouge, pourpre et orangé sur un même arbre ; caryer or
bronze ; chêne élancé (chêne rouge/noir du Piémont) roux brun ; chêne-laurier brun terne, feuilles persistantes
tardivement ternies ; platane jaune brun (feuilles qui sèchent sur l'arbre) ; peuplier d'Italie jaune vif. Les arrêts sont des couleurs sRGB 0-255 ; l'interpolation est linéaire entre arrêts.
"""
import os
import struct
import sys
import zlib

W = 256
# id -> arrêts (abscisse de luminance, (R, G, B))
PALETTES = {
    "tulip_poplar": [(0.00, (120, 78, 14)), (0.35, (196, 136, 20)), (0.70, (240, 190, 40)), (1.00, (252, 226, 96))],
    "sweetgum": [(0.00, (74, 24, 58)), (0.25, (132, 28, 52)), (0.50, (196, 44, 32)), (0.75, (226, 108, 36)), (1.00, (240, 168, 56))],
    "hickory": [(0.00, (104, 70, 22)), (0.40, (170, 118, 30)), (0.75, (212, 164, 52)), (1.00, (236, 200, 96))],
    "slender_oak": [(0.00, (70, 36, 20)), (0.40, (126, 62, 28)), (0.75, (170, 90, 40)), (1.00, (198, 128, 62))],
    "plane_tree": [(0.00, (92, 62, 30)), (0.40, (150, 106, 44)), (0.75, (192, 150, 66)), (1.00, (214, 184, 104))],
    "lombardy_poplar": [(0.00, (150, 112, 12)), (0.40, (206, 164, 18)), (0.75, (242, 208, 36)), (1.00, (252, 236, 88))],
    "laurel_oak": [(0.00, (66, 52, 34)), (0.45, (104, 82, 52)), (0.80, (136, 112, 72)), (1.00, (158, 134, 90))],
}


def sample(stops, x):
    if x <= stops[0][0]:
        return stops[0][1]
    for (xa, ca), (xb, cb) in zip(stops, stops[1:]):
        if x <= xb:
            t = (x - xa) / (xb - xa)
            return tuple(ca[i] + (cb[i] - ca[i]) * t for i in range(3))
    return stops[-1][1]


def png_rgb(width, rows):
    def chunk(tag, data):
        body = tag + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)
    raw = b"".join(b"\x00" + bytes(row) for row in rows)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, len(rows), 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def main():
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", "content", "vegetation", "palettes")
    os.makedirs(out, exist_ok=True)
    for pid, stops in PALETTES.items():
        row = []
        for i in range(W):
            row += [int(round(c)) for c in sample(stops, i / (W - 1))]
        path = os.path.normpath(os.path.join(out, pid + ".png"))
        with open(path, "wb") as f:
            f.write(png_rgb(W, [row]))
        print(f"[palettes] {path}")


if __name__ == "__main__":
    sys.exit(main())
