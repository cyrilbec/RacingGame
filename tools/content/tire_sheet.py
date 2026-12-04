#!/usr/bin/env python3
"""Render a compact brush-tire sheet as a manifest fragment and curves."""
import argparse
import csv
import json
import math
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")


def tire_values(sheet):
    radius = sheet["radiusMeters"]
    half_length = sheet["contactPatchHalfLengthMeters"]
    lateral = sheet["lateral"]
    longitudinal = sheet["longitudinal"]
    mu = sheet["mu"]
    trail = sheet.get("trail", {})
    exponent = lateral.get("peakSlipAngleLoadExponent", 0.0)
    peak_angle = math.radians(lateral["peakSlipAngleDegrees"])
    manifest = {
        "longitudinalGrip": mu["longitudinal"], "lateralGrip": mu["lateral"],
        "peakSlipAngleDegrees": lateral["peakSlipAngleDegrees"],
        "peakSlipAngleLoadExponent": exponent,
        "lateralSlidingGripFraction": lateral["slidingGripFraction"],
        "lateralRelaxationLengthMeters": lateral.get("relaxationLengthMeters", 0.78 * radius),
        "brakeSlip": {"peakSlipRatio": longitudinal["brakePeakSlipRatio"],
                      "lockedGripFraction": longitudinal["lockedGripFraction"]},
        "tractionSlip": {"peakSlipRatio": longitudinal["tractionPeakSlipRatio"],
                         "spinningGripFraction": longitudinal["spinningGripFraction"]},
        "longitudinalSlipStiffness": longitudinal["slipStiffness"],
        "slidingVelocityScaleMps": sheet["slidingVelocityScaleMps"],
        "staticGripMultiplier": sheet["staticGripMultiplier"],
        "rollingResistance": sheet["rollingResistance"],
        "pneumaticTrail": {
            "nominalMeters": trail.get("nominalMeters", half_length / 3.0),
            "loadExponent": trail.get("loadExponent", 0.0),
            "decayExponent": trail.get("decayExponent", 2.0),
            "slidingTrailFraction": trail.get("slidingTrailFraction", 0.0),
        },
        "loadSensitivity": mu["loadSensitivity"],
    }
    return manifest, peak_angle


def curve(sheet, rel, alpha):
    manifest, base_angle = tire_values(sheet)
    fz = rel * sheet.get("nominalLoadNewtons", 3100.0)
    mu = sheet["mu"]["lateral"] * max(rel, 0.05) ** (-sheet["mu"]["loadSensitivity"])
    exponent = manifest["peakSlipAngleLoadExponent"]
    alpha_star = min(base_angle * max(0.2, min(rel, 3.0)) ** exponent, 1.2) if exponent else base_angle
    lam = math.tan(alpha) / math.tan(max(alpha_star, 0.01))
    if lam < 1e-6:
        fy_n = 3.0 * lam
    elif lam < 1.0:
        fy_n = lam * (3.0 - 3.0 * lam + lam * lam)
    else:
        speed = 30.0 * abs(math.tan(alpha))
        excess = speed * (1.0 - 1.0 / lam)
        # Same fallbacks as BrushTireModel.Evaluate when a field is zero.
        sliding = sheet["lateral"]["slidingGripFraction"] or 0.7
        scale = sheet["slidingVelocityScaleMps"] or 4.0
        magnitude = sliding + (1.0 - sliding) * math.exp(-excess / scale)
        fy_n = magnitude
    shaped = max(0.0, min(1.0, lam)) ** manifest["pneumaticTrail"]["decayExponent"]
    adhesion = 1.0 - shaped
    trail_shape = 3.0 * adhesion**3 / (3.0 - 3.0 * shaped + shaped**2)
    smooth_x = max(0.0, min(1.0, lam))
    smooth = smooth_x * smooth_x * (3.0 - 2.0 * smooth_x)
    trail_shape += manifest["pneumaticTrail"]["slidingTrailFraction"] * smooth
    trail = manifest["pneumaticTrail"]["nominalMeters"] * max(0.2, min(rel, 3.0)) ** manifest["pneumaticTrail"]["loadExponent"]
    return mu * fz * fy_n, mu * fz * fy_n * trail_shape * trail


