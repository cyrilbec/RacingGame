"""Prototype hors jeu de la brosse discretisee (plan 123, prompt 02).

Implemente les etapes 1 a 10 de docs/plans/archives/123-mz-brosse-pression-pneu/contrat-brosse.md et les lois de contrat-pression.md pour une
roue au glissement impose (v_s, u_r, F_z donnes). Oracle des scenarios C# : memes formules, etat stocke en float32, calculs en double.

Correctif du prompt 07 : l'etape 5 resout l'equilibre de la carcasse par Newton (SOLVER = "newton") ; l'ancien point fixe a dix iterations
("picard") divergeait au-dela du pic des que v_sx != 0 (commande "parasite").

Usage (depuis la racine du depot) :
  python -I tools/pneu/brosse_discretisee.py mesures [--rapide]   mesures 1 a 5 du prompt 02 (texte, longue : ~1 h)
  python -I tools/pneu/brosse_discretisee.py cadences             mesure 4 seule (cadences 400 a 4 000 Hz)
  python -I tools/pneu/brosse_discretisee.py cas 32 10 4.45       cas de reference (tableau markdown : N, N adversaire, angle du pic en degres)
  python -I tools/pneu/brosse_discretisee.py parasite            parasite de l'ancien point fixe (picard) contre Newton, roue avant de la 992 GT3 R
  python -I tools/pneu/brosse_discretisee.py cout                 decompte du cout (mesure 6)
  python -I tools/pneu/brosse_discretisee.py proprietes           verifie les proprietes analytiques du contrat

Hors modele (volontairement) : resistance au roulement et poussee de carrossage (etape 8) valent 0 ici, un seul profil de sol, aucune
charge variable : on isole la brosse. Frottement : mu = 1,6, kappa = 0,7, v_ref = 4 m/s (le profil asphalte des vehicules depend du
compose, de la charge et de la temperature : pas de lecture sans ambiguite).
"""
from __future__ import annotations

import json
import math
import sys
from dataclasses import dataclass, field, replace
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
G = 9.81
DEFAULT_VN = 0.1
UNLOADED_TAU = 0.02
MAX_ELEMENTS = 32
FIXED_POINT_ITERATIONS = 10
SOLVER = "newton"        # "newton" (contrat, etape 5) ou "picard" (ancien point fixe, divergent : sert a reproduire le parasite)
NEWTON_ITERATIONS = 6
MU, KAPPA, V_REF = 1.6, 0.7, 4.0
CARS = ("2024_porsche_992_gt3_r", "porsche_992_gt3_cup", "mercedes_amg_gt3", "indycar_2026_road")
F32 = np.float32


# ----------------------------------------------------------------------------- lois de pression (contrat-pression)
def pressure_ratio(p_bar: float, nominal_bar: float) -> float:
    return (p_bar - nominal_bar) / nominal_bar


def radial_stiffness(nominal: float, dp: float, pfz1: float) -> float:
    return nominal * (1.0 + pfz1 * dp)


def carcass_stiffness(nominal: float, dp: float, pcf3: float) -> float:
    return nominal * (1.0 + pcf3 * dp)


def grip_factor(dp: float, pp3: float, pp4: float) -> float:
    return max(0.0, 1.0 + pp3 * dp + pp4 * dp * dp)


# ----------------------------------------------------------------------------- parametres d'une roue
@dataclass
class Wheel:
    """Parametres d'une roue avant (une voiture), pression nominale (dp = 0) sauf indication."""
    name: str = ""
    radius: float = 0.3475
    tire_rate: float = 275000.0        # raideur radiale NOMINALE (N/m)
    cpx: float = 6.3e6                 # raideur de brosse (N/m2)
    cpy: float = 9.3e6
    ccx: float = 480000.0              # raideur de carcasse nominale (N/m)
    ccy: float = 515000.0
    k_psi: float = 600.0               # raideur de torsion (N.m/rad)
    mu: float = MU
    mu_x_ratio: float = 1.0            # mu_x / mu_y (1 : isotrope, comme le reste du prototype)
    kappa_x: float = KAPPA
    kappa_y: float = KAPPA
    v_ref: float = V_REF
    static_front_load: float = 3000.0  # charge statique d'une roue avant (N)
    nominal_bar: float = 1.95
    pfz1: float = 0.0
    pcfx3: float = 0.0
    pcfy3: float = 0.0
    ppx3: float = 0.0
    ppx4: float = 0.0
    ppy3: float = 0.0
    ppy4: float = 0.0
    bar: float | None = None           # None : pression nominale

    @property
    def dp(self) -> float:
        return 0.0 if self.bar is None else pressure_ratio(self.bar, self.nominal_bar)

    @property
    def outer_load(self) -> float:
        return 1.4 * self.static_front_load


