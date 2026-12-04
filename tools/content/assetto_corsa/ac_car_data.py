"""Convertisseur des donnees physiques d'un mod voiture Assetto Corsa (data/ en clair) vers le manifeste.

Usage :
  python -I tools/content/assetto_corsa/ac_car_data.py <dossier_mod> --reference <vehicle.json de reference>
      --out <fragment.json> [--overrides <json>] [--report <rapport.txt>]

Sortie : fragment {"physics": ..., "aeroTargets": ...} et rapport (une ligne par grandeur : cle, valeur AC,
valeur convertie, ok / repli / sans equivalent / reel). Contrats : docs/plans/26-porsche-992-cup/
contrat-repere.md et contrat-physique.md. Les valeurs "reel" viennent d'un fichier d'overrides (option
--overrides), jamais du code, pour que l'outil reste generique. Stdlib seule.

Repere physique du manifeste : X avant depuis le milieu des essieux, Y gauche, Z hauteur au sol.
AC -> physique : (x, y, z) -> (z, x, y + h), puis translation du CG vers l'origine du jeu.
"""
import argparse
import copy
import json
import math
import os
import re
import sys

SPRING_RANGE = (30000.0, 400000.0)
DAMPING_RANGE = (1000.0, 30000.0)
WING_HEIGHT_FRONT_M = 0.07
WING_HEIGHT_REAR_M = 0.10
# Cles de la reference non reprises dans le fragment : produites ailleurs (prompt 06) ou absentes par decision.
EXCLUDED_REFERENCE_KEYS = ("driverAids", "chassisGroundProbes", "chassisCollisionSpheres", "aerodynamics",
                           "aerodynamicDragKgPerMeter")


# ---------------------------------------------------------------- lecture

def read_text(path):
    with open(path, "rb") as f:
        raw = f.read()
    for enc in ("utf-8-sig", "cp1252"):
        try:
            return raw.decode(enc)
        except UnicodeDecodeError:
            continue
    return raw.decode("latin-1")


def parse_ini(path):
    """{SECTION: {CLE: valeur}} ; sections et cles en majuscules ; commentaires apres ';' ignores."""
    data = {}
    section = None
    for line in read_text(path).splitlines():
        line = line.split(";", 1)[0].strip()
        if not line:
            continue
        m = re.match(r"^\[(.+?)\]$", line)
        if m:
            section = m.group(1).strip().upper()
            data.setdefault(section, {})
            continue
        if "=" in line and section is not None:
            key, value = line.split("=", 1)
            data[section][key.strip().upper()] = value.strip()
    return data


def floats(text):
    return [float(v) for v in re.split(r"[,\s]+", text.strip()) if v]


def parse_lut(path):
    """Fichier .lut : lignes 'x|y'."""
    points = []
    for line in read_text(path).splitlines():
        line = line.split(";", 1)[0].strip()
        if "|" not in line:
            continue
        a, b = line.split("|", 1)
        points.append((float(a), float(b)))
    return points


def parse_inline_lut(text):
    """LUT en ligne '(|x=y|x=y|)'."""
    points = []
    for item in text.strip().strip("()").split("|"):
        if "=" in item:
            a, b = item.split("=", 1)
            points.append((float(a), float(b)))
    return points


def lut_eval(points, x):
    """Interpolation lineaire, bornee aux extremites."""
    if not points:
        raise ValueError("LUT vide")
    if x <= points[0][0]:
        return points[0][1]
    if x >= points[-1][0]:
        return points[-1][1]
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        if x0 <= x <= x1:
            return y0 if x1 == x0 else y0 + (y1 - y0) * (x - x0) / (x1 - x0)
    return points[-1][1]


# ---------------------------------------------------------------- reperes

def ac_to_glb(p):
    """AC -> GLB : rotation de 180 deg autour de Y."""
    return (-p[0], p[1], -p[2])


def ac_to_physics(p, h, cg_x=0.0):
    """AC (origine CG) -> physique du manifeste : (x, y, z) -> (z + cg_x, x, y + h)."""
    return (p[2] + cg_x, p[0], p[1] + h)


def box_inertia(mass, box):
    """Boite (largeur, hauteur, longueur) -> [roulis, tangage, lacet] en kg.m2."""
    w, hh, ln = box
    return [mass / 12.0 * (w * w + hh * hh), mass / 12.0 * (ln * ln + hh * hh), mass / 12.0 * (ln * ln + w * w)]


