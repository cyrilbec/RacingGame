#!/usr/bin/env python3
"""Fiche de pneu compacte : fragment du composé, paramètres de brosse par essieu, courbes Fy/Mz de la brosse discrétisée.

Les courbes viennent de l'oracle tools/pneu/brosse_discretisee.py (mêmes formules que DiscreteBrushModel) : balayage stationnaire
de la dérive par continuation, roue seule, sans carrossage, roulement ni torsion de l'arrêt, à la pression nominale.
"""
import argparse
import csv
import json
import math
from dataclasses import replace
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pneu"))
import brosse_discretisee as brush  # noqa: E402  (oracle de la brosse, dépend de numpy)

import numpy as np  # noqa: E402

ELEMENTS = brush.MAX_ELEMENTS
SPEED_MPS = 17.0
DT = 1e-3
ALPHA_STEP_DEG = 0.2
ALPHA_MAX_DEG = 15.0
RELATIVE_LOADS = (0.5, 1.0, 2.0)
# Paramètres de brosse lus dans physicsModel.<essieu> (les autres clés de l'essieu ne concernent pas le pneu).
BRUSH_KEYS = ("brushStiffnessLongitudinalNPerM2", "brushStiffnessLateralNPerM2", "carcassLongitudinalStiffnessNPerM",
              "carcassLateralStiffnessNPerM", "carcassTorsionalStiffnessNmPerRad", "pressureRadialStiffnessFactor",
              "pressureCarcassLongitudinalFactor", "pressureCarcassLateralFactor",
              "pressureGripLongitudinalLinear", "pressureGripLongitudinalQuadratic", "pressureGripLateralLinear", "pressureGripLateralQuadratic")


def lateral_scale(sheet, axle):
    """Facteur de grip latéral propre à l'essieu (`axles.<essieu>.lateralGripScale`, 1 par défaut)."""
    return sheet["axles"][axle].get("lateralGripScale", 1.0)


def compound_values(sheet, axle="front"):
    """Fragment physics.tires.compound.<essieu> (le même aux deux essieux, au facteur `lateralGripScale` près)."""
    lateral, longitudinal, mu = sheet["lateral"], sheet["longitudinal"], sheet["mu"]
    return {
        "longitudinalGrip": mu["longitudinal"], "lateralGrip": round(mu["lateral"] * lateral_scale(sheet, axle), 6),
        "peakSlipAngleDegrees": lateral["peakSlipAngleDegrees"],
        "lateralSlidingGripFraction": lateral["slidingGripFraction"],
        "lateralRelaxationLengthMeters": lateral["relaxationLengthMeters"],
        "brakeSlip": {"peakSlipRatio": longitudinal["brakePeakSlipRatio"],
                      "lockedGripFraction": longitudinal["lockedGripFraction"]},
        "tractionSlip": {"peakSlipRatio": longitudinal["tractionPeakSlipRatio"],
                         "spinningGripFraction": longitudinal["spinningGripFraction"]},
        "slidingVelocityScaleMps": sheet["slidingVelocityScaleMps"],
        "staticGripMultiplier": sheet["staticGripMultiplier"],
        "rollingResistance": sheet["rollingResistance"],
        "loadSensitivity": mu["loadSensitivity"],
    }


def manifest_axle(vehicle, axle):
    """Valeurs de l'essieu dans le manifeste, aux clés de la fiche (axles.<essieu>)."""
    physics, model = vehicle["physics"], vehicle["physicsModel"][axle]
    tire = physics["tires"].get(f"{axle}Model") or physics["tires"]["frontModel"]
    values = {
        "radiusMeters": physics.get(f"{axle}WheelRadiusMeters") or physics["wheelRadiusMeters"],
        "nominalLoadNewtons": tire["nominalLoadNewtons"],
        "nominalPressureBar": tire.get("nominalPressureBar", 1.95),
        "tireRateNPerMeter": physics["suspension"][axle]["unsprungWheel"]["tireRateNPerMeter"],
    }
    values.update({key: model[key] for key in BRUSH_KEYS if key in model})
    return values


def wheel(sheet, axle, rel):
    """Roue de l'oracle pour une charge relative : μ selon la sensibilité à la charge du jeu, frottement du composé."""
    a, mu = sheet["axles"][axle], sheet["mu"]
    lateral_mu = mu["lateral"] * lateral_scale(sheet, axle)
    mu_y = lateral_mu * max(rel, 0.05) ** (-mu["loadSensitivity"])
    kappa = sheet["lateral"]["slidingGripFraction"]
    return replace(brush.Wheel(), name=f"{sheet['name']}:{axle}", radius=a["radiusMeters"], tire_rate=a["tireRateNPerMeter"],
                   cpx=a["brushStiffnessLongitudinalNPerM2"], cpy=a["brushStiffnessLateralNPerM2"],
                   ccx=a["carcassLongitudinalStiffnessNPerM"], ccy=a["carcassLateralStiffnessNPerM"],
                   k_psi=a["carcassTorsionalStiffnessNmPerRad"], mu=mu_y, mu_x_ratio=mu["longitudinal"] / lateral_mu,
                   kappa_x=kappa, kappa_y=kappa, v_ref=sheet["slidingVelocityScaleMps"],
                   nominal_bar=a.get("nominalPressureBar", 1.95), pfz1=a.get("pressureRadialStiffnessFactor", 0.0),
                   pcfx3=a.get("pressureCarcassLongitudinalFactor", 0.0), pcfy3=a.get("pressureCarcassLateralFactor", 0.0),
                   ppx3=a.get("pressureGripLongitudinalLinear", 0.0), ppx4=a.get("pressureGripLongitudinalQuadratic", 0.0),
                   ppy3=a.get("pressureGripLateralLinear", 0.0), ppy4=a.get("pressureGripLateralQuadratic", 0.0))


