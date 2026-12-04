"""Chêne laurier : tronc droit et dégagé jusqu'à 4 m, 5 à 6 charpentières à 50-65°, dôme rond plus
haut que large, sans branches rampantes ni mousse, feuilles étroites et claires."""
import math

from mathutils import Vector

import common as C

# 15 % plus claire et plus jaune que le chêne de Virginie (teinte multipliée sur la palette de base)
PARAMS = {
    "height": 18.0, "spread": 6.5, "moss": False,
    "under": (4.0, 1.2, 7.0), "clump_radius": (1.2, 2.3), "core_skip": 0.6, "gap": (0.3, 0.5),
    "leaf": {"aspect": 0.30, "tint": (1.28, 1.17, 0.80), "size_mul": 1.1},
}


def direction(az, elev):
    return Vector((math.cos(az) * math.cos(elev), math.sin(az) * math.cos(elev), math.sin(elev)))


def skeleton(rnd, p):
    height, spread = p["height"], p["spread"]
    trunk_h = rnd.uniform(4.0, 4.6)
    lean = Vector((rnd.uniform(-0.04, 0.04), rnd.uniform(-0.04, 0.04), 1)).normalized()
    trunk = C._grow(rnd, Vector((0, 0, -0.3)), lean, trunk_h + 0.3, 0.42, 0.30, 0, 0.25, 0.015, lambda t: 0)
    trunk.rads = [r + 0.18 * math.exp(-max(q.z, 0) / 0.4) for r, q in zip(trunk.rads, trunk.pts)]
    wood = [trunk]
    limbs = []
    n = rnd.randint(5, 6)
    az0 = rnd.uniform(0, math.tau)
    for k in range(n):
        az = az0 + k * math.tau / n + rnd.uniform(-0.35, 0.35)
        start = trunk.pts[-1].lerp(trunk.pts[-4], rnd.uniform(0, 1))
        length = rnd.uniform(0.38, 0.52) * math.hypot(spread, height - trunk_h)
        limb = C._grow(rnd, start, direction(az, math.radians(rnd.uniform(55, 68))), length,
                       rnd.uniform(0.26, 0.32), 0.05, 1, 0.3, 0.1, lambda t: 0.03, taper=1.2)
        limbs.append(limb)
        i = int(len(limb.pts) * rnd.uniform(0.35, 0.55))  # fourche haute
        fd = C._deviate(limb.dirs[i], math.radians(rnd.uniform(25, 40)), rnd.uniform(0, math.tau))
        fd = Vector((fd.x, fd.y, abs(fd.z))).normalized()
        limbs.append(C._grow(rnd, limb.pts[i] - fd * limb.rads[i] * 0.5, fd, length * rnd.uniform(0.5, 0.65),
                             limb.rads[i] * 0.7, 0.04, 1, 0.3, 0.1, lambda t: 0.01, taper=1.2))
    wood += limbs
    branches = []
    for limb in limbs:
        branches += C._children(rnd, limb, 2, 0.5, 0.2, lambda t: rnd.uniform(2.0, 3.6) * (1 - 0.35 * t),
                                (30, 60), 0.35, 0.5, 0.02, 0.35, 0.09, lambda t: 0.02)
    branches += C._fill_dome(rnd, limbs + branches, trunk_h, height, spread, hmul=1.0, min_z=4.2, zc_off=5.0)
    twigs = []
    for br in branches:
        twigs += C._children(rnd, br, 3, 0.4, 0.2, lambda t: rnd.uniform(0.8, 1.5), (30, 70), 0.2,
                             0.6, 0.008, 0.3, 0.12, lambda t: 0.02)
    return trunk_h, wood, branches, twigs