def load_car(car: str, **over) -> Wheel:
    d = json.loads((ROOT / "content" / "vehicles" / car / "vehicle.json").read_text(encoding="utf-8-sig"))
    ph, pm = d["physics"], d["physicsModel"]
    front = pm["front"]
    su = ph["suspension"]
    radius = ph.get("frontWheelRadiusMeters", ph["wheelRadiusMeters"])
    comps = [(m["massKg"], m["positionMeters"][0]) for m in ph["massComponents"]]
    xf = su["front"]["kinematics"]["wheelCenter"][0]
    xr = su["rear"]["kinematics"]["wheelCenter"][0]
    for ax, x in (("front", xf), ("rear", xr)):
        comps.append((2 * su[ax]["unsprungWheel"]["massKg"], x))
    mass = sum(m for m, _ in comps)
    xcg = sum(m * x for m, x in comps) / mass
    front_share = (xcg - xr) / (xf - xr)
    w = Wheel(name=car, radius=radius, tire_rate=su["front"]["unsprungWheel"]["tireRateNPerMeter"],
              cpx=front["brushStiffnessLongitudinalNPerM2"], cpy=front["brushStiffnessLateralNPerM2"],
              ccx=front["carcassLongitudinalStiffnessNPerM"], ccy=front["carcassLateralStiffnessNPerM"],
              k_psi=front["carcassTorsionalStiffnessNmPerRad"],
              static_front_load=G * mass * front_share / 2.0,
              nominal_bar=ph["tires"]["frontModel"].get("nominalPressureBar", 1.95))
    return replace(w, **over)


