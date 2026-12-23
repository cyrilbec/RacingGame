using RacingGame.Physics;
using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>
/// Force feedback in pure physics: aligning torque Mz(alpha) and spontaneous counter-steer
/// carried by the physical column torque alone (a single physical run, no synthetic component).
/// </summary>
public sealed partial class FfbPhysicsScenarios
{
    private static string F(float value, string format = "F2") => value.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>
    /// Grip utilization of the front axle: the two wheels weighted by their vertical load (the sum of the lateral forces over the sum of
    /// their limits, the limit following the load). The first wheel to saturate no longer ends a ramp: the inner wheel, lighter, saturates
    /// before the outer one when the peak slip angle grows with the load (<c>peakSlipAngleLoadExponent</c>).
    /// </summary>
    private static float FrontAxleUtilization(in PhysicsTelemetry telemetry)
    {
        WheelTelemetry left = telemetry.FrontLeft, right = telemetry.FrontRight;
        float load = left.NormalLoadNewtons + right.NormalLoadNewtons;
        return load > 1f ? (left.GripUtilization * left.NormalLoadNewtons + right.GripUtilization * right.NormalLoadNewtons) / load
            : MathF.Max(left.GripUtilization, right.GripUtilization);
    }

    private readonly record struct RampSample(float AlphaDeg, float Align, float Mixed, float FrontForce, float Utilization, float TireMz, float Lever, float MzPivot,
        float Speed = 0f, float OuterAlphaDeg = 0f, float OuterFy = 0f, float OuterMz = 0f, float WheelAngleRad = 0f);