def evaluate(sheet, csv_path):
    manifest, base_angle = tire_values(sheet)
    nominal = sheet.get("nominalLoadNewtons", 3100.0)
    rows = []
    summaries = {}
    for rel in (0.5, 1.0, 2.0):
        best_fy = (-1.0, 0.0)
        best_mz = (-1.0, 0.0)
        for j in range(151):
            deg = j / 10.0
            alpha = math.radians(deg)
            fy, mz = curve(sheet, rel, alpha)
            rows.append((rel, f"{deg:.1f}", f"{fy:.9g}", f"{mz:.9g}"))
            if fy > best_fy[0]: best_fy = (fy, deg)
            if mz > best_mz[0]: best_mz = (mz, deg)
        exponent = manifest["peakSlipAngleLoadExponent"]
        alpha_star = min(base_angle * max(0.2, min(rel, 3.0)) ** exponent, 1.2) if exponent else base_angle
        ca = sheet["mu"]["lateral"] * rel * nominal * max(rel, 0.05) ** (-sheet["mu"]["loadSensitivity"]) * 3.0 / math.tan(max(alpha_star, 0.01)) * math.pi / 180.0
        summaries[rel] = (ca, best_fy, best_mz)
    csv_path.parent.mkdir(parents=True, exist_ok=True)
    with csv_path.open("w", newline="", encoding="utf-8") as out:
        writer = csv.writer(out)
        writer.writerow(("rel_load", "alpha_deg", "fy_n", "mz_nm"))
        writer.writerows(rows)
    return manifest, summaries


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("sheet", type=Path)
    parser.add_argument("--check", type=Path)
    parser.add_argument("--axle", choices=("front", "rear"), default="front", help="essieu du composé comparé (avec --check)")
    parser.add_argument("--compound", help="nom du composé comparé quand le manifeste déclare tires.compounds (défaut : le composé par défaut)")
    args = parser.parse_args()
    sheet = json.loads(args.sheet.read_text(encoding="utf-8"))
    manifest, summaries = evaluate(sheet, Path("artifacts/tire-sheet") / f"{sheet['name']}.csv")
    if args.check:
        vehicle = json.loads(args.check.read_text(encoding="utf-8"))
        physics = vehicle["physics"]
        compound = physics.get("tires", {}).get("compound", {})
        # Avec tires.compounds : composé nommé par --compound (défaut : le composé par défaut du manifeste).
        catalog = physics.get("tires", {}).get("compounds")
        if catalog:
            wanted = args.compound or catalog.get("default") or catalog["list"][0]["name"]
            compound = next(entry for entry in catalog["list"] if entry["name"] == wanted)["compound"]
        # Composé par essieu (le arrière reprend l'avant s'il est absent) ; ancien format : profil tarmacDry.
        actual = compound.get(args.axle) or compound.get("front") or physics["surfaces"]["tarmacDry"]
        differences = []
        def compare(prefix, expected, got):
            if isinstance(expected, dict):
                for key, value in expected.items(): compare(f"{prefix}.{key}" if prefix else key, value, got.get(key, {}) if isinstance(got, dict) else {})
            elif isinstance(expected, (int, float)) and isinstance(got, (int, float)):
                if abs(expected - got) > 1e-6: differences.append(f"{prefix}: fiche={expected}, manifeste={got}")
            elif expected != got: differences.append(f"{prefix}: fiche={expected}, manifeste={got}")
        compare("", manifest, actual)
        if differences: print("\n".join(differences))
        raise SystemExit(1 if differences else 0)
    print(json.dumps(manifest, indent=2, ensure_ascii=False))
    for rel, (ca, fy, mz) in summaries.items():
        print(f"rel={rel:g}: Cα={ca:.1f} N/°; pic Fy={fy[0]:.1f} N à {fy[1]:.1f}°; pic Mz={mz[0]:.2f} N·m à {mz[1]:.1f}°")


if __name__ == "__main__":
    main()
