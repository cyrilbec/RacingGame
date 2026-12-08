"""Fonctions pures du modele a deux voies (contrat-modele.md).

Chaque fonction n'utilise que des operateurs CasADi (`ca.sin`, `ca.atan`, ...) :
elle accepte des flottants (evaluation numerique) comme des symboles SX/MX
(probleme de temps minimal), avec les memes expressions pour `validate` et `solve`.
Les parametres viennent de `model.json` (ecrit par `identify`). Charges par roue
dans l'ordre [FL, FR, RL, RR] ; gamma = charge deplacee de la gauche vers la droite (N).
"""
from __future__ import annotations

import casadi as ca

G = 9.81


def magic(x, fz, p, fz0):
    """Formule magique simplifiee. p = {mu0, pD, B, C, E} ; x = derive (rad) ou glissement (-)."""
    mu = p["mu0"] * (1.0 + p["pD"] * (fz - fz0) / fz0)
    bx = p["B"] * x
    return mu * fz * ca.sin(p["C"] * ca.atan(bx - p["E"] * (bx - ca.atan(bx))))


def mu_of_load(fz, p, fz0):
    return p["mu0"] * (1.0 + p["pD"] * (fz - fz0) / fz0)


def tire_fy(alpha, fz, axle):
    """Force laterale d'une roue de l'essieu `axle` (dict de model.json["tires"][...])."""
    return magic(alpha, fz, axle["lateral"], axle["fz0WheelN"])


def tire_fx(kappa, fz, axle):
    return magic(kappa, fz, axle["longitudinal"], axle["fz0WheelN"])


def ellipse(fx, fy, fz, mux, muy):
    """Valeur de l'ellipse de friction : <= 1 admissible."""
    return (fx / (mux * fz)) ** 2 + (fy / (muy * fz)) ** 2


def peak_slip(p, fz_ratio_unused=None):
    """Argument de l'arctan tel que sin(C*atan(.)) = 1 ; renvoie y* = tan(pi/(2C)) (C > 1)."""
    return ca.tan(ca.pi / (2.0 * p["C"]))


def downforce(v, aero):
    """Appui avant, arriere et trainee (N), F = c * v^2."""
    v2 = v * v
    return aero["cdFront"] * v2, aero["cdRear"] * v2, aero["cDrag"] * v2


def attitude(ax, gamma, geo):
    """Intensite de la manoeuvre A = sqrt((ax/g)^2 + (ay_eq/g)^2), ay_eq = gamma*t/(2 m h) : accelerations
    longitudinale et latérale equivalente (le transfert lateral gamma = 2 m ay h / t). Lisse en 0."""
    track = 0.5 * (geo["frontTrackMeters"] + geo["rearTrackMeters"])
    ay_eq = gamma * track / (2.0 * geo["massKg"] * geo["cogHeightMeters"])
    return ca.sqrt((ax / G) ** 2 + (ay_eq / G) ** 2 + 1e-6)


def smax(x, floor, eps):
    """max(x, floor) ; lisse sur une largeur eps si eps > 0 (derivees continues pour IPOPT)."""
    if eps <= 0.0:
        return ca.fmax(x, floor)
    d = x - floor
    return floor + 0.5 * (d + ca.sqrt(d * d + eps * eps))


def smin(a, b, eps):
    if eps <= 0.0:
        return ca.fmin(a, b)
    d = a - b
    return 0.5 * (a + b - ca.sqrt(d * d + eps * eps))


def wheel_loads(v, ax, gamma, slope, bank, geo, aero, loads=None, smooth=0.0):
    """Charges [FL, FR, RL, RR] : statique + transfert longitudinal sigma*m*ax*h/L + transfert
    lateral gamma (reparti par rollStiffnessFrontFraction) + appui aero * retention.
    Normale : m*g*cos(slope)*cos(bank). `loads` (model.json["loads"], ajout au contrat) : sigma
    (`longTransferScale`) et retention de l'appui en manoeuvre rho_a = max(0, 1 - s_a*A)
    (`retentionFront`, `retentionRear`), moins une perte de charge d'essieu proportionnelle a A
    (`deficitFront`, `deficitRear`, en poids) ; absent : sigma = 1, retention = 1, pas de perte
    (modele du contrat). `smooth` (N) : lissage des max/min (solveur de temps minimal) ; 0 = exact."""
    m = geo["massKg"]
    wf = geo["frontWeightFraction"]
    fn = m * G * ca.cos(slope) * ca.cos(bank)
    dff, dfr, _ = downforce(v, aero)
    sigma, lost_front, lost_rear = 1.0, 0.0, 0.0
    if loads:
        a = attitude(ax, gamma, geo)
        e_unit = smooth / (m * G)
        dff = dff * smax(1.0 - loads["retentionFront"] * a, 0.0, e_unit)
        dfr = dfr * smax(1.0 - loads["retentionRear"] * a, 0.0, e_unit)
        sigma = loads["longTransferScale"]
        lost_front = loads["deficitFront"] * fn * a
        lost_rear = loads["deficitRear"] * fn * a
    dlong = sigma * m * ax * geo["cogHeightMeters"] / geo["wheelbaseMeters"]
    front = wf * fn + dff - dlong - lost_front
    rear = (1.0 - wf) * fn + dfr + dlong - lost_rear
    rf = geo["rollStiffnessFrontFraction"]
    fl, fr = pair_loads(front, rf * gamma, smooth)
    rl, rr = pair_loads(rear, (1.0 - rf) * gamma, smooth)
    return [fl, fr, rl, rr]


def pair_loads(axle, transfer, smooth=0.0):
    """Charges (gauche, droite) d'un essieu : moitie -/+ transfer/2, la roue interieure ne descend pas sous 0
    (la roue exterieure reprend le reste) ; somme conservee."""
    total = smax(axle, 0.0, smooth)
    left = smin(smax(axle / 2.0 - transfer / 2.0, 0.0, smooth), total, smooth)
    return left, total - left


def envelope(v, table, step):
    """Enveloppe moteur ou frein : interpolation lineaire de `table` (pas `step` m/s), plate au-dela."""
    n = len(table)
    knots = [step * k for k in range(n)]
    f = ca.interpolant("env", "linear", [knots], list(table))
    return f(ca.fmin(ca.fmax(v, 0.0), knots[-1]))


def max_drive_force(v, mdl):
    return envelope(v, mdl["power"]["driveForceN"], mdl["power"]["speedStepMps"])


def max_brake_force(v, mdl):
    return envelope(v, mdl["power"]["brakeForceN"], mdl["power"]["speedStepMps"])


def to_function(name, fn, n_in):
    """Enveloppe numerique : ca.Function de n_in scalaires symboliques (evaluable en lot)."""
    xs = [ca.SX.sym(f"x{i}") for i in range(n_in)]
    return ca.Function(name, xs, [fn(*xs)])
