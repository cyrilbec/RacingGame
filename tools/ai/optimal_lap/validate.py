"""Enveloppe g-g-v du modele identifie (etats stationnaires) contre ident.json["ggv"].

Memes expressions que `solve` : charges, formule magique et enveloppes de `model.py`.
  ayMax(v) : virage stationnaire (rotation et lacet en equilibre) ; chaque essieu doit fournir sa part
             de m*ay (avant wf, arriere 1-wf), la charge etant celle de l'essieu a ce niveau d'ay ;
  axMax(v) : droite, min(effort moteur, adherence de l'essieu moteur) - trainee ;
  axMin(v) : droite, min(effort de frein, somme des adherences des essieux, ABS par essieu) + trainee.
"""
from __future__ import annotations

import json
from pathlib import Path

import casadi as ca
import numpy as np
from scipy.optimize import brentq

import model as M

TOLERANCE = 0.03
_ALPHA = np.linspace(0.0, 0.6, 1201)  # derive (rad)
_KAPPA = np.linspace(0.0, 0.6, 1201)  # glissement (-)


def _curve(name, fn):
    """Fonction scalaire (x, fz) -> force, evaluable en lot."""
    return M.to_function(name, fn, 2).map(len(_ALPHA))


def _peak_pair(f, grid, fz_a, fz_b):
    """max sur x de f(x, fz_a) + f(x, fz_b) (une meme valeur de x sur les deux roues d'un essieu)."""
    a = np.asarray(f(grid[None, :], np.full((1, grid.size), fz_a))).ravel()
    b = np.asarray(f(grid[None, :], np.full((1, grid.size), fz_b))).ravel()
    return float(np.max(a + b))


class Envelope:
    def __init__(self, mdl):
        self.m = mdl
        self.geo = mdl["geometry"]
        self.aero = mdl["aero"]
        self.loads = mdl.get("loads")
        t = mdl["tires"]
        self.fy = {k: _curve("fy" + k, lambda a, z, k=k: M.tire_fy(a, z, t[k])) for k in t}
        self.fx = {k: _curve("fx" + k, lambda a, z, k=k: M.tire_fx(a, z, t[k])) for k in t}
        self.track = 0.5 * (self.geo["frontTrackMeters"] + self.geo["rearTrackMeters"])

    def with_loads(self, loads):
        """Meme enveloppe (courbes de pneus deja compilees) avec d'autres parametres `loads` : l'identification les balaie."""
        other = object.__new__(Envelope)
        other.__dict__.update(self.__dict__, loads=loads, m={**self.m, "loads": loads})
        return other

    def _loads(self, v, ax, ay):
        g = self.geo
        gamma = 2.0 * g["massKg"] * ay * g["cogHeightMeters"] / self.track
        return [float(x) for x in M.wheel_loads(v, ax, gamma, 0.0, 0.0, g, self.aero, self.loads)]

    def lateral(self, v):
        g, lo = self.geo, self.loads or {}
        wf = g["frontWeightFraction"]

        def margin(ay):
            fl, fr, rl, rr = self._loads(v, 0.0, ay)
            # part avant de la force laterale : equilibre de lacet, corrige du couple d'auto-alignement et du braquage
            front = wf + lo.get("yawBalanceOffset", 0.0) + lo.get("yawBalanceSteer", 0.0) * ay * g["wheelbaseMeters"] / v**2
            cap_f = _peak_pair(self.fy["front"], _ALPHA, fl, fr)
            cap_r = _peak_pair(self.fy["rear"], _ALPHA, rl, rr)
            return min(cap_f / front, cap_r / (1.0 - front)) / g["massKg"] - ay

        return brentq(margin, 0.0, 60.0, xtol=1e-6)

    def _drag(self, v):
        return float(M.downforce(v, self.aero)[2])

    def accel(self, v):
        g, m = self.geo, self.geo["massKg"]
        drive = float(M.max_drive_force(v, self.m))
        drag = self._drag(v)

        def margin(ax):  # RWD : l'essieu arriere porte l'effort ; le transfert depend d'ax
            fl, fr, rl, rr = self._loads(v, ax, 0.0)
            return _peak_pair(self.fx["rear"], _KAPPA, rl, rr) - (m * ax + drag)

        # trainee au-dessus de l'adherence (vitesse inatteignable) : pas d'acceleration
        traction = (brentq(margin, 0.0, 60.0, xtol=1e-6) * m + drag) if margin(0.0) > 0.0 else drag
        return (min(drive, traction) - drag) / m

    def brake(self, v):
        """ABS par essieu du solveur : chaque essieu tient son pic d'adhesion, la repartition suit les charges."""
        g, m = self.geo, self.geo["massKg"]
        env = float(M.max_brake_force(v, self.m))
        drag = self._drag(v)

        def margin(ax):  # ax > 0 : deceleration
            fl, fr, rl, rr = self._loads(v, -ax, 0.0)
            cap = _peak_pair(self.fx["front"], _KAPPA, fl, fr) + _peak_pair(self.fx["rear"], _KAPPA, rl, rr)
            return cap + drag - m * ax

        tire = brentq(margin, 0.0, 80.0, xtol=1e-6) * m - drag
        return -(min(env, tire) + drag) / m

    def ggv(self, v):
        return {"ayMaxMps2": self.lateral(v), "axMaxMps2": self.accel(v), "axMinMps2": self.brake(v)}


def validate(folder: Path):
    ident = json.loads((folder / "ident.json").read_text())
    mdl = json.loads((folder / "model.json").read_text())
    env = Envelope(mdl)
    rows = []
    for ref in ident.get("ggvWarm", ident["ggv"]):
        got = env.ggv(ref["speedMps"])
        for key in ("ayMaxMps2", "axMaxMps2", "axMinMps2"):
            rows.append({"speedMps": ref["speedMps"], "quantity": key, "reference": ref[key],
                         "model": got[key], "relError": abs(got[key] - ref[key]) / abs(ref[key])})
    return rows


def report(rows, tol=TOLERANCE):
    lines = ["  v (m/s)  grandeur    solveur    modele   ecart"]
    for r in rows:
        flag = "" if r["relError"] <= tol else "  <-- > 3 %"
        lines.append(f"  {r['speedMps']:7.0f}  {r['quantity']:10s} {r['reference']:9.3f} {r['model']:9.3f} {r['relError']:6.1%}{flag}")
    return "\n".join(lines)
