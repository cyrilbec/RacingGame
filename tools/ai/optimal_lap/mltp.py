"""Probleme de temps minimal (contrat-modele.md) : collocation de Legendre de degre 3 sur les noeuds de
track.json, boucle periodique, IPOPT. Sortie : trajectory.json (contrat-trajectoire.md).

Variables mises a l'echelle (v/50, n/5, efforts/(m g), braquage/0,1 rad). Les memes fonctions de `model.py`
que `validate` donnent les charges et les forces des pneus. Depart : ligne d'axe, profil quasi-statique de
`validate.Envelope`. Si IPOPT echoue : continuation (plat, sans transfert lateral, puis modele complet).
"""
from __future__ import annotations

import json
import math
import os
import time
from pathlib import Path

os.environ.setdefault("OMP_NUM_THREADS", "1")  # mumps sequentiel : resultat identique d'une execution a l'autre

import casadi as ca
import numpy as np

import model as M

SCALE_V, SCALE_N, SCALE_DELTA = 50.0, 5.0, 0.1
REG_WEIGHT = 1e-3
SMOOTH_N = 40.0  # lissage des max/min des charges (N)
DEGREE = 3
SOLVER_REVISION = 1
THREADS = int(os.environ.get("MLTP_THREADS", min(8, os.cpu_count() or 1)))
_MAP = ("thread", THREADS) if THREADS > 1 else ()
OK_STATUSES = ("Solve_Succeeded", "Solved_To_Acceptable_Level")


# --------------------------------------------------------------------------- collocation

def _collocation():
    tau = [0.0] + [float(t) for t in ca.collocation_points(DEGREE, "legendre")]
    c = np.zeros((DEGREE + 1, DEGREE + 1))
    d = np.zeros(DEGREE + 1)
    w = np.zeros(DEGREE + 1)
    for j in range(DEGREE + 1):
        p = np.poly1d([1.0])
        for r in range(DEGREE + 1):
            if r != j:
                p = p * np.poly1d([1.0, -tau[r]]) / (tau[j] - tau[r])
        d[j] = p(1.0)
        dp = np.polyder(p)
        for r in range(DEGREE + 1):
            c[j, r] = dp(tau[r])
        w[j] = np.polyint(p)(1.0)
    return tau, c, d, w


# --------------------------------------------------------------------------- dynamique

