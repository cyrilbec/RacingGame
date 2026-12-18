using RacingGame.ForceFeedback;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

public sealed partial class FfbPhysicsScenarios
{
    public void DeliveryReport(string id)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        SteeringSystemSpecs mechanics = specs.Steering?.System ?? throw new InvalidOperationException("Missing steering mechanics");
        ForceFeedbackSettings defaults = new(GainRampSeconds: 0f);
        var settings = defaults with { NominalGain = specs.Cockpit?.SteeringWeight ?? defaults.NominalGain };
        foreach (string mode in new[] { "release50", "release150", "reverse", "brake", "kerb" })
        {
            Trial t = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), mode, trace, Dt, Hz,
                tires: TireStartConditions.Optimal(in specs, 20f));
            int gear = mode == "release150" ? 4 : mode == "kerb" ? 1 : 2;
            float speed = mode switch { "release50" => 50f / 3.6f, "release150" => 150f / 3.6f, "kerb" => 9f, _ => 22f };
            if (id == "indycar_2026_road")
            {
                gear = speed > 33f ? 2 : 1;
                t.AccelerateStaged(speed, gear, timeoutSeconds: 35f);
            }
            else t.Accelerate(speed, gear: gear, timeoutSeconds: 35f);
            var active = new ForceFeedbackProcessor(settings, 100, new SimulationRate(Hz), mechanics);
            var control = new ForceFeedbackProcessor(settings, 100, new SimulationRate(Hz), mechanics with { FrictionNm = 0f });
            SimulatedForceFeedbackOutput output = new(), reference = new();
            float raw = 0f, request = 0f, sent = 0f, friction = 0f, late = 0f, age = 0f;
            int saturated = 0;
            long tick = 0;
            float Measure(bool record)
            {
                tick++;
                long stamp = tick * System.Diagnostics.Stopwatch.Frequency / Hz;
                var physical = t.Frame.ForceFeedback!.Value;
                var sample = SteeringTorqueSample.From(in physical, 1, tick, stamp, 0f, t.Command.SteeringWheelAngleRad);
                var a = active.Update(sample, 1, true, stamp, output);
                var b = control.Update(sample, 1, true, stamp, reference);
                if (!record) return 0f;
                float cmd = a.BeforeLimitNm!.Value, actual = a.SentNormalized!.Value * settings.ReferenceTorqueNm;
                float dry = MathF.Abs(cmd - b.BeforeLimitNm!.Value);
                if (!(MathF.Abs(cmd - settings.NominalGain * t.Torque - a.SteeringSystemNm!.Value) <= .001f &&
                      MathF.Abs(actual - Math.Clamp(cmd, -settings.CeilingNm, settings.CeilingNm)) <= .001f &&
                      dry <= mechanics.FrictionNm + .001f && a.Tick == tick && a.MissedSamples == 0))
                    throw new InvalidOperationException($"{id} {mode} tick {tick}: invalid physical output {cmd} / {actual}");
                raw = MathF.Max(raw, MathF.Abs(t.Torque));
                request = MathF.Max(request, MathF.Abs(cmd));
                sent = MathF.Max(sent, MathF.Abs(actual));
                friction = MathF.Max(friction, dry);
                age = MathF.Max(age, a.SampleAgeMs!.Value);
                if (a.Saturated) saturated++;
                return actual;
            }
            var center = XY(t.Frame.State.PositionMeters) + new System.Numerics.Vector2(0f, 60f);
            bool release = mode.StartsWith("release", StringComparison.Ordinal);
            float angle = release ? MathF.Min(.6f, .9f * 13.9f / speed) : 0f;
            if (mode == "brake")
            {
                for (int i = 0; i < 4 * Hz; i++)
                {
                    CircleStep(t, center, 60f, speed, 1f, gear);
                    Measure(false);
                }
                angle = t.Command.SteeringWheelAngleRad;
            }
            else
            {
                // Initialize both observers at the prescribed release angle before closing the loop.
                t.Step(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = angle });
                Measure(false);
            }
            if (mode == "kerb")
            {
                float x = t.Frame.State.PositionMeters.X + specs.FrontAxleOffsetMeters + 2f;
                t.SetTrack(TriangulatedStrip(x, [(-.25f, 0f), (0f, 0f), (.045f, .07f), (.4f, .07f), (.85f, 0f)], true, false));
            }
            float omega = 0f;
            int count = release ? 8 * Hz : mode == "brake" ? Hz / 2 : Hz;
            for (int i = 0; i < count; i++)
            {
                if (mode == "reverse") angle = .6f * MathF.Sin(4f * MathF.PI * i * Dt);
                t.Step(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = angle,
                    Brake = mode == "brake" ? .4f : 0f, Clutch = mode == "kerb" ? 1f : 0f,
                    Throttle = release ? Math.Clamp(.3f + .1f * (speed - t.Speed), 0f, 1f) : 0f });
                float torque = Measure(true);
                if (!release) continue;
                omega += torque / .035f * Dt;
                angle += omega * Dt;
                if (i >= 5 * Hz) late = MathF.Max(late, MathF.Abs(angle));
            }
            Console.WriteLine(FormattableString.Invariant($"restitution {id} {mode} weight={settings.NominalGain} raw={raw:F3} request={request:F3} sent={sent:F3} dry={friction:F3} clip={saturated}/{count} ageMs={age:F3} lateRad={late:F5}"));
        }
    }
}