def sweep(sheet, axle, rel):
    """Balayage stationnaire par continuation (état gardé d'un angle au suivant) : angles, Fy (N), Mz aligneur (N·m)."""
    wh = wheel(sheet, axle, rel)
    fz = rel * sheet["axles"][axle]["nominalLoadNewtons"]
    model = brush.DiscreteBrush(ELEMENTS)
    alphas = np.arange(0.0, ALPHA_MAX_DEG + 1e-9, ALPHA_STEP_DEG)
    fy, mz = np.zeros(len(alphas)), np.zeros(len(alphas))
    for i, deg in enumerate(alphas):
        slip = (0.0, SPEED_MPS * math.tan(math.radians(float(deg))))
        for _ in range(240 if i == 0 else 60):
            out = model.step(wh, fz, SPEED_MPS, slip, DT)
        fy[i], mz[i] = abs(out["fy"]), -out["mb"] if out["fy"] >= 0 else out["mb"]
    return alphas, fy, mz


def evaluate(sheet, axles, csv_path):
    rows, summaries = [], {}
    for axle in axles:
        for rel in RELATIVE_LOADS:
            alphas, fy, mz = sweep(sheet, axle, rel)
            rows.extend((axle, rel, f"{a:.1f}", f"{f:.9g}", f"{m:.9g}") for a, f, m in zip(alphas, fy, mz))
            small = 1  # premier angle non nul : raideur de dérive et chasse au petit glissement
            summaries[(axle, rel)] = dict(brush._indicators(alphas, fy, mz), ca=fy[small] / alphas[small],
                                          trail0=mz[small] / fy[small])
    csv_path.parent.mkdir(parents=True, exist_ok=True)
    with csv_path.open("w", newline="", encoding="utf-8") as out:
        writer = csv.writer(out)
        writer.writerow(("axle", "rel_load", "alpha_deg", "fy_n", "mz_nm"))
        writer.writerows(rows)
    return summaries


def check(sheet, vehicle, axle, compound_name):
    physics = vehicle["physics"]
    compound = physics.get("tires", {}).get("compound", {})
    # Avec tires.compounds : composé nommé par --compound (défaut : le composé par défaut du manifeste).
    catalog = physics.get("tires", {}).get("compounds")
    if catalog:
        wanted = compound_name or catalog.get("default") or catalog["list"][0]["name"]
        compound = next(entry for entry in catalog["list"] if entry["name"] == wanted)["compound"]
    # Composé par essieu (l'arrière reprend l'avant s'il est absent).
    actual = compound.get(axle) or compound["front"]
    differences = []

    def compare(prefix, expected, got):
        if isinstance(expected, dict):
            for key, value in expected.items():
                compare(f"{prefix}.{key}" if prefix else key, value, got.get(key, {}) if isinstance(got, dict) else {})
        elif isinstance(expected, (int, float)) and isinstance(got, (int, float)):
            if abs(expected - got) > 1e-6: differences.append(f"{prefix}: fiche={expected}, manifeste={got}")
        elif expected != got: differences.append(f"{prefix}: fiche={expected}, manifeste={got}")

    compare("", compound_values(sheet, axle), actual)
    compare(f"axles.{axle}", {k: v for k, v in sheet["axles"][axle].items() if k != "lateralGripScale"}, manifest_axle(vehicle, axle))
    return differences


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("sheet", type=Path)
    parser.add_argument("--check", type=Path, help="manifeste vehicle.json comparé à la fiche (sans courbes)")
    parser.add_argument("--axle", choices=("front", "rear"), help="essieu comparé ou tracé (défaut : les deux)")
    parser.add_argument("--compound", help="nom du composé comparé quand le manifeste déclare tires.compounds (défaut : le composé par défaut)")
    args = parser.parse_args()
    sheet = json.loads(args.sheet.read_text(encoding="utf-8"))
    axles = (args.axle,) if args.axle else ("front", "rear")
    if args.check:
        vehicle = json.loads(args.check.read_text(encoding="utf-8-sig"))
        differences = [line for axle in axles for line in check(sheet, vehicle, axle, args.compound)]
        if differences: print("\n".join(differences))
        raise SystemExit(1 if differences else 0)
    summaries = evaluate(sheet, axles, Path("artifacts/tire-sheet") / f"{sheet['name']}.csv")
    print(json.dumps(compound_values(sheet), indent=2, ensure_ascii=False))
    for (axle, rel), s in summaries.items():
        print(f"{axle} rel={rel:g}: Cα={s['ca']:.1f} N/°; chasse au petit glissement {s['trail0'] * 1000:.1f} mm; "
              f"pic Fy={s['fymax']:.1f} N à {s['alpha_fy']:.1f}°; pic Mz={s['mzmax']:.2f} N·m à {s['alpha_mz']:.2f}°; "
              f"MzRatio={s['mz_ratio']:.3f}; Mz à 98 % du pic Fy = {s['r98']:.1f} % du pic Mz")


if __name__ == "__main__":
    main()
