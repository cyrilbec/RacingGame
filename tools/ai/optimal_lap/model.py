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


def wheel_loads(v, ax, gamma, slope, bank, geo, aero):
    """Charges [FL, FR, RL, RR] : statique + transfert longitudinal m*ax*h/L + transfert
    lateral gamma (reparti par rollStiffnessFrontFraction) + appui aero.
    Normale : m*g*cos(slope)*cos(bank)."""
    m = geo["massKg"]
    wf = geo["frontWeightFraction"]
    fn = m * G * ca.cos(slope) * ca.cos(bank)
    dff, dfr, _ = downforce(v, aero)
    dlong = m * ax * geo["cogHeightMeters"] / geo["wheelbaseMeters"]
    front = wf * fn + dff - dlong
    rear = (1.0 - wf) * fn + dfr + dlong
    rf = geo["rollStiffnessFrontFraction"]
    return [
        front / 2.0 - rf * gamma / 2.0,
        front / 2.0 + rf * gamma / 2.0,
        rear / 2.0 - (1.0 - rf) * gamma / 2.0,
        rear / 2.0 + (1.0 - rf) * gamma / 2.0,
    ]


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