class Dynamics:
    """Equations d'un point (etats mis a l'echelle) ; fonctions SX (hors interpolation des enveloppes)."""

    def __init__(self, mdl, veh, use3d=True, transfer=True):
        self.m = mdl
        self.geo = mdl["geometry"]
        self.aero = mdl["aero"]
        self.loads = mdl.get("loads")
        self.tires = mdl["tires"]
        self.use3d = use3d
        self.transfer = transfer
        g = self.geo
        self.mass = g["massKg"]
        self.mg = self.mass * M.G
        self.track = 0.5 * (g["frontTrackMeters"] + g["rearTrackMeters"])
        self.a = (1.0 - g["frontWeightFraction"]) * g["wheelbaseMeters"]  # CG -> essieu avant
        self.b = g["frontWeightFraction"] * g["wheelbaseMeters"]
        self.iz = g.get("yawInertiaKgM2") or veh["yawInertiaKgM2"]
        self.max_steer = g.get("maxSteerWheelRad", veh["maxSteerWheelRad"]) / g.get("steeringRatio", veh["steeringRatio"])
        self.bias = g["brakeBiasFront"]
        self.point = self._build_point()

    def _build_point(self):
        g, geo = self.geo, self.geo
        xs, us = ca.SX.sym("xs", 5), ca.SX.sym("us", 4)
        gs, kap, slope, bank = (ca.SX.sym(n) for n in ("gs", "kap", "slope", "bank"))
        mass, mg, a, b = self.mass, self.mg, self.a, self.b
        lo = self.loads or {}
        v, beta, r, n, xi = SCALE_V * xs[0], xs[1], xs[2], SCALE_N * xs[3], xs[4]
        delta, fd, fb, zeta = SCALE_DELTA * us[0], mg * us[1], mg * us[2], us[3]
        gam = mg * gs if self.transfer else ca.SX(0.0)
        inputs = [xs, us, gs, kap, slope, bank]
        if not self.use3d:
            slope, bank = 0.0 * slope, 0.0 * bank
        u = v * ca.cos(beta)
        w = v * ca.sin(beta)
        alpha_f = delta - ca.atan((w + a * r) / u)
        alpha_r = -ca.atan((w - b * r) / u)
        drag = M.downforce(v, self.aero)[2]
        ax = (fd + fb - drag) / mass
        fz = M.wheel_loads(v, ax, gam, slope, bank, geo, self.aero, self.loads, SMOOTH_N)
        fyw = [M.tire_fy(alpha_f, fz[0], self.tires["front"]), M.tire_fy(alpha_f, fz[1], self.tires["front"]),
               M.tire_fy(alpha_r, fz[2], self.tires["rear"]), M.tire_fy(alpha_r, fz[3], self.tires["rear"])]
        fxf, fxr = zeta * fb, fd + (1.0 - zeta) * fb
        eps = 1.0
        fxw = [fxf * fz[0] / (fz[0] + fz[1] + eps), fxf * fz[1] / (fz[0] + fz[1] + eps),
               fxr * fz[2] / (fz[2] + fz[3] + eps), fxr * fz[3] / (fz[2] + fz[3] + eps)]
        cd, sd = ca.cos(delta), ca.sin(delta)
        fy_front, fy_rear = fyw[0] + fyw[1], fyw[2] + fyw[3]
        fx_front = fxw[0] + fxw[1]
        fx_rear = fxw[2] + fxw[3]
        fy_tire = fy_front * cd + fx_front * sd + fy_rear          # repere vehicule, pneus seuls
        fxb = fx_front * cd - fy_front * sd + fx_rear - drag - mass * M.G * ca.sin(slope)
        fyb = fy_tire - mass * M.G * ca.cos(slope) * ca.sin(bank)
        ay_eq = fy_tire / mass
        # moment de lacet : forces des pneus, differences gauche/droite de Fx, couple d'auto-alignement identifie
        mz = (a * (fy_front * cd + fx_front * sd) - b * fy_rear
              + 0.5 * geo["frontTrackMeters"] * (fxw[1] - fxw[0]) * cd
              + 0.5 * geo["rearTrackMeters"] * (fxw[3] - fxw[2]))
        if lo:
            wb = geo["wheelbaseMeters"]
            mz = mz - mass * wb * (lo.get("yawBalanceOffset", 0.0) * ay_eq
                                    + lo.get("yawBalanceSteer", 0.0) * ay_eq * ca.sqrt(ay_eq ** 2 + 1e-3) * wb / (v * v))
        vdot = (fxb * ca.cos(beta) + fyb * ca.sin(beta)) / mass
        bdot = (fyb * ca.cos(beta) - fxb * ca.sin(beta)) / (mass * v) - r
        rdot = mz / self.iz
        one_nk = 1.0 - n * kap
        dt_ds = one_nk / (v * ca.cos(xi + beta))
        dx = ca.vertcat(vdot * dt_ds / SCALE_V, bdot * dt_ds, rdot * dt_ds,
                        one_nk * ca.tan(xi + beta) / SCALE_N, r * dt_ds - kap)
        alg = gs - (2.0 * geo["cogHeightMeters"] / self.track) * fy_tire / mg if self.transfer else gs
        ell = []
        for i, axle in enumerate(("front", "front", "rear", "rear")):
            t = self.tires[axle]
            mux = M.mu_of_load(fz[i], t["longitudinal"], t["fz0WheelN"])
            muy = M.mu_of_load(fz[i], t["lateral"], t["fz0WheelN"])
            ell.append((fxw[i] ** 2 / mux ** 2 + fyw[i] ** 2 / muy ** 2 - fz[i] ** 2) / (0.25 * mg) ** 2)
        return ca.Function("point", inputs,
                           [dx, alg, ca.vertcat(*ell), dt_ds, ax, ay_eq],
                           ["xs", "us", "gs", "kap", "slope", "bank"], ["dx", "alg", "ell", "dt_ds", "ax", "ay"])


