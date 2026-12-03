"""Chêne élancé : tronc droit dégagé jusqu'à 6 m, petites charpentières à 60-75°, couronne ovoïde
étroite (rayon horizontal du dôme = spread · 1,1, spread = 3), sans mousse."""
import math

from mathutils import Vector

import common as C

PARAMS = {
    "height": 14.0, "spread": 3.0, "moss": False,
    "under": (5.0, 0.8, 3.0), "clump_radius": (0.8, 1.4), "core_skip": 0.3, "gap": (0.5, 0.3),
    "leaf": {"aspect": 0.40, "tint": (1.0, 1.0, 1.0), "size_mul": 0.8},
}


def direction(az, elev):
    return Vector((math.cos(az) * math.cos(elev), math.sin(az) * math.cos(elev), math.sin(elev)))


def skeleton(rnd, p):
    height, spread = p["height"], p["spread"]
    trunk_h = rnd.uniform(5.2, 6.0)
    lean = Vector((rnd.uniform(-0.03, 0.03), rnd.uniform(-0.03, 0.03), 1)).normalized()
    trunk = C._grow(rnd, Vector((0, 0, -0.3)), lean, trunk_h + 0.3, 0.30, 0.20, 0, 0.25, 0.012, lambda t: 0)
    trunk.rads = [r + 0.1 * math.exp(-max(q.z, 0) / 0.35) for r, q in zip(trunk.rads, trunk.pts)]
    wood = [trunk]
    limbs = []
    n = rnd.randint(5, 6)
    az0 = rnd.uniform(0, math.tau)
    for k in range(n):
        az = az0 + k * math.tau / n + rnd.uniform(-0.4, 0.4)
        start = trunk.pts[-1].lerp(trunk.pts[-4], rnd.uniform(0, 1))
        length = rnd.uniform(0.3, 0.5) * math.hypot(spread, height - trunk_h)
        limbs.append(C._grow(rnd, start, direction(az, math.radians(rnd.uniform(60, 75))), length,
                             rnd.uniform(0.12, 0.16), 0.03, 1, 0.3, 0.08, lambda t: 0.01, taper=1.2))
    wood += limbs
    branches = []
    for limb in limbs:
        branches += C._children(rnd, limb, 2, 0.45, 0.15, lambda t: rnd.uniform(1.0, 1.9) * (1 - 0.4 * t),
                                (35, 60), 0.4, 0.4, 0.02, 0.3, 0.07, lambda t: 0.02)
    branches += C._fill_dome(rnd, limbs + branches, trunk_h, height, spread, gap=0.9, hmul=1.1, min_z=5.2, zc_off=3.8, samples=520)
    twigs = []
    for br in branches:
        twigs += C._children(rnd, br, 3, 0.35, 0.2, lambda t: rnd.uniform(0.6, 1.1), (30, 70), 0.2,
                             0.6, 0.008, 0.3, 0.12, lambda t: 0.02)
    return trunk_h, wood, branches, twigs
