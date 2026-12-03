"""Sabal palmetto : tronc court à gaines croisées en losange, 22 palmes costapalmées arquées. Géométrie dans `palm.py`."""
import palm

PARAMS = {
    "bark": "diamonds", "trunk_h": (6.0, 6.8), "trunk_r": 0.22, "taper": 0.90, "bow": (0.3, 0.8),
    "nfronds": 24, "elev": (68, -12), "L": (1.9, 2.4), "sag": (0.15, 0.40), "droop": (0.15, 0.6), "drop": 0.4,
    "rb": 1.05, "fan": 72, "t0": 0.45, "nleaf": 90, "wmul": 1.7, "rachis_r": 0.03,
    "skirt": (0, 0.0), "crown_rh": 2.4, "crown_rv": 2.2,
    "green": (0.14, 0.28, 0.10), "dry": (0.30, 0.21, 0.10),
}
PREVIEW = {"dist": 15.0, "look": 0.45}


def build_parts(rnd, p):
    return palm.build_parts(rnd, p)