# --------------------------------------------------------------------------- probleme

class Problem:
    def __init__(self, track, mdl, veh, use3d=True, transfer=True):
        self.track, self.mdl, self.veh = track, mdl, veh
        self.dyn = Dynamics(mdl, veh, use3d, transfer)
        nodes = track["nodes"]
        self.n = len(nodes)
        s = np.array([q["s"] for q in nodes])
        total = s[-1] + track.get("spacingMeters", float(np.mean(np.diff(s))))
        self.s = s
        self.h = np.diff(np.append(s, total))
        self.total = total
        self.road = {k: np.array([q[k] for q in nodes]) for k in ("curvature", "slope", "bank", "left", "right")}
        self.tau, self.cmat, self.dvec, self.wq = _collocation()
        self.interval = self._interval_function()

    def _interval_function(self):
        d = self.dyn
        tau, cm, dv, wq = self.tau, self.cmat, self.dvec, self.wq
        x0, xcv, x1 = ca.SX.sym("x0", 5), ca.SX.sym("xc", 5 * DEGREE), ca.SX.sym("x1", 5)
        xc = ca.reshape(xcv, 5, DEGREE)
        u0, u1 = ca.SX.sym("u0", 4), ca.SX.sym("u1", 4)
        gc = ca.SX.sym("gc", DEGREE)
        road = ca.SX.sym("road", 6)  # kap0 kap1 slope0 slope1 bank0 bank1
        bounds = ca.SX.sym("bounds", 4)  # right0, right1, left0, left1
        h = ca.SX.sym("h")
        xr = [x0] + [xc[:, j] for j in range(DEGREE)]
        eq, ineq, cost = [], [], 0.0
        for j in range(DEGREE):
            t = tau[j + 1]
            lerp = lambda a, b: a + t * (b - a)
            us = u0 + t * (u1 - u0)
            kap = lerp(road[0], road[1])
            dx, alg, ell, dt_ds, _, _ = d.point(xc[:, j], us, gc[j], kap, lerp(road[2], road[3]), lerp(road[4], road[5]))
            xdot = sum(cm[r, j + 1] * xr[r] for r in range(DEGREE + 1))
            eq.append(h * dx - xdot)
            eq.append(alg)
            ineq.append(ell)
            n_j = SCALE_N * xc[3, j]
            ineq.append(ca.vertcat((n_j - lerp(bounds[2], bounds[3])) / SCALE_N, (lerp(bounds[0], bounds[1]) - n_j) / SCALE_N))
            cost += wq[j + 1] * h * dt_ds
        xend = sum(dv[r] * xr[r] for r in range(DEGREE + 1))
        eq.append(x1 - xend)
        # regularisation (contrat) : (delta')^2 + ((Fd+Fb)'/(m g))^2, en unites physiques
        ddelta = SCALE_DELTA * (u1[0] - u0[0]) / h
        dforce = ((u1[1] + u1[2]) - (u0[1] + u0[2])) / h
        reg = h * (ddelta ** 2 + dforce ** 2)
        return ca.Function("interval", [x0, xcv, x1, u0, u1, gc, road, bounds, h],
                           [ca.vertcat(*eq), ca.vertcat(*ineq), cost, reg])

    # ----------------------------------------------------------------- initial guess

    def guess(self, profile=None):
        d, n = self.dyn, self.n
        kap, h = self.road["curvature"], self.h
        if profile is None:
            profile = quasi_static_profile(self.mdl, self.s, self.total, kap)
        v = profile
        beta = np.zeros(n)
        r = v * kap
        x = np.vstack([v / SCALE_V, beta, r, np.zeros(n), np.zeros(n)])
        delta = d.geo["wheelbaseMeters"] * kap
        dvds = (np.roll(v, -1) ** 2 - np.roll(v, 1) ** 2) / (h + np.roll(h, 1))
        ax = 0.5 * dvds  # dvds = d(v^2)/ds ; accel = d(v^2/2)/ds
        drag = np.array([float(M.downforce(vi, d.aero)[2]) for vi in v])
        f_net = d.mass * ax + drag
        fd = np.clip(f_net, 0.0, None)
        fb = np.clip(f_net, None, 0.0)
        u = np.vstack([delta / SCALE_DELTA, fd / d.mg, fb / d.mg, np.full(n, d.bias)])
        gam = 2.0 * d.mass * (v * v * kap) * d.geo["cogHeightMeters"] / d.track
        return x, u, gam / d.mg

    # ----------------------------------------------------------------- resolution

    def solve(self, guess=None, options=None):
        n, d = self.n, self.dyn
        x0, u0, g0 = guess if guess is not None else self.guess()
        tau = self.tau[1:]
        nxt = np.arange(n) + 1
        nxt[-1] = 0
        X = ca.MX.sym("X", 5, n)
        Xc = ca.MX.sym("Xc", 5 * DEGREE, n)
        U = ca.MX.sym("U", 4, n)
        G = ca.MX.sym("G", DEGREE, n)
        k = self.road
        road = np.vstack([k["curvature"], k["curvature"][nxt], k["slope"], k["slope"][nxt], k["bank"], k["bank"][nxt]])
        bounds = np.vstack([k["right"], k["right"][nxt], k["left"], k["left"][nxt]])
        eq, ineq, cost, reg = self.interval.map(n, *_MAP)(X, Xc, X[:, nxt.tolist()], U, U[:, nxt.tolist()], G, road, bounds, self.h)
        # enveloppes moteur et frein (interpolation : MX seulement), aux points de collocation et aux noeuds
        vc = SCALE_V * ca.horzcat(*[Xc[5 * j, :] for j in range(DEGREE)])
        uc = [U[1:3, :] + t * (U[1:3, nxt.tolist()] - U[1:3, :]) for t in tau]
        fd_c = ca.horzcat(*[u[0, :] for u in uc]) * d.mg
        fb_c = ca.horzcat(*[u[1, :] for u in uc]) * d.mg
        drive = M.max_drive_force(vc, self.mdl)
        brake = M.max_brake_force(vc, self.mdl)
        power = ca.vertcat(ca.vec((fd_c - drive) / d.mg), ca.vec((-fb_c - brake) / d.mg))
        total_time = ca.sum2(cost) / 100.0
        objective = total_time + REG_WEIGHT * ca.sum2(reg) / 100.0

        z = ca.vertcat(ca.vec(X), ca.vec(Xc), ca.vec(U), ca.vec(G))
        g = ca.vertcat(ca.vec(eq), ca.vec(ineq), power)
        n_eq, n_ineq = eq.numel(), ineq.numel()
        lbg = np.concatenate([np.zeros(n_eq), np.full(n_ineq + power.numel(), -np.inf)])
        ubg = np.concatenate([np.zeros(n_eq), np.zeros(n_ineq + power.numel())])

        lbx = np.zeros(z.numel())
        ubx = np.zeros(z.numel())
        # bornes des variables (X, Xc : v, beta, r, n, xi ; U : delta, fd, fb, zeta)
        lo_state = np.array([5.0 / SCALE_V, -0.6, -1.5, -1e3, -1.2])
        hi_state = np.array([75.0 / SCALE_V, 0.6, 1.5, 1e3, 1.2])
        nodes_lo = np.tile(lo_state[:, None], (1, n))
        nodes_hi = np.tile(hi_state[:, None], (1, n))
        nodes_lo[3, :], nodes_hi[3, :] = k["right"] / SCALE_N, k["left"] / SCALE_N
        coll_lo = np.tile(np.tile(lo_state, DEGREE)[:, None], (1, n))
        coll_hi = np.tile(np.tile(hi_state, DEGREE)[:, None], (1, n))
        steer = d.max_steer / SCALE_DELTA
        u_lo = np.tile(np.array([-steer, 0.0, -3.0, max(0.0, d.bias - 0.15)])[:, None], (1, n))
        u_hi = np.tile(np.array([steer, 3.0, 0.0, min(1.0, d.bias + 0.15)])[:, None], (1, n))
        g_lo = np.full((DEGREE, n), -10.0)
        g_hi = np.full((DEGREE, n), 10.0)
        if not d.transfer:
            g_lo[:], g_hi[:] = 0.0, 0.0
        lbx = np.concatenate([nodes_lo.ravel("F"), coll_lo.ravel("F"), u_lo.ravel("F"), g_lo.ravel("F")])
        ubx = np.concatenate([nodes_hi.ravel("F"), coll_hi.ravel("F"), u_hi.ravel("F"), g_hi.ravel("F")])

        # point de depart : etats aux points de collocation par interpolation lineaire des noeuds
        xc0 = np.zeros((5 * DEGREE, n))
        for j, t in enumerate(tau):
            xc0[5 * j:5 * j + 5, :] = x0 + t * (x0[:, nxt] - x0)
        guess_z = np.concatenate([x0.ravel("F"), xc0.ravel("F"), u0.ravel("F"), np.tile(g0, (DEGREE, 1)).ravel("F")])
        guess_z = np.clip(guess_z, lbx, ubx)

        opts = {"ipopt.tol": 1e-6, "ipopt.max_iter": 3000, "ipopt.linear_solver": "mumps",
                "ipopt.print_level": 0, "print_time": False, "ipopt.sb": "yes"}
        if options:
            opts.update(options)
        solver = ca.nlpsol("mltp", "ipopt", {"x": z, "f": objective, "g": g}, opts)
        res = solver(x0=guess_z, lbx=lbx, ubx=ubx, lbg=lbg, ubg=ubg)
        status = solver.stats()["return_status"]
        zs = np.asarray(res["x"]).ravel()
        o1 = 5 * n
        o2 = o1 + 5 * DEGREE * n
        o3 = o2 + 4 * n
        sol = {
            "X": zs[:o1].reshape((5, n), order="F"),
            "Xc": zs[o1:o2].reshape((5 * DEGREE, n), order="F"),
            "U": zs[o2:o3].reshape((4, n), order="F"),
            "G": zs[o3:].reshape((DEGREE, n), order="F"),
            "status": status,
            "iterations": solver.stats().get("iter_count"),
            "time": float(res["f"]) * 100.0,
        }
        sol["lapSeconds"] = self.lap_time(sol)
        return sol

    def lap_time(self, sol):
        """Temps de tour (s) : quadrature de Gauss sur dt/ds aux points de collocation."""
        total = 0.0
        nxt = (np.arange(self.n) + 1) % self.n
        k = self.road
        for i in range(self.n):
            for j in range(DEGREE):
                t = self.tau[j + 1]
                lerp = lambda a: a[i] + t * (a[nxt[i]] - a[i])
                u = sol["U"][:, i] + t * (sol["U"][:, nxt[i]] - sol["U"][:, i])
                out = self.dyn.point(sol["Xc"][5 * j:5 * j + 5, i], u, sol["G"][j, i],
                                     lerp(k["curvature"]), lerp(k["slope"]), lerp(k["bank"]))
                total += self.wq[j + 1] * self.h[i] * float(out[3])
        return total

    def trajectory(self, sol, vehicle_id):
        d = self.dyn
        nodes = []
        for i in range(self.n):
            x, u = sol["X"][:, i], sol["U"][:, i]
            gamma = sol["G"][0, i]  # transfert en debut d'intervalle ~ valeur au noeud
            out = d.point(x, u, gamma, self.road["curvature"][i], self.road["slope"][i], self.road["bank"][i])
            fd, fb = float(u[1] * d.mg), float(u[2] * d.mg)
            nodes.append({"s": float(self.s[i]), "n": float(SCALE_N * x[3]), "v": float(SCALE_V * x[0]),
                          "beta": float(x[1]), "r": float(x[2]), "xi": float(x[4]),
                          "delta": float(SCALE_DELTA * u[0]), "fd": fd, "fb": fb,
                          "ax": float(out[4]), "ay": float(out[5])})
        return {"schemaVersion": 1, "stageId": self.track["stageId"], "vehicleId": vehicle_id,
                "theoreticalLapSeconds": sol["lapSeconds"], "solverStatus": sol["status"], "nodes": nodes}


