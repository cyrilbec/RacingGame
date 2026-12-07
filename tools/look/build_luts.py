"""Génère les tables d'étalonnage (LUT) communes aux deux clients depuis content/look/grading.json (plan 85, contrat-lut.md).

Sortie : content/look/luts/<nom>.png, bande 256x16 RGB 8 bits : tranche b (0-15) en colonnes 16b..16b+15, r en x dans la tranche, g en y.
Usage : python -I tools/look/build_luts.py [--definition grading.json] [--out dossier] [--identity]
Python standard seulement (zlib, struct).
"""
import argparse
import colorsys
import json
import math
import os
import struct
import sys
import zlib

SIZE = 16
PIVOT = 0.435
LUMA = (0.2126, 0.7152, 0.0722)


def clamp01(x):
    return 0.0 if x < 0.0 else 1.0 if x > 1.0 else x


def grade(c, p):
    """Étalonne (r, g, b) dans [0,1] selon les paramètres p (ordre du contrat)."""
    c = [c[i] * p["gain"][i] + p["lift"][i] * (1.0 - c[i]) for i in range(3)]
    c = [PIVOT + (v - PIVOT) * p["contrast"] for v in c]
    lum = sum(c[i] * LUMA[i] for i in range(3))
    mx, mn = max(c), min(c)
    if mx == mn:
        hue = 0.0
    else:
        hue = colorsys.rgb_to_hsv(*[clamp01(v) for v in c])[0] * 360.0
    w = 0.5 * (1.0 + math.cos(math.pi * (hue - 120.0) / 50.0)) if 70.0 <= hue <= 170.0 else 0.0
    s = p["saturation"] + p["green_boost"] * w
    c = [lum + (v - lum) * s for v in c]
    return tuple(clamp01(v) for v in c)


def identity(c, _p=None):
    return tuple(c)


def lut_rows(fn, p):
    """Lignes de pixels (y = g) de la bande : RGB 8 bits."""
    rows = []
    for g in range(SIZE):
        row = bytearray()
        for b in range(SIZE):
            for r in range(SIZE):
                out = fn((r / (SIZE - 1), g / (SIZE - 1), b / (SIZE - 1)), p)
                row.extend(int(round(clamp01(v) * 255.0)) for v in out)
        rows.append(bytes(row))
    return rows


def png_bytes(rows, width, height):
    def chunk(tag, data):
        body = tag + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)
    raw = b"".join(b"\x00" + r for r in rows)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def read_png_rows(data):
    """Relit un PNG RGB 8 bits sans entrelacement écrit par png_bytes (filtre 0) : (largeur, hauteur, lignes)."""
    assert data[:8] == b"\x89PNG\r\n\x1a\n"
    pos, idat, width, height = 8, b"", 0, 0
    while pos < len(data):
        length, tag = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + length]
        if tag == b"IHDR":
            width, height = struct.unpack(">II", body[:8])
        elif tag == b"IDAT":
            idat += body
        pos += 12 + length
    raw = zlib.decompress(idat)
    stride = width * 3 + 1
    return width, height, [raw[y * stride + 1:(y + 1) * stride] for y in range(height)]


def build(definition, out_dir, with_identity=False):
    with open(definition, encoding="utf-8") as f:
        doc = json.load(f)
    os.makedirs(out_dir, exist_ok=True)
    written = []
    jobs = [(name, grade, p) for name, p in doc["luts"].items()]
    if with_identity:
        jobs.append(("identity", identity, None))
    for name, fn, p in jobs:
        path = os.path.join(out_dir, name + ".png")
        with open(path, "wb") as f:
            f.write(png_bytes(lut_rows(fn, p), SIZE * SIZE, SIZE))
        written.append(path)
    return written


def main(argv):
    root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    ap = argparse.ArgumentParser()
    ap.add_argument("--definition", default=os.path.join(root, "content", "look", "grading.json"))
    ap.add_argument("--out", default=os.path.join(root, "content", "look", "luts"))
    ap.add_argument("--identity", action="store_true", help="écrit aussi identity.png (test)")
    a = ap.parse_args(argv)
    for path in build(a.definition, a.out, a.identity):
        print(path)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