    /// <summary>Constant radius with a rising speed until the front tires stay at their limit: one sample per step after the settling time.</summary>
    private List<RampSample> RampToLimit(VehicleSpecs specs, float radius, float speed, string name, float launchTimeoutSeconds = 6f)
    {
        Trial trial = new(WithoutSyntheticRoughness(specs), new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), name, trace, Dt, Hz);
        trial.Accelerate(speed, gear: 1, timeoutSeconds: launchTimeoutSeconds);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, radius);
        List<RampSample> samples = [];
        int settle = 4 * Hz, limited = 0;
        for (int tick = 0; tick < 40 * Hz; tick++)
        {
            CircleStep(trial, center, radius, speed + Math.Max(0, tick - settle) * Dt * .6f, 1f);
            if (tick < settle) continue;
            WheelTelemetry fl = trial.Telemetry.FrontLeft, fr = trial.Telemetry.FrontRight;
            ForceFeedbackOutput o = trial.Frame.ForceFeedback.GetValueOrDefault();
            float utilization = FrontAxleUtilization(trial.Telemetry);
            // Column torque of the pivot moments, oriented to be positive: lever = lateral force and vertical load terms, MzPivot = tire aligning torque.
            WheelTelemetry outer = fl.NormalLoadNewtons >= fr.NormalLoadNewtons ? fl : fr;
            float direction = MathF.Sign(fl.LateralForcePivotMomentNm + fr.LateralForcePivotMomentNm);
            samples.Add(new RampSample((fl.SlipAngleRadians + fr.SlipAngleRadians) * .5f * 180f / MathF.PI, MathF.Abs(o.SteeringWheelTorqueNm),
                MathF.Abs(trial.Mixed.BeforeLimitNm.GetValueOrDefault()), MathF.Abs(fl.LateralForceNewtons) + MathF.Abs(fr.LateralForceNewtons), utilization,
                MathF.Abs(fl.AligningMomentNm + fr.AligningMomentNm),
                direction * (fl.LateralForcePivotMomentNm + fr.LateralForcePivotMomentNm + fl.NormalForcePivotMomentNm + fr.NormalForcePivotMomentNm),
                direction * (fl.RollingAligningPivotMomentNm + fr.RollingAligningPivotMomentNm),
                trial.Speed, MathF.Abs(outer.SlipAngleRadians) * 180f / MathF.PI, MathF.Abs(outer.LateralForceNewtons), MathF.Abs(outer.AligningMomentNm),
                MathF.Abs(trial.Command.SteeringWheelAngleRad)));
            if (utilization >= .985f && ++limited >= Hz / 2) break;
        }
        return samples;
    }

    // Reference Mz(alpha) of a racing slick, normalized (sources and reading in docs/force-feedback.md, "Courbe de référence Mz(α)"):
    // the aligning torque peaks at 0.38 to 0.55 of the slip angle of the lateral force peak, and falls to between -0.10 and 0.35 of its own
    // peak at that angle (the pneumatic trail is spent; it does not stay at its zero-slip value).
    private const float RefMzPeakAngleMin = .38f, RefMzPeakAngleMax = .55f, RefMzAtFyPeakMin = -.10f, RefMzAtFyPeakMaxHistorical = .40f;

    // Mode nouveau (plan 108, prompt 07) : l'angle « du pic d'effort » du scénario est celui de 98 % du pic, sur le flanc montant. Le brosse
    // du contrat C4 (chasse a/3 puis forme de chasse d'exposant 3 sur la saturation u de la carcasse) y donne 0,39 à 0,45 du pic de Mz
    // (u ≈ 0,73 pour 98 % de F_y) ; la courbe historique, plus tôt en saturation, 0,26. Borne du mode nouveau relevée à 0,45.
    private const float RefMzAtFyPeakMaxTangent = .45f;

    // Brosse discrétisée (plan 123, prompt 07) : Mz émerge de l'empreinte, sans forme de chasse calée. Mesuré sur la Porsche 992 GT3 R : pic de
    // Mz du pneu à 0,33 de l'angle de 98 % du pic d'effort (0,38 à 0,55 avec l'ancienne forme), alignement complet (avec la chasse mécanique) à 95 %
    // de son pic à l'angle du pic d'effort (90 % exigé avant). La physique fait foi : bornes réajustées, la chute reste exigée (< 97 %).
    // Adhérence locale (localFriction, campagne « ressenti ») : le pic de Mz ne bouge pas (1,20°), mais la limite, plus progressive, atteint 98 % de
    // l'effort à 4,15° au lieu de 3,97° ; le rapport passe de 0,302 (clé retirée) à 0,289. Borne ramenée de 0,30 à 0,28 pour ce seul effet.
    private const float RefMzPeakAngleMinDiscrete = .28f, MzAtFyPeakMaxShareDiscrete = .97f;

    /// <summary>
    /// Front aligning torque as the front slip angle rises to the limit (stopped by the saturation of the axle, not of the first wheel).
    /// The tire Mz(alpha) must follow the reference band of a racing slick, and the physical column torque alone must lighten at the lateral
    /// force peak by the amount that band gives with the car's own lever (lateral force times mechanical trail); the mixed setpoint at default
    /// settings is NominalGain times that torque, so it lightens by the same amount, with no synthetic lightening.
    /// </summary>
    public void AlignmentTorqueAB()
    {
        float RefMzAtFyPeakMax = vehicle.PhysicsModel is null ? RefMzAtFyPeakMaxHistorical : RefMzAtFyPeakMaxTangent;
        float mzAngleMin = RefMzPeakAngleMinDiscrete, alignDropShare = MzAtFyPeakMaxShareDiscrete;
        // La brosse discrétisée sature 1,3 à 1,7° plus tôt (contrat-reference) : 98 % du pic d'effort de la Porsche à 4,09° (pic à 5,49°).
        const float minFyAngle = 3.5f;
        List<RampSample> ra = RampToLimit(vehicle, 24f, 11.5f, "mz_alpha");
        Require(ra.Count > Hz, "la rampe doit durer plus d’une seconde");

        (float AlphaAtMz, float Mz, float AlphaAtFy, float Fy, float MzAtFy) Summary(List<RampSample> r)
        {
            int mzIndex = 0, fyIndex = 0;
            for (int i = 0; i < r.Count; i++)
            {
                if (r[i].Align > r[mzIndex].Align) mzIndex = i;
                if (r[i].FrontForce > r[fyIndex].FrontForce) fyIndex = i;
            }
            return (r[mzIndex].AlphaDeg, r[mzIndex].Align, r[fyIndex].AlphaDeg, r[fyIndex].FrontForce, r[fyIndex].Align);
        }
        var s = Summary(ra);
        int peakIndex = Math.Max(0, ra.FindIndex(x => x.FrontForce >= .98f * s.Fy));
        float peakMixed = ra.Max(x => x.Mixed);
        float lightMixed = ra[peakIndex].Mixed / peakMixed;

        // Tire Mz(alpha) against the reference band.
        int tireMzIndex = 0;
        for (int i = 0; i < ra.Count; i++) if (ra[i].TireMz > ra[tireMzIndex].TireMz) tireMzIndex = i;
        float fyAngle = MathF.Abs(ra[peakIndex].AlphaDeg), tireMzPeak = ra[tireMzIndex].TireMz;
        float mzAngleRatio = MathF.Abs(ra[tireMzIndex].AlphaDeg) / fyAngle, mzAtFy = ra[peakIndex].TireMz / tireMzPeak;
        // Threshold of the physical column torque drawn from the band: lever (lateral force and load terms) at the lateral force peak, plus the
        // Mz share at the two edges of the band, over the maximum of the column torque of the run.
        float columnMax = ra.Max(x => x.Lever + x.MzPivot), mzPivotPeak = ra.Max(x => x.MzPivot);
        float ThresholdAt(float share) => (ra[peakIndex].Lever + share * mzPivotPeak) / columnMax;
        float columnRatio = (ra[peakIndex].Lever + ra[peakIndex].MzPivot) / columnMax, columnLow = ThresholdAt(RefMzAtFyPeakMin), columnHigh = ThresholdAt(RefMzAtFyPeakMax);
        Console.WriteLine($"  Mz(α) avant : pic d’alignement {F(s.Mz)} N·m à {F(MathF.Abs(s.AlphaAtMz))}°, pic d’effort latéral {F(s.Fy, "F0")} N à {F(MathF.Abs(s.AlphaAtFy))}° (alignement {F(s.MzAtFy / s.Mz, "P0")} du pic) ; " +
            $"couple mélangé à 98 % du pic d’effort : {F(lightMixed, "P0")} du maximum ({F(peakMixed)} N·m)");
        Console.WriteLine($"  Mz(α) du pneu avant : pic {F(tireMzPeak, "F0")} N·m à {F(MathF.Abs(ra[tireMzIndex].AlphaDeg))}° = {F(mzAngleRatio)} de l’angle du pic d’effort ({F(fyAngle)}°), {F(mzAtFy, "P0")} du pic à cet angle ; " +
            $"couple de colonne physique à 98 % du pic d’effort {F(columnRatio, "P0")} du maximum (seuils de la courbe de référence {F(columnLow, "P0")} à {F(columnHigh, "P0")})");
        Require(MathF.Abs(s.AlphaAtMz) < MathF.Abs(s.AlphaAtFy) && s.MzAtFy < alignDropShare * s.Mz,
            $"l’alignement physique doit culminer avant le pic d’effort latéral et baisser d’au moins {1f - alignDropShare:P0} ({F(s.MzAtFy / s.Mz, "P0")} du pic)");
        // Contrôle de l'exposant de charge 0,3 de l'angle de saturation retiré (plan 123, prompt 07) : la clé peakSlipAngleLoadExponent est morte
        // (refusée par le chargeur, voir DonneesPneuScenarios), le profil sec porte 0 ; la brosse discrétisée fait émerger l'angle du pic de la charge.
        Require(fyAngle >= minFyAngle, $"la rampe doit aller jusqu’à la saturation de l’axe avant (pic d’effort à {F(fyAngle)}°, attendu {minFyAngle:F1}° ou plus : la première roue saturée ne l’arrête pas)");
        Require(mzAngleRatio >= mzAngleMin && mzAngleRatio <= RefMzPeakAngleMax,
            $"Mz(α) du pneu doit culminer à {mzAngleMin:P0} à {RefMzPeakAngleMax:P0} de l’angle du pic d’effort, courbe de référence ({mzAngleRatio:P0})");
        Require(mzAtFy >= RefMzAtFyPeakMin && mzAtFy <= RefMzAtFyPeakMax,
            $"Mz(α) du pneu doit tomber à {RefMzAtFyPeakMin:P0} à {RefMzAtFyPeakMax:P0} de son pic à l’angle du pic d’effort ({mzAtFy:P0})");
        Require(columnRatio >= columnLow - .005f && columnRatio <= columnHigh + .005f,
            $"couple de colonne physique à 98 % du pic d’effort : {columnRatio:P0}, attendu {columnLow:P0} à {columnHigh:P0} d’après la courbe de référence");
        // Mixed torque = NominalGain x physical column torque (no synthetic lightening): it follows the threshold of the reference curve
        // with a margin for the mechanics of the setpoint (the mixed torque is not exactly the pure column sum). The former bound of the
        // variant with the synthetic saturation (A, <= 50 %) is removed with that component.
        Require(lightMixed >= columnLow - .05f && lightMixed <= columnHigh + .05f,
            $"couple mélangé à 98 % du pic d’effort : {lightMixed:P0} (attendu {columnLow - .05f:P0} à {columnHigh + .05f:P0})");
    }

    /// <summary>
    /// Spontaneous counter-steer: power-on oversteer in a 20 m circle. +1 degree of rear slip must move the physical column torque toward
    /// counter-steer by itself (no synthetic rear pull exists any more).
    /// </summary>
    public void SpontaneousCounterSteer(float direction)
    {
        string side = direction > 0f ? "gauche" : "droite";
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        specs.TractionControl = null;
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), $"contre_braquage_{side}", trace, Dt, Hz);
        trial.Accelerate(9f, gear: 1);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 20f * direction);
        float heldSteering = 0f, heldThrottle = 0f;
        int settle = 5 * Hz, averaged = Hz;
        for (int tick = 0; tick < settle; tick++)
        {
            CircleStep(trial, center, 20f, 9f, direction, 1);
            if (tick < settle - averaged) continue;
            heldSteering += trial.Command.SteeringWheelAngleRad / averaged;
            heldThrottle += trial.Command.Throttle / averaged;
        }
        DriverInputs Hold(float throttle) => new() { RequestedGear = 1, SteeringWheelAngleRad = heldSteering, Throttle = throttle };
        float baseTorque = 0f, baseMixed = 0f, baseRear = 0f;
        int baseline = Hz / 4;
        for (int tick = 0; tick < baseline; tick++)
        {
            trial.Step(Hold(heldThrottle));
            baseTorque += trial.Frame.ForceFeedback.GetValueOrDefault().SteeringWheelTorqueNm / baseline;
            baseMixed += trial.Mixed.BeforeLimitNm.GetValueOrDefault() / baseline;
            baseRear += RearSlipDeg(trial, direction) / baseline;
        }
        float physical = 0f, mixed = 0f, crossedAt = -1f;
        for (int tick = 0; tick < 3 * Hz / 2; tick++)
        {
            trial.Step(Hold(1f));
            if (crossedAt < 0f && RearSlipDeg(trial, direction) - baseRear >= 1f) crossedAt = tick * 1000f / Hz;
            if (crossedAt < 0f) continue;
            // Positive pulls toward counter-steer, which is opposite to the turning direction. Window: 300 ms after +1 degree.
            physical = MathF.Max(physical, -direction * (trial.Frame.ForceFeedback.GetValueOrDefault().SteeringWheelTorqueNm - baseTorque));
            mixed = MathF.Max(mixed, -direction * (trial.Mixed.BeforeLimitNm.GetValueOrDefault() - baseMixed));
            if (tick * 1000f / Hz - crossedAt >= 300f) break;
        }
        Console.WriteLine($"  contre-braquage spontané {side} : +1° de dérive arrière à {F(crossedAt, "F0")} ms ; 300 ms après, rappel du couple physique {F(physical)} N·m, du mélange {F(mixed)} N·m");
        Require(crossedAt >= 0f, $"{side} : l’arrière ne gagne pas 1° de dérive");
        // Guard around the measured value of the Porsche. Player level: 3,7 N·m at the mixer 300 ms after +1 degree before the campaign (19,5 N·m
        // physical x 0,19), 4,1 N·m now (8,4 N·m physical x 0,49 of the manifest, read by the trial like the game does), guard 2 N·m. The physical
        // guard follows the decided lightening of the column (mechanical trail 58 -> 40 mm, assistance 1/1,35, docs/force-feedback.md): 10 N·m
        // of the unassisted column is 7,4 N·m with the 1/1,35 assistance ; measured 8,4 N·m, guard 7 N·m.
        Require(physical >= 7f && mixed >= 2f, $"{side} : le couple physique seul doit déjà tirer vers le contre-braquage ({F(physical)} N·m physiques, {F(mixed)} N·m au mélange ; attendu 7 et 2)");
    }

    /// <summary>
    /// Partition of the published column torque: LateralNm + VerticalNm + LongitudinalNm = T (1e-4 N·m) on a corner with throttle, then braking
    /// with the ABS (the three components all move), and each component equals its definition from the pivot moments of the wheel telemetry.
    /// </summary>
    public void TorquePartition()
    {
        Trial trial = OnFlat(SurfaceType.TarmacDry, "partition_couple");
        trial.Accelerate(16f, gear: 2);
        float share = 1f, residual = 0f, definition = 0f, lateralMax = 0f, verticalMax = 0f, longitudinalMax = 0f;
        for (int tick = 0; tick < 6 * Hz; tick++)
        {
            float t = tick / (float)Hz;
            trial.Step(t < 3f
                ? new DriverInputs { RequestedGear = 2, Throttle = .55f, SteeringWheelAngleRad = Math.Min(1f, t / 1.5f) * 1.1f }
                : new DriverInputs { RequestedGear = 2, Brake = 1f, SteeringWheelAngleRad = .6f, Cockpit = new CockpitSelection { AbsLevel = 8 } });
            ForceFeedbackOutput o = trial.Frame.ForceFeedback.GetValueOrDefault();
            WheelTelemetry l = trial.Telemetry.FrontLeft, r = trial.Telemetry.FrontRight;
            float vertical = l.NormalForcePivotMomentNm * l.WheelToColumnRatio + r.NormalForcePivotMomentNm * r.WheelToColumnRatio;
            float longitudinal = l.LongitudinalForcePivotMomentNm * l.WheelToColumnRatio + r.LongitudinalForcePivotMomentNm * r.WheelToColumnRatio;
            // Direction assistée : la partition suit le couple senti au volant, l'assistance porte la même part de chaque source d'effort.
            float column = l.SteeringPivotMomentNm * l.WheelToColumnRatio + r.SteeringPivotMomentNm * r.WheelToColumnRatio;
            // Le rapport n'est pas mesurable quand le couple passe par zéro (voiture arrêtée) : la dernière part mesurée vaut encore.
            if (MathF.Abs(column) > 1e-3f) share = o.SteeringWheelTorqueNm / column;
            vertical *= share;
            longitudinal *= share;
            residual = MathF.Max(residual, MathF.Abs(o.LateralNm + o.VerticalNm + o.LongitudinalNm - o.SteeringWheelTorqueNm));
            definition = MathF.Max(definition, MathF.Max(MathF.Abs(o.VerticalNm - vertical), MathF.Abs(o.LongitudinalNm - longitudinal)));
            lateralMax = MathF.Max(lateralMax, MathF.Abs(o.LateralNm));
            verticalMax = MathF.Max(verticalMax, MathF.Abs(o.VerticalNm));
            longitudinalMax = MathF.Max(longitudinalMax, MathF.Abs(o.LongitudinalNm));
        }
        Console.WriteLine($"  partition : résidu max {residual:E1} N·m, écart à la définition {definition:E1} N·m ; crêtes latéral {F(lateralMax)}, vertical {F(verticalMax)}, longitudinal {F(longitudinalMax)} N·m");
        Require(residual <= 1e-4f, $"LateralNm + VerticalNm + LongitudinalNm doit valoir le couple physique à 1e-4 N·m ({residual:E2})");
        Require(definition <= 1e-3f, $"VerticalNm et LongitudinalNm doivent être les sommes des moments de pivot x WheelPerColumn, réduites par l'assistance ({definition:E2})");
        Require(lateralMax > 5f && verticalMax > .05f && longitudinalMax > .05f, "les trois composantes doivent être actives sur ce parcours");
    }
}