# ----------------------------------------------------------------------------- brosse discretisee
class DiscreteBrush:
    """Une roue : etat (champ de deflexion, masque, carcasse, torsion) et Step. Etat en float32 comme PhysicsModelState."""

    def __init__(self, n: int):
        if not 1 <= n <= MAX_ELEMENTS:
            raise ValueError("elementCount hors 1..32")
        self.n = n
        self.xi = -1.0 + (2.0 * np.arange(n) + 1.0) / n
        self.delta = np.zeros((n, 2), F32)
        self.mask = np.zeros(n, bool)
        self.e = np.zeros(2, F32)
        self.psi = F32(0)

    def release(self, dt: float) -> None:
        f = math.exp(-dt / UNLOADED_TAU)
        self.delta = (self.delta.astype(np.float64) * f).astype(F32)
        self.e = (self.e.astype(np.float64) * f).astype(F32)
        self.psi = F32(float(self.psi) * f)
        self.mask[:] = False

    # -- une evaluation des elements (etapes 5 et 6), v_sb : vitesse de glissement de la base (2,). cls : classe fixee a l'etape 5
    #    (True = glissant), g0 : limite cinetique fixee a l'etape 5 (a |v_s|). Facteur continu : adherent min(1, 1/u), glissant
    #    min(1, g0/u). Sans classe (cls None) : evaluation d'essai de l'etape 5, renvoie u, g0 et la deflexion d'essai.
    def _elements(self, d0, tau, cls, g0, kx, ky, mux, muy, q, vsb, wh):
        dt_ = d0 + tau[:, None] * vsb[None, :]
        with np.errstate(divide="ignore", invalid="ignore"):
            nx = kx * dt_[:, 0] / (mux * q)
            ny = ky * dt_[:, 1] / (muy * q)
            u = np.sqrt(nx * nx + ny * ny)
            if cls is None:
                kap = wh.kappa_y + (wh.kappa_x - wh.kappa_y) * np.where(u > 0, nx * nx / (u * u), 0.0)
                g0 = kap + (1.0 - kap) * math.exp(-math.hypot(*vsb) / wh.v_ref)
                return u, g0, dt_
            scale = np.minimum(1.0, np.where(cls, g0, 1.0) / u)
        valid = (q > 0) & (u > 0)
        delta = np.where(valid[:, None], dt_ * scale[:, None], 0.0)
        bit = valid & cls
        f = np.stack([kx * delta[:, 0], ky * delta[:, 1]], axis=1)
        return delta, bit, f

    def _newton(self, d0, tau, cls, g0, kx, ky, mux, muy, q, vs, e_old, c, dt, valid):
        """Equilibre de la carcasse c e* = sum f_i(v_sb) par Newton (essai) : delta_i = projection de delta^t sur l'ellipse de limite G_i
        (G_i = g0_i glissant, 1 adherent), e* = e + (v_s - v_sb) dt. Jacobien : somme de matrices 2x2 (monotone, donc bien pose)."""
        lim = np.where(cls, g0, 1.0)
        m = np.stack([mux * q, muy * q], axis=1)                 # diag M_i = mu q (N)
        k = np.array([kx, ky])
        v = vs.copy()
        for _ in range(NEWTON_ITERATIONS):
            dt_ = d0 + tau[:, None] * v[None, :]
            n = k[None, :] * dt_ / np.where(valid[:, None], m, 1.0)
            u = np.hypot(n[:, 0], n[:, 1])
            over = valid & (u > lim)
            scale = np.where(over, lim / np.where(u > 0, u, 1.0), 1.0)
            delta = np.where(valid[:, None], dt_ * scale[:, None], 0.0)
            f_sum = (k[None, :] * delta).sum(axis=0)
            # Jacobien df/dv : tau M dnp/dn D, D = K M^-1
            uu = np.where(u > 0, u, 1.0)
            nh = n / uu[:, None]
            sc = np.where(over, scale, 1.0)
            ov = over.astype(float)
            dn = np.empty((len(u), 2, 2))
            dn[:, 0, 0] = 1.0 - ov * (1.0 - sc * (1.0 - nh[:, 0] * nh[:, 0]))
            dn[:, 1, 1] = 1.0 - ov * (1.0 - sc * (1.0 - nh[:, 1] * nh[:, 1]))
            dn[:, 0, 1] = dn[:, 1, 0] = -ov * sc * nh[:, 0] * nh[:, 1]
            mm = np.where(valid[:, None], m, 1.0)
            w_t = np.where(valid, tau, 0.0)
            jac = np.zeros((2, 2))
            for aa in range(2):
                for bq in range(2):
                    jac[aa, bq] = float((w_t * mm[:, aa] * dn[:, aa, bq] * k[bq] / mm[:, bq]).sum())
            e_star = e_old + (vs - v) * dt
            r = c * e_star - f_sum
            v = v + np.linalg.solve(c[:, None] * dt * np.eye(2) + jac, r)
        e_star = e_old + (vs - v) * dt
        return v, e_star

    def step(self, wh: Wheel, fz: float, u_r: float, v_s, dt: float, lift: float = 0.0, front: bool = True,
             has_steering: bool = True, twist_delta: float = 0.0):
        """Retourne un dict : fx, fy, mb, mpsi, aligning, trail, saturation, limx, limy, cx, cy."""
        n, xi = self.n, self.xi
        dp = wh.dp
        mux = wh.mu * wh.mu_x_ratio * grip_factor(dp, wh.ppx3, wh.ppx4)                      # etape 1 (un seul profil)
        muy = wh.mu * grip_factor(dp, wh.ppy3, wh.ppy4)
        if not (mux > 1e-9 and muy > 1e-9):
            self.release(dt)
            return None
        rate = radial_stiffness(wh.tire_rate, dp, wh.pfz1)                    # etape 2
        rho = min(fz / rate, 0.5 * wh.radius)
        a = math.sqrt(2.0 * wh.radius * rho)
        if a <= 1e-6:
            self.release(dt)
            return None
        dx = 2.0 * a / n
        kx, ky = wh.cpx * dx, wh.cpy * dx
        cx = carcass_stiffness(wh.ccx, dp, wh.pcfx3)
        cy = carcass_stiffness(wh.ccy, dp, wh.pcfy3)
        sigma = 1.0 if u_r >= 0 else -1.0                                     # etape 3
        xi_w = 1.0 - 2.0 * lift
        h = np.clip((xi_w - sigma * xi) * n / 2.0 + 0.5, 0.0, 1.0)
        w = (1.0 - xi * xi) * h
        wsum = float(w.sum())
        if wsum <= 0.0:
            self.release(dt)
            return None
        q = fz * w / wsum
        s = u_r + sigma * DEFAULT_VN                                          # etape 4
        dxi = s * dt / a
        xd = xi + dxi
        entering = sigma * xd >= 1.0
        tau = np.where(entering, (sigma - xi) * a / s, dt)
        old = self.delta.astype(np.float64)
        pos = (xd + 1.0) * n / 2.0 - 0.5
        idx = np.arange(n, dtype=np.float64)
        if sigma > 0:
            xp, fpx, fpy = np.append(idx, n - 0.5), np.append(old[:, 0], 0.0), np.append(old[:, 1], 0.0)
        else:
            xp, fpx, fpy = np.insert(idx, 0, -0.5), np.insert(old[:, 0], 0, 0.0), np.insert(old[:, 1], 0, 0.0)
        d0 = np.stack([np.interp(pos, xp, fpx), np.interp(pos, xp, fpy)], axis=1)
        d0[entering] = 0.0
        vs = np.asarray(v_s, np.float64)                                      # etape 5
        u_t, g0, _ = self._elements(d0, tau, None, None, kx, ky, mux, muy, q, vs, wh)
        valid_a = (q > 0) & (u_t > 0)
        cls = valid_a & (u_t > g0)                            # classe fixee une fois par pas, jamais recalculee
        adh = valid_a & ~cls                              # elements sans charge ou sans deflexion : delta = 0, hors A et B
        k = np.array([kx, ky])
        c = np.array([cx, cy])
        e_old = self.e.astype(np.float64)
        if SOLVER == "picard":
            a_sum = (k[None, :] * d0 * adh[:, None]).sum(axis=0)
            b_sum = (k[None, :] * tau[:, None] * adh[:, None]).sum(axis=0)
            vsb = vs.copy()
            for _ in range(FIXED_POINT_ITERATIONS):               # dix iterations de point fixe sur v_sb (contrat-brosse, etape 5)
                dt_ = d0 + tau[:, None] * vsb[None, :]
                with np.errstate(divide="ignore", invalid="ignore"):
                    un = np.hypot(kx * dt_[:, 0] / (mux * q), ky * dt_[:, 1] / (muy * q))
                    d_sl = dt_ * np.minimum(1.0, g0 / un)[:, None]
                s_sum = (k[None, :] * np.where(cls[:, None], d_sl, 0.0)).sum(axis=0)
                e_star = (a_sum + s_sum + b_sum * (vs + e_old / dt)) / (c + b_sum / dt)
                vsb = vs - (e_star - e_old) / dt
        else:
            vsb, e_star = self._newton(d0, tau, cls, g0, kx, ky, mux, muy, q, vs, e_old, c, dt, q > 0)
        delta, bit, f = self._elements(d0, tau, cls, g0, kx, ky, mux, muy, q, vsb, wh)   # etape 6 : classe de l'etape 5
        fx_sum, fy_sum = float(f[:, 0].sum()), float(f[:, 1].sum())            # etape 7
        x = xi * a
        y = e_star[1] + delta[:, 1]
        mb = float((x * f[:, 1] - y * f[:, 0]).sum())
        self.e = np.array([fx_sum / cx, fy_sum / cy], F32)
        self.delta = delta.astype(F32)
        self.mask = bit.copy()
        limx, limy = mux * fz, muy * fz                                        # etape 8
        usage = math.hypot(fx_sum / max(limx, 1.0), fy_sum / max(limy, 1.0))
        fx, fy = (fx_sum / usage, fy_sum / usage) if usage > 1.0 else (fx_sum, fy_sum)
        mpsi = 0.0                                                             # etape 9
        if front and has_steering:
            cyy = 2.0 * wh.cpy * a * a
            psi = float(self.psi)
            mpsi, psi = torsion_step(psi, -twist_delta / dt, abs(u_r), cyy / cy, wh.k_psi, fz, min(mux, muy), a, DEFAULT_VN, dt)
            self.psi = F32(psi)
        else:
            self.psi = F32(0)
        sat = float((q * bit).sum() / fz)                                      # etape 10
        return dict(fx=fx, fy=fy, mb=mb, mpsi=mpsi, aligning=mb + mpsi, trail=(-mb / fy if abs(fy) >= 1.0 else 0.0),
                    saturation=sat, limx=limx, limy=limy, cx=cx, cy=cy, a=a)