# --------------------------------------------------------------------------- profil quasi-statique

def quasi_static_profile(mdl, s, total, kappa):
    """Vitesse (m/s) a chaque noeud : plafond lateral puis passes avant (moteur) et arriere (frein), boucle."""
    from validate import Envelope

    env = Envelope(mdl)
    grid = np.arange(8.0, 76.0, 4.0)
    ay = np.array([env.lateral(float(v)) for v in grid])
    ax = np.array([env.accel(float(v)) for v in grid])
    br = np.array([-env.brake(float(v)) for v in grid])
    n = len(s)
    h = np.diff(np.append(s, total))
    k = np.abs(kappa) + 1e-5
    # plafond : plus grande vitesse telle que v^2 k <= ay(v)
    vgrid = np.linspace(grid[0], grid[-1], 400)
    ratio = np.interp(vgrid, grid, ay) / vgrid ** 2  # decroissante en v
    vmax = np.array([vgrid[np.searchsorted(-ratio, -ki, side="left").clip(0, len(vgrid) - 1)] for ki in k])
    vmax = np.where(k * vgrid[-1] ** 2 <= np.interp(vgrid[-1], grid, ay), vgrid[-1], vmax)
    v = vmax.copy()
    for _ in range(2):  # deux tours pour fermer la boucle
        for i in list(range(n)) * 1:
            j = (i + 1) % n
            a = np.interp(v[i], grid, ax) * math.sqrt(max(0.0, 1.0 - min(1.0, v[i] ** 2 * k[i] / np.interp(v[i], grid, ay)) ** 2))
            v[j] = min(v[j], math.sqrt(v[i] ** 2 + 2.0 * a * h[i]))
        for i in range(n - 1, -1, -1):
            j = (i - 1) % n
            a = np.interp(v[i], grid, br) * math.sqrt(max(0.0, 1.0 - min(1.0, v[i] ** 2 * k[i] / np.interp(v[i], grid, ay)) ** 2))
            v[j] = min(v[j], math.sqrt(v[i] ** 2 + 2.0 * a * h[j]))
    return np.clip(v, 6.0, 74.0)


