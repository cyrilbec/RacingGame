"""Washingtonia : tronc fin annelé légèrement courbé, 28 palmes en éventail (phyllotaxie 137,5°),
jupe de palmes sèches sous la couronne. Géométrie dans `palm.py`."""
import palm

PARAMS = {
    "bark": "rings", "trunk_h": (14.6, 15.6), "trunk_r": 0.25, "taper": 0.82, "bow": (0.6, 1.2),
    "nfronds": 28, "elev": (72, -42), "L": (1.4, 1.9), "sag": (0.10, 0.55), "droop": (0.25, 0.95), "drop": 0.8,
    "rb": 1.3, "fan": 100, "t0": 0.80, "nleaf": 90, "wmul": 2.4, "rachis_r": 0.035,
    "skirt": (15, 1.9), "crown_rh": 2.8, "crown_rv": 2.6,
    "green": (0.20, 0.30, 0.09), "dry": (0.30, 0.21, 0.10),
}
PREVIEW = {"dist": 21.0, "look": 0.45}


def build_parts(rnd, p):
    return palm.build_parts(rnd, p)