def torsion_step(psi, omega, rolling, relax, k, fz, mu, radius, vn, dt):
    kpsi = k * relax / (rolling + vn)
    tau = kpsi / k
    steady = kpsi * omega / k
    old = psi
    psi = steady + (psi - steady) * math.exp(-dt / tau)
    limit = 2.0 / 3.0 * mu * fz * radius
    max_psi = limit / k
    psi = min(max(psi, -max_psi), max_psi)
    return min(max(k * psi + 0.0 * (psi - old) / dt, -limit), limit), psi


# ----------------------------------------------------------------------------- modele actuel (recopie : TangentDynamics.Step + TrailShape)
class OldModel:
    def __init__(self):
        self.ex = self.ey = 0.0

    def step(self, wh: Wheel, fz, u_r, v_s, dt, decay=2.0, sliding_trail=-0.12):
        mux = muy = wh.mu
        rho = min(fz / wh.tire_rate, 0.5 * wh.radius)
        a = math.sqrt(2.0 * wh.radius * rho)
        cxs, cys = 2 * wh.cpx * a * a, 2 * wh.cpy * a * a
        roll = abs(u_r)
        vn = DEFAULT_VN

        def relax(e, vs, cs, cc):
            kv = cs / (roll + vn)
            tau = kv / cc
            ss = kv * vs / cc
            return ss + (e - ss) * math.exp(-dt / tau)
        self.ex = relax(self.ex, v_s[0], cxs, wh.ccx)
        self.ey = relax(self.ey, v_s[1], cys, wh.ccy)
        nx, ny = wh.ccx * self.ex / (3 * mux * fz), wh.ccy * self.ey / (3 * muy * fz)
        u = math.hypot(nx, ny)
        sat = min(u, 1.0)
        if u <= 0:
            return dict(fx=0.0, fy=0.0, mz=0.0, sat=0.0)
        if u < 1.0:
            gg = u * (3 + u * (u - 3)) / u
            fx, fy = mux * fz * gg * nx, muy * fz * gg * ny
        else:
            self.ex /= u
            self.ey /= u
            along = nx * nx / (u * u)
            kin = wh.kappa_y + (wh.kappa_x - wh.kappa_y) * along
            kin += (1 - kin) * math.exp(-math.hypot(*v_s) * (1 - 1 / u) / wh.v_ref)
            fx, fy = mux * fz * kin / u * nx, muy * fz * kin / u * ny
        usage = math.hypot(fx / max(mux * fz, 1), fy / max(muy * fz, 1))
        if usage > 1:
            fx, fy = fx / usage, fy / usage
        shaped = min(max(sat, 0.0), 1.0) ** decay
        adh = 1 - shaped
        trail_shape = 3 * adh ** 3 / (3 - 3 * shaped + shaped * shaped) + sliding_trail * (sat * sat * (3 - 2 * sat))
        trail = a / 3.0 * trail_shape
        return dict(fx=fx, fy=fy, mz=-trail * fy, sat=sat)


# ----------------------------------------------------------------------------- balayage et indicateurs
def run_constant(model_factory, wh, fz, u_r, v_s, dt, steps, record_from=0, **kw):
    m = model_factory()
    rec = []
    out = None
    for i in range(steps):
        out = m.step(wh, fz, u_r, v_s, dt, **kw)
        if i >= record_from:
            rec.append(out)
    return out, rec


def steady_point(wh, n, alpha_deg, speed=17.0, dt=1e-3, steps=300, old=False):
    vs = (0.0, speed * math.tan(math.radians(alpha_deg)))
    if old:
        out, _ = run_constant(OldModel, wh, wh.outer_load, speed, vs, dt, steps)
        return out["fy"], out["mz"]
    out, _ = run_constant(lambda: DiscreteBrush(n), wh, wh.outer_load, speed, vs, dt, steps)
    return out["fy"], out["aligning"]