# --------------------------------------------------------------------------- API

def solve(folder: Path, vehicle_id: str | None = None, verbose: bool = False, options=None, continuation: bool = False):
    folder = Path(folder)
    track = json.loads((folder / "track.json").read_text())
    mdl = json.loads((folder / "model.json").read_text())
    veh = json.loads((folder / "vehicle.json").read_text())
    vid = vehicle_id or folder.name
    t0 = time.time()
    if verbose:
        options = {"ipopt.print_level": 5, "ipopt.sb": "no", **(options or {})}
    prob = Problem(track, mdl, veh, True, True)
    log = []
    sol = None
    if not continuation:
        sol = prob.solve(options=options)
        log.append(("complet", sol["status"], sol["iterations"], time.time() - t0))
    if sol is None or sol["status"] not in OK_STATUSES:
        # continuation : plat, sans transfert lateral, puis repart de cette solution
        flat = Problem(track, mdl, veh, False, False)
        s1 = flat.solve(options=options)
        log.append(("plat sans transfert", s1["status"], s1["iterations"], time.time() - t0))
        g1 = (s1["X"], s1["U"], np.zeros(prob.n))
        # transfert lateral, sans 3D, puis modele complet
        mid = Problem(track, mdl, veh, False, True)
        s2 = mid.solve(guess=g1, options=options)
        log.append(("sans 3D", s2["status"], s2["iterations"], time.time() - t0))
        sol = prob.solve(guess=(s2["X"], s2["U"], s2["G"][0]), options=options)
        log.append(("complet depuis la continuation", sol["status"], sol["iterations"], time.time() - t0))
    traj = prob.trajectory(sol, vid)
    (folder / "trajectory.json").write_text(json.dumps(traj, separators=(",", ":")))
    # journal et duree : hors du fichier (celui-ci est identique au bit pres d'une resolution a l'autre)
    return {**traj, "solverLog": [{"stage": a, "status": b, "iterations": c, "seconds": round(t, 1)} for a, b, c, t in log],
            "solveSeconds": round(time.time() - t0, 1)}