def dist_point_line(p, a, b):
    ab = [b[i] - a[i] for i in range(3)]
    ap = [p[i] - a[i] for i in range(3)]
    cross = [ab[1] * ap[2] - ab[2] * ap[1], ab[2] * ap[0] - ab[0] * ap[2], ab[0] * ap[1] - ab[1] * ap[0]]
    return math.sqrt(sum(c * c for c in cross)) / math.sqrt(sum(c * c for c in ab))


def r4(values):
    return [round(v, 4) for v in values]


# ---------------------------------------------------------------- rapport

class Report:
    def __init__(self):
        self.rows = []

    def add(self, key, ac, converted, status):
        self.rows.append((key, ac, converted, status))

    def text(self):
        width = max((len(r[0]) for r in self.rows), default=10)
        out = []
        for key, ac, conv, status in self.rows:
            out.append("%-*s | AC : %s | converti : %s | %s" % (width, key, ac, conv, status))
        return "\n".join(out)

    def short(self):
        return [r for r in self.rows if r[3] in ("repli", "sans équivalent")]


def fmt(v):
    if isinstance(v, float):
        return ("%.4f" % v).rstrip("0").rstrip(".")
    return str(v)


# ---------------------------------------------------------------- conversion

def aero_targets(aero_ini, mod_dir, dist_front, dist_rear, wheelbase, report):
    """Cibles aero : CL.A et CD.A par element, reparties avant / arriere par le bras de levier."""
    cla_front = cla_rear = cda_body = cda_wings = 0.0
    for section, kv in aero_ini.items():
        if not (section.startswith("WING_") or section.startswith("FIN_")):
            continue
        area = float(kv["CHORD"]) * float(kv["SPAN"])
        pos = floats(kv["POSITION"])
        angle = float(kv["ANGLE"])
        h = WING_HEIGHT_FRONT_M if pos[2] > 0 else WING_HEIGHT_REAR_M

        def lut(name):
            return parse_lut(os.path.join(mod_dir, "data", kv[name]))

        cl_gain = float(kv["CL_GAIN"])
        cd_gain = float(kv["CD_GAIN"])
        cl = lut_eval(lut("LUT_AOA_CL"), angle) * cl_gain * lut_eval(lut("LUT_GH_CL"), h) * area
        cd = lut_eval(lut("LUT_AOA_CD"), angle) * cd_gain * lut_eval(lut("LUT_GH_CD"), h) * area
        front_share = min(1.0, max(0.0, (pos[2] + dist_rear) / wheelbase))
        cla_front += cl * front_share
        cla_rear += cl * (1.0 - front_share)
        if cl_gain == 0:
            cda_body += cd
        else:
            cda_wings += cd
        report.add("aero." + kv.get("NAME", section), "CL.A=%s CD.A=%s part avant=%s" % (fmt(cl), fmt(cd), fmt(front_share)),
                   "intégré aux cibles", "ok")
    targets = {"claFront": round(cla_front, 4), "claRear": round(cla_rear, 4),
               "cdaBody": round(cda_body, 4), "cdaWings": round(cda_wings, 4)}
    report.add("aeroTargets", "aero.ini", json.dumps(targets), "ok")
    return targets