def _indicators(al, fy, mz, mz_signed_peak=None):
    """MzRatio et R98 d'une courbe (alpha, F_y, M_b aligneur) : alpha au pic de M_b / alpha a 98 % de F_y max, avec raffinement
    parabolique du pic et franchissement lineaire de 98 %."""
    fymax = float(fy.max())
    i_fy = int(fy.argmax())
    ip = int(mz.argmax())
    if 0 < ip < len(al) - 1:
        y0, y1, y2 = mz[ip - 1], mz[ip], mz[ip + 1]
        den = y0 - 2 * y1 + y2
        off = 0.5 * (y0 - y2) / den if den != 0 else 0.0
        a_mz = float(al[ip] + off * (al[ip + 1] - al[ip]))
    else:
        a_mz = float(al[ip])
    ic = int(np.argmax(fy >= 0.98 * fymax))
    if ic > 0:
        t = (0.98 * fymax - fy[ic - 1]) / (fy[ic] - fy[ic - 1])
        a98 = float(al[ic - 1] + t * (al[ic] - al[ic - 1]))
        mz98 = float(mz[ic - 1] + t * (mz[ic] - mz[ic - 1]))
    else:
        a98, mz98 = float(al[ic]), float(mz[ic])
    return dict(alpha=al, fy=fy, mz=mz, fymax=fymax, alpha_fy=float(al[i_fy]), alpha_mz=a_mz, mzmax=float(mz.max()),
                a98=a98, mz_ratio=a_mz / a98, r98=mz98 / float(mz.max()) * 100.0)


def sweep(wh, n, old=False, max_deg=15.0, speed=17.0, dt=1e-3, **kw):
    """Balayage stationnaire de alpha. Brosse : CONTINUATION (l'etat est conserve d'un alpha au suivant, pas de 0,05 deg, 60 pas par
    alpha) : un demarrage a froid a grand glissement (v_s de 3 m/s sur une roue au repos) tombe, avec le contrat tel qu'ecrit, dans un
    regime parasite (voir l'en-tete des mesures). Modele actuel : demarrage a froid, comme le banc."""
    if old:
        pts = {}
        for a in np.arange(0.0, max_deg + 1e-9, 0.25):
            pts[float(a)] = steady_point(wh, n, float(a), old=True, speed=speed, dt=dt)
        al = np.array(sorted(pts))
        return _indicators(al, np.array([abs(pts[a][0]) for a in al]), np.array([abs(pts[a][1]) for a in al]))
    m = DiscreteBrush(n)
    al = np.arange(0.0, max_deg + 1e-9, 0.05)
    fy = np.zeros(len(al))
    mz = np.zeros(len(al))
    for i, a in enumerate(al):
        vs = (0.0, speed * math.tan(math.radians(float(a))))
        for _ in range(240 if i == 0 else 60):
            o = m.step(wh, wh.outer_load, speed, vs, dt)
        fy[i], mz[i] = o["fy"], -o["mb"]
    return _indicators(al, fy, mz)


# ----------------------------------------------------------------------------- mesures
def ripple(wh, n, speed, dt=1e-3, alpha_deg=None, settle=1.0, measure=1.0, frac=0.9):
    vs = (0.0, speed * math.tan(math.radians(alpha_deg)))
    m = DiscreteBrush(n)
    ns, nm = int(round(settle / dt)), int(round(measure / dt))
    for _ in range(ns):
        m.step(wh, wh.outer_load, speed, vs, dt)
    vals = np.array([m.step(wh, wh.outer_load, speed, vs, dt)["mb"] for _ in range(nm)])
    return float(vals.std() / abs(vals.mean())) if abs(vals.mean()) > 0 else float("nan")


def cadence_rows(wh, n, alpha_deg, speed=17.0, rates=(400, 1000, 2000, 4000), settle=0.5, measure=0.5):
    res = {}
    vs = (0.0, speed * math.tan(math.radians(alpha_deg)))
    for hz in rates:
        dt = 1.0 / hz
        m = DiscreteBrush(n)
        for _ in range(int(round(settle / dt))):
            m.step(wh, wh.outer_load, speed, vs, dt)
        rec = [m.step(wh, wh.outer_load, speed, vs, dt) for _ in range(int(round(measure / dt)))]
        res[hz] = (float(np.mean([r["fy"] for r in rec])), float(np.mean([r["mb"] for r in rec])))
    return res


def finiteness(wh, n):
    bad, worst, cases = 0, 0.0, 0
    for speed in (0.0, 0.5, 5.0, 90.0):
        for fz in (0.0, 100.0, 1000.0, 4000.0, 8000.0):
            for dt in (1e-3, 2.5e-3):
                for ad in (0.0, 5.0, 30.0, 90.0):
                    for lam in (-1.0, 0.0, 0.2):
                        vref = max(speed, 1.0)
                        vs = (lam * vref, vref * math.sin(math.radians(ad)))
                        m = DiscreteBrush(n)
                        for _ in range(200):
                            o = m.step(wh, fz, speed, vs, dt)
                        cases += 1
                        if o is None:
                            continue
                        vals = [o["fx"], o["fy"], o["mb"], o["aligning"], o["saturation"]]
                        if not all(math.isfinite(v) for v in vals) or abs(o["fx"]) > o["limx"] * (1 + 1e-4) + 1e-9 \
                                or abs(o["fy"]) > o["limy"] * (1 + 1e-4) + 1e-9:
                            bad += 1
                        worst = max(worst, math.hypot(o["fx"] / max(o["limx"], 1), o["fy"] / max(o["limy"], 1)))
    return cases, bad, worst


