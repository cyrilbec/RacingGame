"""Chêne de Virginie : tronc court et massif à empattement, charpentières montantes qui
fourchent, branches basses rampantes, dôme continu (squelette seul, voir common.py)."""
import math

from mathutils import Vector

import common as C

PARAMS = {"height": 13.0, "spread": 12.0}


def skeleton(rnd, p):
    """Tronc court et massif à empattement, 3-4 charpentières montantes qui fourchent,
    2-3 branches basses qui s'allongent presque jusqu'au sol."""
    height, spread = p["height"], p["spread"]
    trunk_h = rnd.uniform(2.2, 3.0)
    lean = Vector((rnd.uniform(-0.1, 0.1), rnd.uniform(-0.1, 0.1), 1)).normalized()
    trunk = C._grow(rnd, Vector((0, 0, -0.3)), lean, trunk_h + 0.3, 0.72, 0.56, 0, 0.2, 0.03, lambda t: 0)
    trunk.rads = [r + 0.45 * math.exp(-max(p.z, 0) / 0.35) for r, p in zip(trunk.rads, trunk.pts)]
    wood = [trunk]
    for k in range(5):  # contreforts bas, fondus dans l'empattement
        az = k / 5 * math.tau + rnd.uniform(-0.3, 0.3)
        radial = Vector((math.cos(az), math.sin(az), 0))
        wood.append(C._grow(rnd, Vector((0, 0, 0.3)) + radial * 0.5, radial - Vector((0, 0, 0.35)),
                          rnd.uniform(0.6, 0.9), 0.28, 0.06, 0, 0.15, 0.02, lambda t: -0.02))

    def direction(az, elev):
        return Vector((math.cos(az) * math.cos(elev), math.sin(az) * math.cos(elev), math.sin(elev)))

    limbs = []
    az0 = rnd.uniform(0, math.tau)
    n_rise = rnd.randint(4, 5)
    for k in range(n_rise):  # charpentières montantes, qui s'ouvrent en arc
        az = az0 + k * math.tau / n_rise + rnd.uniform(-0.3, 0.3)
        start = trunk.pts[-1].lerp(trunk.pts[-4], rnd.uniform(0, 1))
        length = rnd.uniform(0.75, 0.95) * math.hypot(spread * 0.8, height - trunk_h)
        limb = C._grow(rnd, start, direction(az, math.radians(rnd.uniform(38, 58))), length,
                     rnd.uniform(0.42, 0.5), 0.06, 1, 0.3, 0.09, lambda t: -0.022, taper=1.2)
        limbs.append(limb)
        i = int(len(limb.pts) * rnd.uniform(0.3, 0.5))  # fourche
        fd = C._deviate(limb.dirs[i], math.radians(rnd.uniform(28, 45)), rnd.uniform(0, math.tau))
        fd = Vector((fd.x, fd.y, abs(fd.z))).normalized()
        limbs.append(C._grow(rnd, limb.pts[i] - fd * limb.rads[i] * 0.5, fd, length * rnd.uniform(0.55, 0.7),
                           limb.rads[i] * 0.75, 0.05, 1, 0.3, 0.09, lambda t: -0.02, taper=1.2))
    n_low = rnd.randint(2, 3)
    for k in range(n_low):  # branches basses rampantes
        az = az0 + (k + 0.5) * math.tau / n_low + rnd.uniform(-0.4, 0.4)
        start = trunk.pts[-1].lerp(trunk.pts[len(trunk.pts) // 2], rnd.uniform(0.2, 0.8))
        droop = rnd.uniform(0.025, 0.04)

        def tropism(t, droop=droop):  # s'affaisse puis remonte en bout
            return -droop if t < 0.6 else 0.08 * (t - 0.6) / 0.4

        limbs.append(C._grow(rnd, start, direction(az, math.radians(rnd.uniform(10, 22))),
                           spread * rnd.uniform(0.95, 1.15), rnd.uniform(0.3, 0.38), 0.05, 1, 0.3, 0.08,
                           tropism, min_z=1.2, taper=1.3))
    wood += limbs

    branches = []
    for limb in limbs:
        branches += C._children(rnd, limb, 2, 0.55, 0.2, lambda t: rnd.uniform(2.5, 4.5) * (1 - 0.35 * t),
                              (30, 60), 0.3, 0.55, 0.02, 0.35, 0.09, lambda t: 0.02)
    branches += C._fill_dome(rnd, limbs + branches, trunk_h, height, spread)
    twigs = []
    for br in branches:
        twigs += C._children(rnd, br, 3, 0.45, 0.2, lambda t: rnd.uniform(0.8, 1.6), (30, 70), 0.2,
                           0.6, 0.008, 0.3, 0.12, lambda t: 0.02)
    return trunk_h, wood, branches, twigs