def convert(mod_dir, reference_path, overrides=None):
    overrides = overrides or {}
    data = os.path.join(mod_dir, "data")
    car = parse_ini(os.path.join(data, "car.ini"))
    eng = parse_ini(os.path.join(data, "engine.ini"))
    drv = parse_ini(os.path.join(data, "drivetrain.ini"))
    brk = parse_ini(os.path.join(data, "brakes.ini"))
    sus = parse_ini(os.path.join(data, "suspensions.ini"))
    tyr = parse_ini(os.path.join(data, "tyres.ini"))
    aero_ini = parse_ini(os.path.join(data, "aero.ini"))
    with open(reference_path, encoding="utf-8-sig") as f:
        ref = json.load(f)["physics"]
    rep = Report()

    def real(key, ac_value, label=None):
        """Valeur reelle (override) si presente, sinon valeur AC ; ajoute la ligne de rapport."""
        if key in overrides:
            rep.add(label or key, fmt(ac_value), fmt(overrides[key]), "réel (mod : %s)" % fmt(ac_value))
            return overrides[key]
        rep.add(label or key, fmt(ac_value), fmt(ac_value), "ok")
        return ac_value

    phys = {k: copy.deepcopy(v) for k, v in ref.items() if k not in EXCLUDED_REFERENCE_KEYS}
    cockpit = phys.get("cockpit")
    if cockpit:
        cockpit.pop("abs", None)
        cockpit.pop("tractionControl", None)
    for k in EXCLUDED_REFERENCE_KEYS:
        if k in ref:
            rep.add("physics." + k, "-", "non produit ici (prompt 06 / décision)",
                    "sans équivalent" if k == "driverAids" else "repli")

    # --- drivetrain
    traction = drv["TRACTION"]["TYPE"].strip().lower()
    phys["drivetrain"] = traction
    rep.add("drivetrain", drv["TRACTION"]["TYPE"], traction, "ok")

    # --- geometrie de base
    ac_wheelbase = float(sus["BASIC"]["WHEELBASE"])
    wheelbase = real("wheelbaseMeters", ac_wheelbase)
    cg_front_share = float(sus["BASIC"]["CG_LOCATION"])
    dist_front = (1.0 - cg_front_share) * wheelbase
    dist_rear = cg_front_share * wheelbase
    r_front = float(tyr["FRONT"]["RADIUS"])
    r_rear = float(tyr["REAR"]["RADIUS"])
    basey_f = float(sus["FRONT"]["BASEY"])
    basey_r = float(sus["REAR"]["BASEY"])
    h = ((r_front - basey_f) + (r_rear - basey_r)) / 2.0
    cg_x = wheelbase / 2.0 - dist_front
    rep.add("CG_LOCATION", fmt(cg_front_share), "avant %s m / arrière %s m du CG ; h = %s ; x_CG = %s" % (
        fmt(round(dist_front, 4)), fmt(round(dist_rear, 4)), fmt(round(h, 4)), fmt(round(cg_x, 4))), "ok")
    track_f = float(sus["FRONT"]["TRACK"])
    track_r = float(sus["REAR"]["TRACK"])
    phys["wheelbaseMeters"] = wheelbase
    phys["frontTrackMeters"] = track_f
    phys["rearTrackMeters"] = track_r
    rep.add("TRACK", "%s / %s" % (fmt(track_f), fmt(track_r)), "voies avant / arrière", "ok")
    phys["wheelRadiusMeters"] = r_rear
    phys["tires"]["radiusMeters"] = r_rear
    phys["frontWheelRadiusMeters"] = r_front
    rep.add("RADIUS", "%s / %s" % (fmt(r_front), fmt(r_rear)), "frontWheelRadiusMeters / wheelRadiusMeters", "ok")

    # --- masses
    ref_mc = {c["name"]: c for c in ref["massComponents"]}
    driver_mass = ref_mc["driver"]["massKg"]
    total_ac = float(car["BASIC"]["TOTALMASS"])
    chassis_mass = real("chassisMassKg", total_ac - driver_mass, "chassis (TOTALMASS - pilote)")
    box = floats(car["BASIC"]["INERTIA"])
    inertia = box_inertia(chassis_mass, box)
    density = ref["fuel"]["densityKgPerLiter"]
    fuel_ac = ac_to_physics(floats(car["FUELTANK"]["POSITION"]), h, cg_x)
    fuel_kg = float(car["FUEL"]["FUEL"]) * density
    eyes = floats(car["GRAPHICS"]["DRIVEREYES"])
    driver_pos = list(ref_mc["driver"]["positionMeters"])
    driver_pos[1] = round(ac_to_physics(eyes, h, cg_x)[1], 4)
    phys["massComponents"] = [
        {"name": "chassis", "massKg": chassis_mass, "positionMeters": r4([cg_x, 0.0, h]), "inertiaKgM2": r4(inertia)},
        {"name": "fuel", "massKg": round(fuel_kg, 4), "positionMeters": r4([fuel_ac[0], fuel_ac[1], fuel_ac[2]]),
         "inertiaKgM2": copy.deepcopy(ref_mc["fuel"]["inertiaKgM2"])},
        {"name": "driver", "massKg": driver_mass, "positionMeters": r4(driver_pos),
         "inertiaKgM2": copy.deepcopy(ref_mc["driver"]["inertiaKgM2"])},
    ]
    rep.add("INERTIA", car["BASIC"]["INERTIA"], "roulis/tangage/lacet " + ", ".join(fmt(round(i, 1)) for i in inertia), "ok")
    rep.add("DRIVEREYES", car["GRAPHICS"]["DRIVEREYES"], "pilote y = %s (gauche)" % fmt(driver_pos[1]), "ok")
    rep.add("FUELTANK.POSITION", car["FUELTANK"]["POSITION"], "réservoir %s" % json.dumps(r4(list(fuel_ac))), "ok")
    rep.add("KG_PER_LITER", car.get("FUEL_EXT", {}).get("KG_PER_LITER", "-"), "ignoré (densité %s)" % fmt(density), "ok")
    max_fuel = float(car["FUEL"]["MAX_FUEL"])
    phys["fuel"]["capacityKg"] = round(max_fuel * density, 4)
    rep.add("MAX_FUEL", fmt(max_fuel), "capacityKg %s" % fmt(phys["fuel"]["capacityKg"]), "ok")
    rep.add("FUEL_LIGHT_MIN_LITERS", car["GRAPHICS"].get("FUEL_LIGHT_MIN_LITERS", "-"),
            "lowFuelLiters de la référence (%s)" % fmt(ref["fuel"].get("lowFuelLiters")), "repli")

    # --- direction
    ratio = float(car["CONTROLS"]["STEER_RATIO"])
    lock_deg = float(car["CONTROLS"]["STEER_LOCK"])
    phys["steeringRatio"] = ratio
    phys["maximumRoadWheelAngleRadians"] = round(math.radians(lock_deg / ratio), 4)
    rep.add("STEER_RATIO / STEER_LOCK", "%s / %s deg" % (fmt(ratio), fmt(lock_deg)),
            "steeringRatio %s, angle roues %s rad" % (fmt(ratio), fmt(phys["maximumRoadWheelAngleRadians"])), "ok")

    # --- freins
    max_torque = float(brk["DATA"]["MAX_TORQUE"])
    share = float(brk["DATA"]["FRONT_SHARE"])
    phys["frontBrakeTorqueNm"] = round(max_torque * share, 2)
    phys["rearBrakeTorqueNm"] = round(max_torque * (1.0 - share), 2)
    rep.add("brakes MAX_TORQUE x FRONT_SHARE", "%s x %s" % (fmt(max_torque), fmt(share)),
            "%s / %s N.m" % (fmt(phys["frontBrakeTorqueNm"]), fmt(phys["rearBrakeTorqueNm"])), "ok")

    # --- moteur
    power = parse_lut(os.path.join(data, eng["HEADER"]["POWER_CURVE"]))
    idle = float(eng["ENGINE_DATA"]["MINIMUM"])
    limiter = float(eng["ENGINE_DATA"]["LIMITER"])
    scale = overrides.get("torqueScale", 1.0)
    rpms = [idle] + [x for x, _ in power if idle < x <= limiter]
    if rpms[-1] != limiter:
        rpms.append(limiter)
    curve = [[int(round(r)), round(lut_eval(power, r) * scale)] for r in rpms]
    phys["engine"]["torqueCurve"] = curve
    peak = max(curve, key=lambda p: p[1])
    if "torqueScale" in overrides:
        rep.add("power.lut", "pic %s" % fmt(max(y for _, y in power)), "x%s, pic %s N.m à %s tr/min, %d points" % (
            fmt(scale), peak[1], peak[0], len(curve)), "réel (mod : x1)")
    else:
        rep.add("power.lut", "pic %s" % fmt(max(y for _, y in power)), "pic %s N.m à %s tr/min, %d points" % (
            peak[1], peak[0], len(curve)), "ok")
    phys["engine"]["idleRpm"] = int(idle)
    redline = real("redlineRpm", limiter, "LIMITER (redlineRpm)")
    phys["engine"]["redlineRpm"] = int(redline)
    rep.add("MINIMUM", fmt(idle), "idleRpm %d" % idle, "ok")
    phys["engine"]["displacementLiters"] = real("displacementLiters", float(ref["engine"]["displacementLiters"]),
                                                "displacementLiters (aucune cylindrée dans le mod)")
    cut = int(limiter)
    phys["engine"]["limiter"].update({"cutRpm": cut, "softRpm": cut - 200, "resumeRpm": cut - 275})
    rep.add("LIMITER", fmt(limiter), "cut %d / soft %d / resume %d" % (cut, cut - 200, cut - 275), "ok")
    phys["engine"]["dynamics"]["inertiaKgM2"] = float(eng["ENGINE_DATA"]["INERTIA"])
    rep.add("ENGINE_DATA.INERTIA", eng["ENGINE_DATA"]["INERTIA"], fmt(float(eng["ENGINE_DATA"]["INERTIA"])), "ok")
    rep.add("COAST_REF / throttle.lut", "%s N.m à %s tr/min" % (eng.get("COAST_REF", {}).get("TORQUE", "-"),
            eng.get("COAST_REF", {}).get("RPM", "-")), "frein moteur de la référence", "repli")

    # --- boite
    g = drv["GEARS"]
    count = int(g["COUNT"])
    phys["gearbox"]["forwardRatios"] = [float(g["GEAR_%d" % i]) for i in range(1, count + 1)]
    phys["gearbox"]["reverseRatio"] = abs(float(g["GEAR_R"]))
    phys["gearbox"]["finalDriveRatio"] = real("finalDriveRatio", float(g["FINAL"]))
    phys["gearbox"]["shiftDynamics"]["kind"] = "dog"
    rep.add("GEARS", "%d rapports, R %s" % (count, g["GEAR_R"]), "forwardRatios %s" % json.dumps(phys["gearbox"]["forwardRatios"]), "ok")
    clutch = float(drv["CLUTCH"]["MAX_TORQUE"])
    phys["gearbox"]["clutch"]["staticCapacityNm"] = clutch
    rep.add("CLUTCH.MAX_TORQUE", fmt(clutch), "staticCapacityNm", "ok")
    d = drv["DIFFERENTIAL"]
    rear_diff = phys["differentials"]["rear"]
    rear_diff["preloadNm"] = float(d["PRELOAD"])
    rear_diff["accelerationLockPercent"] = round(float(d["POWER"]) * 100.0, 4)
    rear_diff["decelerationLockPercent"] = round(float(d["COAST"]) * 100.0, 4)
    rep.add("DIFFERENTIAL", "PRELOAD %s POWER %s COAST %s" % (d["PRELOAD"], d["POWER"], d["COAST"]),
            "préchargement %s, accélération %s %%, décélération %s %%" % (
                fmt(rear_diff["preloadNm"]), fmt(rear_diff["accelerationLockPercent"]), fmt(rear_diff["decelerationLockPercent"])), "ok")
    for key in ("CHANGE_UP_TIME", "CHANGE_DN_TIME", "AUTO_CUTOFF_TIME"):
        if key in drv.get("GEARBOX", {}):
            rep.add(key, drv["GEARBOX"][key], "durées de passage de la référence", "sans équivalent")
            break

    # --- aides : absentes
    rep.add("driverAids / cockpit.abs / cockpit.tractionControl", "ABS actif dans le mod", "absents (course sans aides)", "sans équivalent")

    # --- pneus
    for side, model_key, name in (("FRONT", "frontModel", "avant"), ("REAR", "rearModel", "arrière")):
        t = tyr[side]
        model = phys["tires"][model_key]
        model["widthMeters"] = float(t["WIDTH"])
        model["inertiaKgM2"] = float(t["ANGULAR_INERTIA"])
        model["nominalLoadNewtons"] = float(t["FZ0"])
        rep.add("tyres %s WIDTH/ANGULAR_INERTIA/FZ0" % name, "%s / %s / %s" % (t["WIDTH"], t["ANGULAR_INERTIA"], t["FZ0"]),
                "largeur, inertie, charge nominale", "ok")
    phys["tires"]["widthMeters"] = round((float(tyr["FRONT"]["WIDTH"]) + float(tyr["REAR"]["WIDTH"])) / 2.0, 4)

    # --- suspension : cinematique et vraisemblance
    toe_lines = []
    unsprung = {}
    for side_name, key, sec, tsec, x_sign, track, radius in (
            ("avant", "front", sus["FRONT"], tyr["FRONT"], 1.0, track_f, r_front),
            ("arrière", "rear", sus["REAR"], tyr["REAR"], -1.0, track_r, r_rear)):
        rkin = ref["suspension"][key]["kinematics"]
        cx, cy, cz = x_sign * wheelbase / 2.0, track / 2.0, radius

        def pt(text):
            v = floats(text)
            return (cx + v[2], cy - v[0], cz + v[1])

        kin = {"type": "doubleWishbone",
               "upperInner": [r4(pt(sec["WBCAR_TOP_FRONT"])), r4(pt(sec["WBCAR_TOP_REAR"]))],
               "upperOuter": r4(pt(sec["WBTYRE_TOP"])),
               "lowerInner": [r4(pt(sec["WBCAR_BOTTOM_FRONT"])), r4(pt(sec["WBCAR_BOTTOM_REAR"]))],
               "lowerOuter": r4(pt(sec["WBTYRE_BOTTOM"])),
               "tieRodInner": r4(pt(sec["WBCAR_STEER"])),
               "tieRodOuter": r4(pt(sec["WBTYRE_STEER"])),
               "wheelCenter": r4([cx, cy, cz])}
        camber = math.radians(float(sec["STATIC_CAMBER"]))
        kin["wheelAxis"] = [0, round(math.cos(camber), 4), round(-math.sin(camber), 4)]
        lo_ref = rkin["lowerOuter"]
        for name in ("springInner", "springOuter", "antiRollOuter"):
            kin[name] = r4([kin["lowerOuter"][i] + (rkin[name][i] - lo_ref[i]) for i in range(3)])
        if key == "front":
            rate = rkin["rackTravelPerSteeringRadian"] * ref["steeringRatio"] / ratio
            kin["rackTravelPerSteeringRadian"] = round(rate, 5)
            kin["rackTravelLimitMeters"] = round(rate * math.radians(lock_deg), 4)
            rep.add("rack", "LOCK %s deg" % fmt(lock_deg), "course %s / rad, limite %s m" % (
                fmt(kin["rackTravelPerSteeringRadian"]), fmt(kin["rackTravelLimitMeters"])), "ok")
        else:
            kin["rackTravelPerSteeringRadian"] = 0.0
            kin["rackTravelLimitMeters"] = 0
        rep.add("WBCAR/WBTYRE %s" % side_name, "points relatifs à la roue (x intérieur)", "doubleWishbone, repère physique", "ok")
        toe_lines.append((side_name, sec["TOE_OUT"], sec["STATIC_CAMBER"]))
        rep.add("TOE_OUT %s" % side_name, sec["TOE_OUT"], "pas de clé de pincement dans le manifeste", "sans équivalent")
        rep.add("STATIC_CAMBER %s" % side_name, sec["STATIC_CAMBER"], "wheelAxis z %s" % fmt(kin["wheelAxis"][2]), "ok")

        # rapport de levier
        li = kin["lowerInner"]
        mr = dist_point_line(kin["springOuter"], li[0], li[1]) / dist_point_line(kin["lowerOuter"], li[0], li[1])
        wheel_rate = float(sec["SPRING_RATE"])
        spring = wheel_rate / (mr * mr)
        damp = (float(sec["DAMP_BUMP"]) + float(sec["DAMP_REBOUND"])) / 2.0 / (mr * mr)
        rkey = ref["suspension"][key]
        phys_sus = phys["suspension"][key]
        phys_sus["kinematics"] = kin
        unsprung[key] = float(sec["HUB_MASS"])
        phys_sus["unsprungWheel"] = {"massKg": float(sec["HUB_MASS"]), "tireRateNPerMeter": float(tsec["RATE"]),
                                     "tireDampingNsPerMeter": float(tsec["DAMP"])}
        arb = float(parse_ini(os.path.join(data, "suspensions.ini"))["ARB"][key.upper()])
        phys_sus["antiRollRateNPerMeter"] = arb
        rep.add("ARB %s" % side_name, fmt(arb), "antiRollRateNPerMeter", "ok")
        rep.add("unsprungWheel %s" % side_name, "HUB_MASS %s RATE %s DAMP %s" % (sec["HUB_MASS"], tsec["RATE"], tsec["DAMP"]),
                "massKg, tireRate, tireDamping", "ok")
        phys_sus["_mr"] = mr
        phys_sus["_spring_raw"] = spring
        phys_sus["_damp_raw"] = damp
        phys_sus["_ref"] = (rkey["springRateNPerMeter"], rkey["dampingNsPerMeter"])

    # masse suspendue par roue (repli) : charge d'essieu - masse non suspendue
    def sprung_per_wheel(components, wheelbase_m, unsprung_front, unsprung_rear):
        mass = sum(c["massKg"] for c in components)
        x_cg = sum(c["massKg"] * c["positionMeters"][0] for c in components) / mass
        front_fraction = (x_cg + wheelbase_m / 2.0) / wheelbase_m
        return (mass * front_fraction / 2.0 - unsprung_front, mass * (1.0 - front_fraction) / 2.0 - unsprung_rear)

    cup_sprung = sprung_per_wheel(phys["massComponents"], wheelbase, unsprung["front"], unsprung["rear"])
    ref_sprung = sprung_per_wheel(ref["massComponents"], ref["wheelbaseMeters"],
                                  ref["suspension"]["front"]["unsprungWheel"]["massKg"],
                                  ref["suspension"]["rear"]["unsprungWheel"]["massKg"])
    for i, (key, side_name) in enumerate((("front", "avant"), ("rear", "arrière"))):
        s = phys["suspension"][key]
        mr, spring, damp = s.pop("_mr"), s.pop("_spring_raw"), s.pop("_damp_raw")
        ref_spring, ref_damp = s.pop("_ref")
        ratio_mass = cup_sprung[i] / ref_sprung[i]
        sec = sus[key.upper()]
        for label, value, lo_hi, ref_value, field in (
                ("ressort", spring, SPRING_RANGE, ref_spring, "springRateNPerMeter"),
                ("amortisseur", damp, DAMPING_RANGE, ref_damp, "dampingNsPerMeter")):
            ac_txt = "%s (rapport de levier %s, brut %s)" % (
                sec["SPRING_RATE"] if field.startswith("spring") else "%s/%s" % (sec["DAMP_BUMP"], sec["DAMP_REBOUND"]),
                fmt(round(mr, 4)), fmt(round(value, 1)))
            if lo_hi[0] <= value <= lo_hi[1]:
                s[field] = round(value, 1)
                rep.add("%s %s" % (label, side_name), ac_txt, "%s N/m(.s)" % fmt(s[field]), "ok")
            else:
                s[field] = round(ref_value * ratio_mass, 1)
                rep.add("%s %s" % (label, side_name), ac_txt,
                        "réf. %s x masse suspendue %s = %s" % (fmt(ref_value), fmt(round(ratio_mass, 4)), fmt(s[field])), "repli")
    rep.add("suspension.travelMeters", "BUMPSTOP_UP/DN", "valeur de la référence (%s)" % fmt(ref["suspension"]["travelMeters"]), "repli")

    # carrossage arriere du modele de pneu
    rear_camber = math.radians(float(sus["REAR"]["STATIC_CAMBER"]))
    if "staticCamberRadians" in phys["tires"]["rearModel"]:
        phys["tires"]["rearModel"]["staticCamberRadians"] = round(rear_camber, 4)

    targets = aero_targets(aero_ini, mod_dir, dist_front, dist_rear, wheelbase, rep)

    rep.add("upshift / damage / pitLimiter / engineThermal / steering.system / cockpit", "-", "copiés de la référence", "repli")
    return {"physics": phys, "aeroTargets": targets}, rep


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("mod_dir")
    ap.add_argument("--reference", required=True, help="vehicle.json de la GT3 R de référence")
    ap.add_argument("--out", required=True, help="fragment JSON de sortie")
    ap.add_argument("--overrides", help="JSON des valeurs réelles prioritaires sur le mod")
    ap.add_argument("--report", help="écrit aussi le rapport dans ce fichier")
    args = ap.parse_args(argv)
    overrides = None
    if args.overrides:
        with open(args.overrides, encoding="utf-8-sig") as f:
            overrides = json.load(f)
    fragment, report = convert(args.mod_dir, args.reference, overrides)
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump(fragment, f, indent=2, ensure_ascii=False)
        f.write("\n")
    text = report.text()
    if args.report:
        with open(args.report, "w", encoding="utf-8") as f:
            f.write(text + "\n")
    sys.stdout.reconfigure(encoding="utf-8")
    print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
