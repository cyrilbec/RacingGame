using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Force feedback in pure physics (lot S5 of the tire-physics plan): A/B of the aligning torque Mz(alpha) and of the spontaneous
/// counter-steer with the synthetic front-saturation and rear-breakaway components kept (A, shares at 0) or removed (B, shares at 1).
/// </summary>
internal sealed partial class FfbPhysicsScenarios
{
    private static string F(float value, string format = "F2") => value.ToString(format, CultureInfo.InvariantCulture);

    private static VehicleSpecs WithShares(VehicleSpecs specs, float front, float rear)
    {
        SteeringSpecs steering = specs.Steering!.Value;
        specs.Steering = steering with { Cues = steering.Cues with { FrontSaturationPhysicalShare = front, RearSlipPhysicalShare = rear } };
        return specs;
    }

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

    private readonly record struct RampSample(float AlphaDeg, float Align, float Saturation, float Mixed, float FrontForce, float Utilization, float TireMz, float Lever, float MzPivot);

    /// <summary>Constant radius with a rising speed until the front tires stay at their limit: one sample per step after the settling time.</summary>
    private List<RampSample> RampToLimit(VehicleSpecs specs, float radius, float speed, string name)
    {
        Trial trial = new(WithoutSyntheticRoughness(specs), new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), name, trace, Dt, Hz);
        trial.Accelerate(speed, gear: 1);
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
            float direction = MathF.Sign(fl.LateralForcePivotMomentNm + fr.LateralForcePivotMomentNm);
            samples.Add(new RampSample((fl.SlipAngleRadians + fr.SlipAngleRadians) * .5f * 180f / MathF.PI, MathF.Abs(o.AlignmentNm), o.FrontSaturationNm,
                MathF.Abs(trial.Mixed.BeforeLimitNm.GetValueOrDefault()), MathF.Abs(fl.LateralForceNewtons) + MathF.Abs(fr.LateralForceNewtons), utilization,
                MathF.Abs(fl.AligningMomentNm + fr.AligningMomentNm),
                direction * (fl.LateralForcePivotMomentNm + fr.LateralForcePivotMomentNm + fl.NormalForcePivotMomentNm + fr.NormalForcePivotMomentNm),
                direction * (fl.RollingAligningPivotMomentNm + fr.RollingAligningPivotMomentNm)));
            if (utilization >= .985f && ++limited >= Hz / 2) break;
        }
        return samples;
    }

    // Reference Mz(alpha) of a racing slick, normalized (plan 07, Prompt 04; sources and reading in docs/force-feedback.md, "Courbe de référence Mz(α)"):
    // the aligning torque peaks at 0.38 to 0.55 of the slip angle of the lateral force peak, and falls to between -0.10 and 0.35 of its own
    // peak at that angle (the pneumatic trail is spent; it does not stay at its zero-slip value).
    private const float RefMzPeakAngleMin = .38f, RefMzPeakAngleMax = .55f, RefMzAtFyPeakMin = -.10f, RefMzAtFyPeakMax = .40f;

    /// <summary>
    /// A/B on the front aligning torque as the front slip angle rises to the limit (stopped by the saturation of the axle, not of the first
    /// wheel). A: synthetic front saturation kept; B: removed. The physical alignment Mz must be identical in both (the share only touches the
    /// published component). The tire Mz(alpha) must follow the reference band of a racing slick, and the physical column torque alone must
    /// lighten at the lateral force peak by the amount that band gives with the car's own lever (lateral force times mechanical trail).
    /// </summary>
    public void AlignmentTorqueAB()
    {
        VehicleSpecs a = WithShares(vehicle, 0f, 0f), b = WithShares(vehicle, 1f, 1f);
        List<RampSample> ra = RampToLimit(a, 24f, 11.5f, "mz_alpha_A"), rb = RampToLimit(b, 24f, 11.5f, "mz_alpha_B");
        Require(ra.Count == rb.Count && ra.Count > Hz, "A et B doivent suivre la même trajectoire (la part ne touche que la composante publiée)");
        float worstDifference = 0f;
        for (int i = 0; i < ra.Count; i++) worstDifference = MathF.Max(worstDifference, MathF.Abs(ra[i].Align - rb[i].Align) + MathF.Abs(ra[i].AlphaDeg - rb[i].AlphaDeg));
        Require(worstDifference == 0f, $"l’alignement physique et la dérive doivent être identiques en A et B ({worstDifference:G3})");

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
        float MixedAtFy(List<RampSample> r) => r[peakIndex].Mixed;
        float peakA = ra.Max(x => x.Mixed), peakB = rb.Max(x => x.Mixed);
        float lightA = MixedAtFy(ra) / peakA, lightB = MixedAtFy(rb) / peakB;
        float satPeak = ra.Max(x => MathF.Abs(x.Saturation));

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
            $"couple mélangé à 98 % du pic d’effort : A {F(lightA, "P0")} / B {F(lightB, "P0")} du maximum (maxima {F(peakA)} / {F(peakB)} N·m, composante de saturation jusqu’à {F(satPeak)} N·m)");
        Console.WriteLine($"  Mz(α) du pneu avant : pic {F(tireMzPeak, "F0")} N·m à {F(MathF.Abs(ra[tireMzIndex].AlphaDeg))}° = {F(mzAngleRatio)} de l’angle du pic d’effort ({F(fyAngle)}°), {F(mzAtFy, "P0")} du pic à cet angle ; " +
            $"couple de colonne physique à 98 % du pic d’effort {F(columnRatio, "P0")} du maximum (seuils de la courbe de référence {F(columnLow, "P0")} à {F(columnHigh, "P0")})");
        Require(MathF.Abs(s.AlphaAtMz) < MathF.Abs(s.AlphaAtFy) && s.MzAtFy < .9f * s.Mz,
            $"l’alignement physique doit culminer avant le pic d’effort latéral et baisser d’au moins 10 % ({F(s.MzAtFy / s.Mz, "P0")} du pic)");
        Require(satPeak > 5f && rb.All(x => x.Saturation == 0f), "B : la composante de saturation doit être nulle, A : active");
        Require(vehicle.TarmacDryProfile.PeakSlipAngleLoadExponent == .3f && vehicle.TarmacDryProfile.PneumaticTrail is { DecayExponent: 3f },
            "la Porsche sèche doit porter l’exposant de charge 0,3 de l’angle de saturation et la chute de chasse (exposant de décroissance 3)");
        Require(fyAngle >= 6f, $"la rampe doit aller jusqu’à la saturation de l’axe avant (pic d’effort à {F(fyAngle)}°, attendu 6° ou plus : la première roue saturée ne l’arrête pas)");
        Require(mzAngleRatio is >= RefMzPeakAngleMin and <= RefMzPeakAngleMax,
            $"Mz(α) du pneu doit culminer à {RefMzPeakAngleMin:P0} à {RefMzPeakAngleMax:P0} de l’angle du pic d’effort, courbe de référence ({mzAngleRatio:P0})");
        Require(mzAtFy is >= RefMzAtFyPeakMin and <= RefMzAtFyPeakMax,
            $"Mz(α) du pneu doit tomber à {RefMzAtFyPeakMin:P0} à {RefMzAtFyPeakMax:P0} de son pic à l’angle du pic d’effort ({mzAtFy:P0})");
        Require(columnRatio >= columnLow - .005f && columnRatio <= columnHigh + .005f,
            $"couple de colonne physique à 98 % du pic d’effort : {columnRatio:P0}, attendu {columnLow:P0} à {columnHigh:P0} d’après la courbe de référence");
        // Mixed torque: A keeps the guard (the synthetic front saturation lightens by itself until Prompt 06); B, the physics alone, follows the
        // threshold of the reference curve with a margin for the road and the mechanics of the setpoint (the mixed torque is not the pure column sum).
        Require(lightA <= .5f && lightB >= columnLow - .05f && lightB <= columnHigh + .05f,
            $"couple mélangé à 98 % du pic d’effort : A {lightA:P0} (attendu <= 50 %), B {lightB:P0} (attendu {columnLow - .05f:P0} à {columnHigh + .05f:P0})");
    }

    /// <summary>
    /// Spontaneous counter-steer: power-on oversteer in a 20 m circle. With the synthetic rear pull removed (B), +1 degree of rear slip
    /// must still move the physical alignment torque toward counter-steer; A adds the synthetic pull on top.
    /// </summary>
    public void SpontaneousCounterSteer(float direction)
    {
        string side = direction > 0f ? "gauche" : "droite";
        (float Physical, float Mixed, float Cue, float Time) Measure(float share)
        {
            VehicleSpecs specs = WithShares(WithoutSyntheticRoughness(vehicle), 0f, share);
            specs.TractionControl = null;
            Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), $"contre_braquage_{side}_{share:F0}", trace, Dt, Hz);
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
            float baseAlign = 0f, baseMixed = 0f, baseRear = 0f;
            int baseline = Hz / 4;
            for (int tick = 0; tick < baseline; tick++)
            {
                trial.Step(Hold(heldThrottle));
                baseAlign += trial.Frame.ForceFeedback.GetValueOrDefault().AlignmentNm / baseline;
                baseMixed += trial.Mixed.BeforeLimitNm.GetValueOrDefault() / baseline;
                baseRear += RearSlipDeg(trial, direction) / baseline;
            }
            float physical = 0f, mixed = 0f, cue = 0f, crossedAt = -1f;
            for (int tick = 0; tick < 3 * Hz / 2; tick++)
            {
                trial.Step(Hold(1f));
                if (crossedAt < 0f && RearSlipDeg(trial, direction) - baseRear >= 1f) crossedAt = tick * 1000f / Hz;
                if (crossedAt < 0f) continue;
                // Positive pulls toward counter-steer, which is opposite to the turning direction. Window: 300 ms after +1 degree.
                physical = MathF.Max(physical, -direction * (trial.Frame.ForceFeedback.GetValueOrDefault().AlignmentNm - baseAlign));
                mixed = MathF.Max(mixed, -direction * (trial.Mixed.BeforeLimitNm.GetValueOrDefault() - baseMixed));
                cue = MathF.Max(cue, -direction * trial.Frame.ForceFeedback.GetValueOrDefault().RearSlipNm);
                if (tick * 1000f / Hz - crossedAt >= 300f) break;
            }
            return (physical, mixed, cue, crossedAt);
        }

        var a = Measure(0f);
        var b = Measure(1f);
        Console.WriteLine($"  contre-braquage spontané {side} : +1° de dérive arrière à {F(a.Time, "F0")} ms ; 300 ms après, rappel de l’alignement physique {F(a.Physical)} N·m, " +
            $"du mélange A {F(a.Mixed)} / B {F(b.Mixed)} N·m, composante synthétique A {F(a.Cue)} / B {F(b.Cue)} N·m");
        Require(a.Time >= 0f && b.Time >= 0f, $"{side} : l’arrière ne gagne pas 1° de dérive");
        Require(b.Cue == 0f && a.Cue > 0f, $"{side} : la composante arrière doit être nulle en B et active en A");
        Require(MathF.Abs(a.Physical - b.Physical) < 1e-3f + .02f * a.Physical, $"{side} : l’alignement physique doit être le même en A et B ({F(a.Physical)} / {F(b.Physical)} N·m)");
        // Guard around the measured value of the Porsche (19,5 N·m of physical alignment pull 300 ms after +1 degree).
        Require(b.Physical >= 10f && b.Mixed >= 2f, $"{side} : l’alignement physique seul doit déjà tirer vers le contre-braquage ({F(b.Physical)} N·m physiques, {F(b.Mixed)} N·m au mélange ; attendu 10 et 2)");
    }

    /// <summary>Shares at 0 leave every published component unchanged; 1 zeroes the synthetic ones; in between they scale linearly.</summary>
    public void PhysicalShareNeutrality()
    {
        ForceFeedbackOutput Last(VehicleSpecs specs, out float sumSat, out float sumRear)
        {
            Trial trial = new(WithoutSyntheticRoughness(specs), new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "parts_neutralite", trace, Dt, Hz);
            trial.Accelerate(16f, gear: 2);
            sumSat = sumRear = 0f;
            for (int tick = 0; tick < 3 * Hz; tick++)
            {
                float t = tick / (float)Hz;
                trial.Step(new DriverInputs { RequestedGear = 2, Throttle = t < 1.5f ? .55f : 1f, SteeringWheelAngleRad = Math.Min(1f, t / 1.5f) * 1.1f });
                ForceFeedbackOutput o = trial.Frame.ForceFeedback.GetValueOrDefault();
                sumSat += o.FrontSaturationNm; sumRear += o.RearSlipNm;
            }
            return trial.Frame.ForceFeedback.GetValueOrDefault();
        }
        ForceFeedbackOutput shipped = Last(vehicle, out float shippedSat, out float shippedRear);
        ForceFeedbackOutput zero = Last(WithShares(vehicle, 0f, 0f), out float zeroSat, out float zeroRear);
        ForceFeedbackOutput half = Last(WithShares(vehicle, .5f, .5f), out float halfSat, out float halfRear);
        ForceFeedbackOutput full = Last(WithShares(vehicle, 1f, 1f), out float fullSat, out float fullRear);
        Console.WriteLine($"  parts physiques : saturation avant cumulée {F(shippedSat)} (défaut) / {F(halfSat)} (0,5) / {F(fullSat)} (1), décrochage arrière {F(shippedRear)} / {F(halfRear)} / {F(fullRear)}");
        Require(vehicle.Steering!.Value.Cues.FrontSaturationPhysicalShare == 0f && vehicle.Steering!.Value.Cues.RearSlipPhysicalShare == 0f, "la Porsche garde les deux parts à 0");
        Require(shipped.FrontSaturationNm == zero.FrontSaturationNm && shipped.RearSlipNm == zero.RearSlipNm && shipped.AlignmentNm == zero.AlignmentNm &&
            shipped.SteeringWheelTorqueNm == zero.SteeringWheelTorqueNm && shippedSat == zeroSat && shippedRear == zeroRear,
            "parts à 0 : composantes identiques au bit près");
        Require(shipped.FrontSaturation01 == full.FrontSaturation01 && shipped.RearSlipActivation01 == full.RearSlipActivation01 &&
            shipped.AlignmentNm == full.AlignmentNm && shipped.SteeringWheelTorqueNm == full.SteeringWheelTorqueNm,
            "les indices d’activation, l’alignement et le couple physique ne dépendent pas des parts");
        Require(fullSat == 0f && fullRear == 0f && MathF.Abs(shippedSat) > 1f, "parts à 1 : composantes synthétiques nulles (défaut actif)");
        Require(MathF.Abs(halfSat - .5f * shippedSat) <= 1e-3f * MathF.Abs(shippedSat) + 1e-4f &&
            MathF.Abs(halfRear - .5f * shippedRear) <= 1e-3f * MathF.Abs(shippedRear) + 1e-4f, "parts à 0,5 : moitié de la composante");
        foreach (float bad in new[] { -.1f, 1.1f, float.NaN })
        {
            SteeringSpecs steering = vehicle.Steering!.Value;
            Require(!(steering.Cues with { FrontSaturationPhysicalShare = bad }).IsValid && !(steering.Cues with { RearSlipPhysicalShare = bad }).IsValid,
                "une part hors de 0 à 1 doit être refusée");
        }
    }
}
