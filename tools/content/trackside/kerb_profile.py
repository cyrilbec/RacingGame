"""Profil des dents de vibreur en Python, miroir du contrat (docs/plans/archives/58-details-bord-piste/contrat-profil.md).

`visual_height` est le profil ponctuel du GLB ; `footprint_sample` reproduit la hauteur et la pente moyennées sous l'empreinte
du pneu (valeurs de référence du contrat, vérifiées par test_glb_edit.py).
"""
import math

JOINT_PITCH = 1.2     # joint entre blocs tous les 1,2 m selon s
JOINT_WIDTH = 0.010   # largeur du joint
JOINT_DEPTH = 0.003   # creux du joint (visuel seul)
EDGE_BLEND = 0.03     # fondu de bord latéral


def smoothstep(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3.0 - 2.0 * x)


def end_taper(s, length, pitch):
    return smoothstep(s / pitch) * smoothstep((length - s) / pitch)


def visual_height(s, pitch, height, phase=0.0):
    """h(s) = H·(1 − cos(2π(s+φ)/λ))/2, toujours ≥ 0."""
    return height * (1.0 - math.cos(2.0 * math.pi * (s + phase) / pitch)) / 2.0


def lateral_blend(d, half_width):
    return smoothstep((half_width - abs(d)) / EDGE_BLEND)


def joint_depth(s):
    """Profil du joint (≥ 0, 0 hors joint) : trapèze de JOINT_WIDTH centré sur chaque multiple de JOINT_PITCH."""
    r = s - round(s / JOINT_PITCH) * JOINT_PITCH
    x = abs(r) / (JOINT_WIDTH / 2.0)
    if x >= 1.0:
        return 0.0
    return JOINT_DEPTH * min(1.0, (1.0 - x) / 0.5)


def sinc(x):
    return 1.0 if x == 0 else math.sin(math.pi * x) / (math.pi * x)


def footprint_sample(s, d, length, pitch, height, phase, half_width, a, w, theta):
    """(hauteur, pente) moyennées sous l'empreinte a × w de cap theta par rapport à la bande ; (0, 0) hors couverture."""
    k = sinc(2 * a * abs(math.cos(theta)) / pitch) * sinc(2 * w * abs(math.sin(theta)) / pitch)
    q = a * abs(math.sin(theta)) + w * abs(math.cos(theta))
    if q < 1e-6:
        c = 1.0 if abs(d) <= half_width else 0.0
    else:
        c = min(max((min(d + q, half_width) - max(d - q, -half_width)) / (2 * q), 0.0), 1.0)
    e = end_taper(s, length, pitch) if 0.0 <= s <= length else 0.0
    phase_angle = 2.0 * math.pi * (s + phase) / pitch
    hm = height / 2.0 * (1.0 - k * math.cos(phase_angle))
    slope = height * k * (math.pi / pitch) * math.sin(phase_angle)
    return c * e * hm, c * e * slope
