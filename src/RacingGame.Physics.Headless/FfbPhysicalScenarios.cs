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

    private readonly record struct RampSample(float AlphaDeg, float Align, float Saturation, float Mixed, float FrontForce, float Utilization);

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
            float utilization = MathF.Max(fl.GripUtilization, fr.GripUtilization);
            samples.Add(new RampSample((fl.SlipAngleRadians + fr.SlipAngleRadians) * .5f * 180f / MathF.PI, MathF.Abs(o.AlignmentNm), o.FrontSaturationNm,
                MathF.Abs(trial.Mixed.BeforeLimitNm.GetValueOrDefault()), MathF.Abs(fl.LateralForceNewtons) + MathF.Abs(fr.LateralForceNewtons), utilization));
            if (utilization >= .985f && ++limited >= Hz / 2) break;
        }
        return samples;
    }

    /// <summary>
    /// A/B on the front aligning torque as the front slip angle rises to the limit. A: synthetic front saturation kept; B: removed. The
    /// physical alignment Mz must be identical in both (the share only touches the published component), peak before the lateral force
    /// and fall toward the limit; the lightening of the mixed torque measured with and without the synthetic component is printed.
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
        float MixedAtFy(List<RampSample> r) { int i = r.FindIndex(x => x.FrontForce >= .98f * s.Fy); return r[Math.Max(0, i)].Mixed; }
        float peakA = ra.Max(x => x.Mixed), peakB = rb.Max(x => x.Mixed);
        float lightA = MixedAtFy(ra) / peakA, lightB = MixedAtFy(rb) / peakB;
        float satPeak = ra.Max(x => MathF.Abs(x.Saturation));
        Console.WriteLine($"  Mz(α) avant : pic d’alignement {F(s.Mz)} N·m à {F(MathF.Abs(s.AlphaAtMz))}°, pic d’effort latéral {F(s.Fy, "F0")} N à {F(MathF.Abs(s.AlphaAtFy))}° (alignement {F(s.MzAtFy / s.Mz, "P0")} du pic) ; " +
            $"couple mélangé à 98 % du pic d’effort : A {F(lightA, "P0")} / B {F(lightB, "P0")} du maximum (maxima {F(peakA)} / {F(peakB)} N·m, composante de saturation jusqu’à {F(satPeak)} N·m)");
        Require(MathF.Abs(s.AlphaAtMz) < MathF.Abs(s.AlphaAtFy) && s.MzAtFy < .9f * s.Mz,
            $"l’alignement physique doit culminer avant le pic d’effort latéral et baisser d’au moins 10 % ({F(s.MzAtFy / s.Mz, "P0")} du pic)");
        Require(satPeak > 5f && rb.All(x => x.Saturation == 0f), "B : la composante de saturation doit être nulle, A : active");
        // Guards around the measured values of the Porsche (A 38 %, B 88 %): the physics alone lightens the wheel by about 12 % at the front peak.
        Require(lightA <= .5f && lightB is >= .75f and <= .95f, $"couple mélangé à 98 % du pic d’effort : A {lightA:P0} (attendu <= 50 %), B {lightB:P0} (attendu 75 à 95 %)");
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
