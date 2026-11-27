using System.Numerics;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 07, Prompt 02. Report mode (no assertion except finite values): the shipped force feedback (A) against the
/// "physics only" reference (B: physical shares at 1, flat-spot gain at 1, front saturation, rear slip, slip vibration, ABS gain and
/// low-band lead at 0, processor damping, inertia and friction at 0), per manoeuvre. It fixes the targets of Prompts 03 to 05.
/// Results go to the console and to artifacts/ffb-physique-pure/reference-rapport.txt.
/// </summary>
internal sealed partial class FfbPhysicsScenarios
{
    private static readonly ForceFeedbackSettings ShippedFfb = new() { GainRampSeconds = 0f };
    private static readonly ForceFeedbackSettings PhysicsOnlyFfb = new()
    {
        GainRampSeconds = 0f, FrontSaturationGain = 0f, RearSlipGain = 0f, LongitudinalSlipGain = 0f, AbsGain = 0f,
        LowBandLeadSeconds = 0f, DampingLowSpeedNmsPerRad = 0f, DampingHighSpeedNmsPerRad = 0f, RearSlipDampingRelease = 0f,
        InertiaKgM2 = 0f, FrictionNm = 0f,
    };

    /// <summary>
    /// Physical shares at 1 and flat-spot gain at 1. The steering mechanics of the manifest (<c>physics.steering.system</c>) are
    /// removed for the report (a pure column torque) and kept with <paramref name="mechanics"/>.
    /// </summary>
    private static VehicleSpecs PhysicsOnlySpecs(VehicleSpecs specs, bool mechanics = false)
    {
        specs = WithShares(specs, 1f, 1f);
        SteeringSpecs steering = specs.Steering!.Value;
        specs.Steering = steering with { Cues = steering.Cues with { RoadFlatSpotGain = 1f }, System = mechanics ? steering.System : new() };
        return specs;
    }

    private T Variant<T>(bool physicsOnly, Func<VehicleSpecs, T> measure)
    {
        Trial.SettingsOverride = physicsOnly ? PhysicsOnlyFfb : ShippedFfb;
        try { return measure(physicsOnly ? PhysicsOnlySpecs(vehicle) : vehicle); }
        finally { Trial.SettingsOverride = null; }
    }

    /// <summary>Accumulates the RMS and peak of the signal above an 8 Hz one-pole low-pass (detail band, N·m at the motor).</summary>
    private sealed class Detail(float dt)
    {
        private readonly float _k = 1f - MathF.Exp(-2f * MathF.PI * 8f * dt);
        private float _low; private bool _primed; private double _sum; private int _count;
        public float Peak;
        public void Add(float value)
        {
            if (!float.IsFinite(value)) throw new InvalidOperationException("consigne non finie");
            if (!_primed) { _low = value; _primed = true; }
            _low += (value - _low) * _k;
            float high = value - _low;
            _sum += high * high; _count++; Peak = MathF.Max(Peak, MathF.Abs(high));
        }
        public float Rms => _count == 0 ? 0f : MathF.Sqrt((float)(_sum / _count));
    }

    private (float Light, float Peak) _refFront;
    private (float Mixed, float Physical) _refRear;
    private float _refKerb;
    private (float Rms, float Depth) _refFlat;