def alternation(x: np.ndarray) -> float:
    """Amplitude d'une alternance d'un pas a l'autre : ecart maximal d'un echantillon a la moyenne de ses deux voisins (nul sur une rampe)."""
    return float(np.abs(x[1:-1] - 0.5 * (x[:-2] + x[2:])).max())


def cmd_parasite():
    """Regime parasite de l'ancienne etape 5 (point fixe a dix iterations) : alternance de F_x et M_b a chaque pas au-dela du pic des que
    v_sx != 0. Roue avant de la 992 GT3 R (mu_y 2,2, mu_x 1,85, kappa 0,8, v_ref 5 m/s), 1 kHz, 17 m/s, v_sx = 1 % de v_sy (le jeu donne
    0,016 m/s pour 1,6 m/s). Balayage continu en alpha (0,05 deg tous les 20 pas) et departs a froid. Alternance = max |x_k - (x_k-1 + x_k+1)/2| sur les derniers pas."""
    global SOLVER
    base = load_car(CARS[0])
    w = replace(base, mu=2.2, mu_x_ratio=1.85 / 2.2, kappa_x=0.8, kappa_y=0.8, v_ref=5.0)
    fz, speed, dt = w.outer_load, 17.0, 1e-3
    print(f"roue : {w.name}, F_z = {fz:.1f} N, N = 32")
    for solver in ("picard", "newton"):
        SOLVER = solver
        m = DiscreteBrush(32)
        worst_fx = worst_mz = 0.0
        first = None
        for a in np.arange(3.0, 12.0 + 1e-9, 0.05):
            vsy = speed * math.tan(math.radians(float(a)))
            rec = [m.step(w, fz, speed, (0.01 * vsy, vsy), dt) for _ in range(20)]
            fx = alternation(np.array([r["fx"] for r in rec[-10:]]))
            mz = alternation(np.array([r["mb"] for r in rec[-10:]]))
            if fx > 5.0 and first is None:
                first = float(a)
            worst_fx, worst_mz = max(worst_fx, fx), max(worst_mz, mz)
        print(f"{solver:6s} balayage 3 a 12 deg : alternance max F_x {worst_fx:9.3f} N, M_b {worst_mz:8.3f} N.m, premier angle > 5 N : "
              f"{'aucun' if first is None else f'{first:.2f} deg'}")
        for a in (6.0, 8.0, 10.0, 12.0, 20.0):
            m = DiscreteBrush(32)
            vsy = speed * math.tan(math.radians(a))
            rec = [m.step(w, fz, speed, (0.01 * vsy, vsy), dt) for _ in range(600)]
            fx = np.array([r["fx"] for r in rec[-50:]])
            mz = np.array([r["mb"] for r in rec[-50:]])
            fy = np.array([r["fy"] for r in rec[-50:]])
            print(f"{solver:6s} depart a froid {a:4.1f} deg : F_y {fy.mean():7.1f} N, alternance F_x {alternation(fx):9.3f} N, M_b {alternation(mz):8.3f} N.m")
    SOLVER = "newton"


def cmd_cadences(whs, sw20=None):
    """Mesure 4 : ecart relatif stationnaire de F_y et M_b entre 400, 1 000, 2 000 et 4 000 Hz (N = 20), moyenne sur 0,5 s apres 0,5 s.
    M_b se normalise par max(|moyenne|, 5 % du M_b max du balayage) : au-dela du pic tous les elements glissent, la chasse tombe a
    zero et un ecart relatif a la moyenne n'aurait pas de sens."""
    worst_adh = worst_sl = 0.0
    for c, w in whs.items():
        sw = sw20[c] if sw20 else sweep(w, 20)
        ap, mzmax = sw["alpha_fy"], sw["mzmax"]
        for label, k in (("adherence 0,3 alpha_pic", 0.3), ("pic", 1.0), ("1,1 alpha_pic", 1.1), ("1,25 alpha_pic", 1.25),
                         ("1,5 alpha_pic", 1.5)):
            r = cadence_rows(w, 20, k * ap)
            fy = np.array([v[0] for v in r.values()])
            mb = np.array([-v[1] for v in r.values()])
            dfy = (fy.max() - fy.min()) / abs(fy.mean())
            dmb = (mb.max() - mb.min()) / max(abs(mb.mean()), 0.05 * mzmax)
            print(f"{c} {label} ({k * ap:.2f} deg) : dFy={dfy:.3e} dMb={dmb:.3e} Mb(400..4000)=" +
                  " ".join(f"{x:.4f}" for x in mb), flush=True)
            if k <= 0.3:
                worst_adh = max(worst_adh, dfy, dmb)
            elif k >= 1.0:
                worst_sl = max(worst_sl, dfy, dmb)
    print(f"pire adherence = {worst_adh:.3e} ; pire pic et au-dela = {worst_sl:.3e}")


