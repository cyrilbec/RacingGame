"""Moyennes de couleur linéaires (plan 86, prompt 04) : textures de scan et matériaux d'un GLB, pour ramener le scan à la couleur du circuit.

Hors Unreal (Pillow et numpy, absents du Python de l'éditeur) : appelé par rg_ground_scan.py via `python -I texture_means.py <entrée.json>`
et imprime un JSON {"scan": {clé: [r, g, b]}, "gltf": {matériau: [r, g, b]}}.
Entrée : {"scan": {clé: fichier PNG sRGB}, "glb": fichier, "materials": [noms]}. Matériau sans texture de couleur : facteur seul.
"""
import io
import json
import struct
import sys

import numpy as np
from PIL import Image


def linear_mean(image):
    rgb = np.asarray(image.convert("RGB").resize((256, 256)), dtype=np.float32) / 255.0
    lin = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    return [float(v) for v in lin.reshape(-1, 3).mean(axis=0)]


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    json_len = struct.unpack("<I", data[12:16])[0]
    doc = json.loads(data[20:20 + json_len])
    offset = 20 + json_len
    binary = b""
    while offset < len(data):
        length, kind = struct.unpack("<II", data[offset:offset + 8])
        if kind == 0x004E4942:
            binary = data[offset + 8:offset + 8 + length]
            break
        offset += 8 + length
    return doc, binary


def main():
    spec = json.loads(open(sys.argv[1], encoding="utf-8").read())
    out = {"scan": {}, "gltf": {}}
    for key, path in spec["scan"].items():
        out["scan"][key] = linear_mean(Image.open(path))
    doc, binary = read_glb(spec["glb"])
    wanted, cache = set(spec["materials"]), {}
    for material in doc.get("materials", []):
        name = material.get("name", "")
        if name not in wanted:
            continue
        pbr = material.get("pbrMetallicRoughness", {})
        factor = pbr.get("baseColorFactor", [1, 1, 1, 1])[:3]
        mean = [1.0, 1.0, 1.0]
        ref = pbr.get("baseColorTexture")
        if ref:
            source = doc["textures"][ref["index"]]["source"]
            if source not in cache:
                view = doc["bufferViews"][doc["images"][source]["bufferView"]]
                start = view.get("byteOffset", 0)
                cache[source] = linear_mean(Image.open(io.BytesIO(binary[start:start + view["byteLength"]])))
            mean = cache[source]
        out["gltf"][name] = [m * f for m, f in zip(mean, factor)]
    print(json.dumps(out))


main()