    public void PhysicsOnlyReferenceReport()
    {
        List<string> lines = ["manoeuvre;grandeur;actuel;physique_seule;unite"];
        void Row(string maneuver, string quantity, float a, float b, string unit)
        {
            string line = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{maneuver};{quantity};{a:F3};{b:F3};{unit}");
            lines.Add(line);
            Console.WriteLine("  " + line);
        }

        // 1. Front lightening: mixed torque at 98 % of the peak front lateral force, as a fraction of its maximum.
        foreach (bool pure in new[] { false, true })
        {
            (float Light, float Peak) r = Variant(pure, specs =>
            {
                List<RampSample> ramp = RampToLimit(specs, 24f, 11.5f, pure ? "ref_allegement_B" : "ref_allegement_A");
                float fy = ramp.Max(x => x.FrontForce), peak = ramp.Max(x => x.Mixed);
                int i = Math.Max(0, ramp.FindIndex(x => x.FrontForce >= .98f * fy));
                return (ramp[i].Mixed / peak, peak);
            });
            if (!pure) _refFront = r;
            else
            {
                Row("allègement avant", "couple à 98 % du pic latéral / maximum", _refFront.Light * 100f, r.Light * 100f, "%");
                Row("allègement avant", "maximum du couple mélangé", _refFront.Peak, r.Peak, "N·m moteur");
            }
        }

        // 2. Rear breakaway: rise of the mixed torque (and of the physical alignment) 300 ms after +1 degree of rear slip.
        foreach (bool pure in new[] { false, true })
        {
            (float Mixed, float Physical) r = Variant(pure, RearBreakaway);
            if (!pure) _refRear = r;
            else
            {
                Row("décrochage arrière", "rappel mélangé 300 ms après +1°", _refRear.Mixed, r.Mixed, "N·m moteur");
                Row("décrochage arrière", "rappel physique (alignement)", _refRear.Physical, r.Physical, "N·m volant");
            }
        }

        // 3. Lock-up and ABS (level 8) from 160 km/h: detail band of the setpoint above 8 Hz.
        foreach ((string name, int level) in new[] { ("blocage", 0), ("ABS niveau 8", 8) })
        {
            (float Rms, float Peak) a = default;
            foreach (bool pure in new[] { false, true })
            {
                (float Rms, float Peak) r = Variant(pure, specs =>
                {
                    specs = WithoutSyntheticRoughness(specs);
                    Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), $"ref_{level}_{pure}", trace, Dt, Hz);
                    trial.Accelerate(160f / 3.6f, timeoutSeconds: 90f, gear: 4);
                    Detail detail = new(Dt);
                    for (int tick = 0; tick < 30 * Hz && trial.Speed > 20f / 3.6f; tick++)
                    {
                        trial.Step(new DriverInputs { RequestedGear = 4, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = level } });
                        detail.Add(trial.Mixed.BeforeLimitNm.GetValueOrDefault());
                    }
                    return (detail.Rms, detail.Peak);
                });
                if (!pure) a = r;
                else
                {
                    Row(name, "bande haute RMS", a.Rms, r.Rms, "N·m moteur");
                    Row(name, "bande haute crête", a.Peak, r.Peak, "N·m moteur");
                }
            }
        }

        // 4. Kerb (7 cm ridge) at 9 m/s: peak of the change of the mixed torque against the flat road.
        foreach (bool pure in new[] { false, true })
        {
            float peak = Variant(pure, specs => KerbPeak(specs, pure));
            if (!pure) _refKerb = peak;
            else Row("vibreur (arête 7 cm, 9 m/s)", "pic de variation du couple mélangé", _refKerb, peak, "N·m moteur");
        }

        // 5. Front flat spot: lock-up from 180 km/h then a straight line at 150 km/h, detail band of the setpoint.
        foreach (bool pure in new[] { false, true })
        {
            (float Rms, float Depth) r = Variant(pure, FlatSpotCruise);
            if (!pure) _refFlat = r;
            else
            {
                Row("plat de pneu avant", "bande haute RMS à 150 km/h", _refFlat.Rms, r.Rms, "N·m moteur");
                Row("plat de pneu avant", "profondeur", _refFlat.Depth, r.Depth, "mm");
            }
        }

        // 6. Released wheel at 50 / 150 / 243 km/h (wheel inertia 0,035 kg·m², as in ReleasedWheelStability).
        foreach (float kmh in new[] { 50f, 150f, 243f })
        {
            (float Early, float Late, float Speed, float Reached) a = default;
            foreach (bool pure in new[] { false, true })
            {
                (float Early, float Late, float Speed, float Reached) r = Variant(pure, specs => ReleasedWheel(specs, kmh));
                if (!pure) a = r;
                else
                {
                    Row($"volant lâché {r.Reached:F0} km/h", "amplitude après 5 s", a.Late, r.Late, "rad");
                    Row($"volant lâché {r.Reached:F0} km/h", "vitesse angulaire après 5 s", a.Speed, r.Speed, "rad/s");
                    Row($"volant lâché {r.Reached:F0} km/h", "amplitude des 2 premières s", a.Early, r.Early, "rad");
                }
            }
        }

        // 7. Corner entry: step of the steering wheel at 30 m/s, time for the front tyre aligning moment Mz to reach 90 % of its value
        //    at 1 s, and its overshoot (plan 07, Prompt 09: effect of the lateral carcass and of the camber on the rise of Mz).
        foreach (bool pure in new[] { false, true })
        {
            (float Rise, float Overshoot) r = Variant(pure, CornerEntryRise);
            Row("entrée en virage (échelon de volant, 30 m/s)", "délai de 90 % de la montée de Mz avant", r.Rise, r.Rise, "ms");
            Row("entrée en virage (échelon de volant, 30 m/s)", "dépassement de Mz avant / valeur à 1 s", r.Overshoot, r.Overshoot, "%");
            break;
        }

        string directory = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "artifacts", "ffb-physique-pure");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllLines(Path.Combine(directory, "reference-rapport.txt"), lines);
        }
        catch (IOException) { }
    }

    private (float Rise, float Overshoot) CornerEntryRise(VehicleSpecs source)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(source);
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "ref_entree_virage", trace, Dt, Hz);
        const float target = 30f;
        trial.Accelerate(target, gear: 4, timeoutSeconds: 90f);
        DriverInputs Hold(float angle) => new() { RequestedGear = 4, SteeringWheelAngleRad = angle, Throttle = Math.Clamp(.3f + .1f * (target - trial.Speed), 0f, 1f) };
        for (int tick = 0; tick < Hz / 2; tick++) trial.Step(Hold(0f));
        float before = trial.Telemetry.FrontLeft.AligningMomentNm + trial.Telemetry.FrontRight.AligningMomentNm;
        int samples = 2 * Hz;
        float[] torque = new float[samples];
        for (int tick = 0; tick < samples; tick++)
        {
            trial.Step(Hold(.4f));
            torque[tick] = trial.Telemetry.FrontLeft.AligningMomentNm + trial.Telemetry.FrontRight.AligningMomentNm;
        }
        int from = (int)(.95f * Hz), to = (int)(1.05f * Hz);
        float reference = 0f; for (int i = 0; i < samples; i++) torque[i] = MathF.Abs(torque[i] - before);
        for (int i = from; i < to; i++) reference += torque[i] / (to - from);
        int reached = Array.FindIndex(torque, x => x >= .9f * reference);
        float peak = torque.Take((int)(1.5f * Hz)).Max();
        float low = torque.Skip(3).Take((int)(.3f * Hz)).Min();
        Console.WriteLine($"    Mz avant: premier échantillon {torque[0]:F1}, 90 % à l'échantillon {reached}, creux après le pic {low:F1}, valeur à 1 s {reference:F1} N·m");
        return (reached * 1000f / Hz, (peak / reference - 1f) * 100f);
    }

    private (float Mixed, float Physical) RearBreakaway(VehicleSpecs source)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(source);
        specs.TractionControl = null;
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "ref_decrochage", trace, Dt, Hz);
        trial.Accelerate(9f, gear: 1);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 20f);
        float steering = 0f, throttle = 0f;
        int settle = 5 * Hz, averaged = Hz;
        for (int tick = 0; tick < settle; tick++)
        {
            CircleStep(trial, center, 20f, 9f, 1f, 1);
            if (tick < settle - averaged) continue;
            steering += trial.Command.SteeringWheelAngleRad / averaged; throttle += trial.Command.Throttle / averaged;
        }
        DriverInputs Hold(float t) => new() { RequestedGear = 1, SteeringWheelAngleRad = steering, Throttle = t };
        float baseAlign = 0f, baseMixed = 0f, baseRear = 0f;
        int baseline = Hz / 4;
        for (int tick = 0; tick < baseline; tick++)
        {
            trial.Step(Hold(throttle));
            baseAlign += trial.Frame.ForceFeedback.GetValueOrDefault().AlignmentNm / baseline;
            baseMixed += trial.Mixed.BeforeLimitNm.GetValueOrDefault() / baseline;
            baseRear += RearSlipDeg(trial, 1f) / baseline;
        }
        float physical = 0f, mixed = 0f, crossedAt = -1f;
        for (int tick = 0; tick < 3 * Hz / 2; tick++)
        {
            trial.Step(Hold(1f));
            if (crossedAt < 0f && RearSlipDeg(trial, 1f) - baseRear >= 1f) crossedAt = tick * 1000f / Hz;
            if (crossedAt < 0f) continue;
            physical = MathF.Max(physical, -(trial.Frame.ForceFeedback.GetValueOrDefault().AlignmentNm - baseAlign));
            mixed = MathF.Max(mixed, -(trial.Mixed.BeforeLimitNm.GetValueOrDefault() - baseMixed));
            if (tick * 1000f / Hz - crossedAt >= 300f) break;
        }
        return (mixed, physical);
    }

    private float KerbPeak(VehicleSpecs source, bool pure)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(source);
        ITrackQuery flat = new FlatTrack(SurfaceType.TarmacDry);
        VehicleSpawn spawn = StaticSpawn(in specs);
        Trial baseline = new(specs, flat, spawn, "", null, Dt, Hz), actual = new(specs, flat, spawn, $"ref_vibreur_{pure}", null, Dt, Hz);
        baseline.Accelerate(9f, 6f); actual.Accelerate(9f, 6f);
        float featureX = baseline.Frame.State.PositionMeters.X + specs.FrontAxleOffsetMeters + 2f;
        actual.SetTrack(TriangulatedStrip(featureX, [(-.25f, 0f), (0f, 0f), (.045f, .07f), (.4f, .07f), (.85f, 0f)], true, false));
        DriverInputs command = new() { RequestedGear = 1, Clutch = 1f };
        float peak = 0f;
        for (int i = 0; i < (int)(.58f / Dt); i++)
        {
            baseline.Step(in command, Dt); actual.Step(in command, Dt);
            peak = MathF.Max(peak, MathF.Abs(actual.Mixed.BeforeLimitNm.GetValueOrDefault() - baseline.Mixed.BeforeLimitNm.GetValueOrDefault()));
        }
        return peak;
    }

    private (float Rms, float Depth) FlatSpotCruise(VehicleSpecs source)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(source);
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "ref_plat", trace, Dt, Hz);
        trial.Accelerate(180f / 3.6f, timeoutSeconds: 90f, gear: 4);
        for (int tick = 0; tick < (int)(.8f * Hz); tick++)
            trial.Step(new DriverInputs { RequestedGear = 4, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } });
        const float target = 150f / 3.6f;
        Detail detail = new(Dt);
        float depth = 0f;
        for (int tick = 0; tick < 4 * Hz; tick++)
        {
            Vector3 heading = Vector3.Transform(Vector3.UnitX, trial.Frame.State.Orientation);
            float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -trial.Frame.State.PositionMeters.Y;
            trial.Step(new DriverInputs { RequestedGear = 4, SteeringWheelAngleRad = steer * specs.SteeringRatio, Throttle = Math.Clamp(.3f + .3f * (target - trial.Speed), 0f, 1f) });
            if (tick < 2 * Hz) continue;
            detail.Add(trial.Mixed.BeforeLimitNm.GetValueOrDefault());
            depth = MathF.Max(depth, MathF.Max(trial.Telemetry.FrontLeft.FlatSpotDepthMeters, trial.Telemetry.FrontRight.FlatSpotDepthMeters) * 1e3f);
        }
        return (detail.Rms, depth);
    }

    private (float Early, float Late, float Speed, float Reached) ReleasedWheel(VehicleSpecs source, float speedKmh)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(source);
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), $"ref_lache_{speedKmh:F0}", trace, Dt, Hz);
        int gear = speedKmh > 200f ? 6 : speedKmh > 100f ? 4 : 2;
        float target = MathF.Min(speedKmh / 3.6f, 67.5f);
        trial.Accelerate(target, gear: gear, timeoutSeconds: 150f);
        target = trial.Speed;
        const float inertia = .035f;
        float angle = MathF.Min(.6f, .6f * 13.9f / MathF.Max(target, 13.9f) * 1.5f), omega = 0f, early = 0f, late = 0f, lateSpeed = 0f;
        for (int tick = 0; tick < 8 * Hz; tick++)
        {
            trial.Step(new DriverInputs { RequestedGear = gear, Throttle = Math.Clamp(.3f + .1f * (target - trial.Speed), 0f, 1f), SteeringWheelAngleRad = angle });
            omega += trial.Mixed.ProcessedTorqueNm.GetValueOrDefault() / inertia * Dt;
            angle += omega * Dt;
            float t = tick * Dt;
            if (!float.IsFinite(angle)) throw new InvalidOperationException("volant lâché : angle non fini");
            if (t < 2f) early = MathF.Max(early, MathF.Abs(angle));
            if (t >= 5f) { late = MathF.Max(late, MathF.Abs(angle)); lateSpeed = MathF.Max(lateSpeed, MathF.Abs(omega)); }
        }
        return (early, late, lateSpeed, target * 3.6f);
    }
}