def cmd_mesures(quick=False):
    ns = (10, 16, 20, 24, 32)
    whs = {c: load_car(c) for c in CARS}
    print("== Parametres (charge statique avant, roue exterieure = 1,4x)")
    for c, w in whs.items():
        rho = w.outer_load / w.tire_rate
        print(f"{c}: r={w.radius} k_z={w.tire_rate:.0f} cpx={w.cpx:.3g} cpy={w.cpy:.3g} ccy={w.ccy:.0f} "
              f"Fz_stat={w.static_front_load:.1f} Fz_ext={w.outer_load:.1f} a={math.sqrt(2*w.radius*rho):.5f}")
    print("\n== 1. Balayage stationnaire (17 m/s, roue exterieure)")
    sw: dict[tuple[str, int], dict] = {}
    for c, w in whs.items():
        o = sweep(w, 0, old=True)
        print(f"{c} ACTUEL : Fy_max={o['fymax']:.1f} N alpha_Fy={o['alpha_fy']:.2f} alpha_Mz={o['alpha_mz']:.2f} "
              f"MzRatio={o['mz_ratio']:.4f} R98={o['r98']:.2f}%")
        for n in ns[:: (2 if quick else 1)] if quick else ns:
            r = sw[(c, n)] = sweep(w, n)
            print(f"{c} N={n:2d}    : Fy_max={r['fymax']:.1f} N alpha_Fy={r['alpha_fy']:.2f} alpha_Mz={r['alpha_mz']:.2f} "
                  f"Mz_max={r['mzmax']:.2f} alpha98={r['a98']:.3f} MzRatio={r['mz_ratio']:.4f} R98={r['r98']:.2f}%", flush=True)
    print("\n== 2. Convergence en N")
    avail = sorted({n for _, n in sw})
    for n in avail:
        diffs = {c: abs(sw[(c, n)]["mz_ratio"] - sw[(c, 32)]["mz_ratio"]) for c in CARS}
        print(f"N={n:2d} ecart a N=32 : " + ", ".join(f"{d:.4f}" for d in diffs.values()))
    def smallest(tol):
        for n in avail:
            if all(abs(sw[(c, m)]["mz_ratio"] - sw[(c, 32)]["mz_ratio"]) <= tol for c in CARS for m in avail if m >= n):
                return n
    print(f"ElementCount (0,01) = {smallest(0.01)} ; OpponentElementCount (0,03) = {smallest(0.03)}")
    band = {(c, n): sw[(c, n)]["mz_ratio"] for c in CARS for n in avail}
    print("MzRatio hors 0,35-0,55 :", [k for k, v in band.items() if not 0.35 <= v <= 0.55] or "aucun")
    print("\n== 3. Ondulation std(M_b)/moyenne a 0,9 alpha_pic (alpha_pic = angle de F_y max), 1 000 Hz")
    for c, w in whs.items():
        ap = sw[(c, 20)]["alpha_fy"] if (c, 20) in sw else sweep(w, 20)["alpha_fy"]
        row50 = {n: ripple(w, n, 50.0, alpha_deg=0.9 * ap) for n in ns}
        rowv = {v: ripple(w, 20, v, alpha_deg=0.9 * ap) for v in (5.0, 20.0, 50.0, 90.0)}
        print(f"{c} (alpha={0.9*ap:.2f} deg) 50 m/s : " + ", ".join(f"N={n}:{x:.3e}" for n, x in row50.items()))
        print(f"{'':{len(c)}}  N=20 vitesses : " + ", ".join(f"{v:g} m/s:{x:.3e}" for v, x in rowv.items()), flush=True)
    print("\n== 4. Cadences")
    cmd_cadences(whs, {c: sw.get((c, 20)) or sweep(w, 20) for c, w in whs.items()})
    print("\n== 5. Finitude (N=20, 4 vitesses x 5 charges x 2 pas x 4 alpha x 3 glissements, 200 pas)")
    for c, w in whs.items():
        cases, bad, worst = finiteness(w, 20)
        print(f"{c} : {cases} combinaisons, {bad} hors borne, max |F|/(mu Fz) = {worst:.6f}", flush=True)


def cmd_proprietes():
    w = load_car(CARS[0], mu=1.6)
    for n in (10, 20, 32):
        for carcass in (1.0, 0.4):
            ww = replace(w, ccx=w.ccx * carcass, ccy=w.ccy * carcass)
            u_r = 17.0
            s = u_r + DEFAULT_VN
            vs = (0.0, 1e-4 * s)
            m = DiscreteBrush(n)
            for _ in range(2000):
                o = m.step(ww, 4000.0, u_r, vs, 1e-3)
            a = o["a"]
            f_th = 2 * ww.cpy * a * a * vs[1] / s
            t_th = a / 3 * (1 - 1 / n ** 2)
            print(f"N={n} carcasse x{carcass}: Fy/th-1={o['fy']/f_th-1:.2e} chasse/th-1={(-o['mb']/o['fy'])/t_th-1:.2e} glissant={o['saturation']}")
    o = None
    m = DiscreteBrush(20)
    for _ in range(500):
        o = m.step(w, 4000.0, -17.0, (0.0, -0.3), 1e-3)
    m2 = DiscreteBrush(20)
    for _ in range(500):
        o2 = m2.step(w, 4000.0, 17.0, (0.0, 0.3), 1e-3)
    print("marche arriere : mb", o["mb"], "avant", o2["mb"], "fy", o["fy"], o2["fy"])


# ----------------------------------------------------------------------------- cout
# Decompte a la main des operations flottantes par element et par pas, d'apres les etapes du contrat (la racine et la division comptent
# pour 1 operation ; ns/op : ordre de grandeur d'un code C# scalaire, sans SIMD, pour un pas d'une roue).
OPS_PER_ELEMENT = {
    "etape 3 (poids h, w, q)": 12,
    "etape 4 (advection : xd, tau, interpolation x2, masque)": 22,
    "etape 5 (essai + 6 iterations de Newton : delta, n, u, facteur, sommes F et jacobien, solution 2x2)": 310,
    "etape 6 (delta, n, u, kappa, classe, delta final, f)": 30,
    "etape 7 (F, M_b, ecriture float)": 12,
}
OPS_PER_STEP = 90   # etapes 1, 2, 8, 9, 10 + exp(-|v_sb|/v_ref) x2 + racine de l'empreinte : constant par roue


def cmd_cout():
    per = sum(OPS_PER_ELEMENT.values())
    print("== 6. Cout : operations flottantes par element et par pas")
    for k, v in OPS_PER_ELEMENT.items():
        print(f"  {k} : {v}")
    print(f"  total par element : {per} ; constant par roue : {OPS_PER_STEP}")
    for ns_op in (0.5, 1.0):
        for n in (10, 20, 24, 32):
            us = (per * n + OPS_PER_STEP) * ns_op / 1000.0
            print(f"  N={n:2d} a {ns_op} ns/op : {us:.2f} us par roue et par pas ; 4 roues : {4 * us:.2f} us")
    print("  grille de 32 voitures, N=OpponentElementCount a 1 ns/op : " + ", ".join(
        f"N={n}: {32 * 4 * (per * n + OPS_PER_STEP) / 1000.0:.0f} us par lot" for n in (10, 16, 20)))


# ----------------------------------------------------------------------------- cas de reference
def reference_cases(base: Wheel, n_main: int, n_opp: int):
    fz = base.outer_load
    ap = None
    return fz


def cmd_cas(n_main: int, n_opp: int, alpha_peak: float):
    wh = load_car(CARS[0])
    pw = replace(wh, bar=1.45, pfz1=0.7, pcfx3=0.5, pcfy3=0.5)
    fz = wh.outer_load
    s = 17.0 + DEFAULT_VN
    tan = lambda d: 17.0 * math.tan(math.radians(d))
    cases = [
        ("adhérence", wh, n_main, 17.0, (0.0, 1e-4 * s), 0.0, 1e-3, 400),
        ("pic", wh, n_main, 17.0, (0.0, tan(alpha_peak)), 0.0, 1e-3, 400),
        ("glissement", wh, n_main, 17.0, (0.0, tan(12.0)), 0.0, 1e-3, 400),
        ("freinage combiné", wh, n_main, 17.0, (-2.5, tan(4.0)), 0.0, 1e-3, 400),
        ("marche arrière", wh, n_main, -10.0, (0.0, 1.0), 0.0, 1e-3, 400),
        ("0,5 m/s", wh, n_main, 0.5, (0.0, 0.05), 0.0, 1e-3, 400),
        ("levée d'eau 0,5", wh, n_main, 17.0, (0.0, tan(4.0)), 0.5, 1e-3, 400),
        ("pression 1,45 bar", pw, n_main, 17.0, (0.0, tan(4.0)), 0.0, 1e-3, 400),
        ("adversaire, 2 kHz", wh, n_opp, 30.0, (0.0, 30.0 * math.tan(math.radians(3.0))), 0.0, 5e-4, 800),
        ("glissement, 400 Hz", wh, n_main, 17.0, (0.0, tan(12.0)), 0.0, 2.5e-3, 100),
    ]
    print(f"Roue commune : {wh.name}, r = {wh.radius}, F_z = {fz:.9g} N, k_z nominal = {wh.tire_rate:.9g}, c_px = {wh.cpx:.9g}, "
          f"c_py = {wh.cpy:.9g}, c_x = {wh.ccx:.9g}, c_y = {wh.ccy:.9g}, k_psi = {wh.k_psi:.9g}, mu = {MU}, kappa = {KAPPA}, v_ref = {V_REF}")
    print("| Cas | N | u_r | v_sx | v_sy | lift | dt | pas | pression | F_x | F_y | M_b | Saturation |")
    print("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    for name, w, n, u_r, vs, lift, dt, steps in cases:
        m = DiscreteBrush(n)
        for _ in range(steps):
            o = m.step(w, fz, u_r, vs, dt, lift=lift)
        press = "nominale" if w.bar is None else f"{w.bar} bar (p_fz1 0,7, p_cfx3 = p_cfy3 0,5)"
        print(f"| {name} | {n} | {u_r:.9g} | {vs[0]:.9g} | {vs[1]:.9g} | {lift:g} | {dt:g} | {steps} | {press} | "
              f"{o['fx']:.9g} | {o['fy']:.9g} | {o['mb']:.9g} | {o['saturation']:.9g} |")


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "mesures"
    if cmd == "mesures":
        cmd_mesures("--rapide" in sys.argv)
    elif cmd == "cadences":
        cmd_cadences({c: load_car(c) for c in CARS})
    elif cmd == "parasite":
        cmd_parasite()
    elif cmd == "cout":
        cmd_cout()
    elif cmd == "proprietes":
        cmd_proprietes()
    elif cmd == "cas":
        cmd_cas(int(sys.argv[2]), int(sys.argv[3]), float(sys.argv[4]))
    else:
        print(__doc__)
