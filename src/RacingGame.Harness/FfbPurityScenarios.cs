using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.ForceFeedback;

namespace RacingGame.Harness;

/// <summary>
/// Purity guard of the force feedback (assertive): with all gains at 1 and no smoothing (gain 100 %, no ramp) the
/// setpoint must equal <c>NominalGain × T + SteeringSystemNm</c> (steering mechanics outside the weight) within 1e-3 N·m; the
/// partition lateral + vertical + longitudinal must close on <c>T</c> (1e-4 N·m); a still wheel with no physical torque gets a null
/// setpoint; every slider is linear. Reports the RMS of each component. Vibreurs (kerbs) are not part of this trace.
/// </summary>
public sealed partial class FfbPhysicsScenarios
{
    private const float PurityNominalGain = .19f;

    private sealed class PurityPhase(string name)
    {
        public readonly string Name = name;
        public double Gap, Physical, Mechanics, Lateral, Vertical, Longitudinal;
        public float Peak, PartitionResidual;
        public int Count;

        public void Add(Trial trial, float weight)
        {
            ForceFeedbackOutput o = trial.Frame.ForceFeedback.GetValueOrDefault();
            float mechanics = trial.Mixed.SteeringSystemNm ?? 0f;
            float expected = weight * o.SteeringWheelTorqueNm + mechanics;
            float actual = trial.Mixed.BeforeLimitNm ?? 0f;
            float gap = actual - expected;
            if (!float.IsFinite(gap)) throw new InvalidOperationException($"{Name} : consigne non finie");
            Gap += gap * gap; Physical += expected * expected;
            Mechanics += mechanics * mechanics;
            Lateral += Square(o.LateralNm * weight);
            Vertical += Square(o.VerticalNm * weight);
            Longitudinal += Square(o.LongitudinalNm * weight);
            PartitionResidual = MathF.Max(PartitionResidual, MathF.Abs(o.LateralNm + o.VerticalNm + o.LongitudinalNm - o.SteeringWheelTorqueNm));
            Peak = MathF.Max(Peak, MathF.Abs(gap));
            Count++;
        }

        private static double Square(float value) => (double)value * value;
        private float Rms(double sum) => Count == 0 ? 0f : MathF.Sqrt((float)(sum / Count));

        public string Report() => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"  {Name} : consigne physique {Rms(Physical):F2} N·m RMS ; écart RMS {Rms(Gap):F3}, crête {Peak:F3} N·m ; " +
            $"mécanique de direction {Rms(Mechanics):F3}, latéral {Rms(Lateral):F3}, vertical {Rms(Vertical):F3}, longitudinal {Rms(Longitudinal):F3} N·m RMS, " +
            $"résidu de partition {PartitionResidual:E1} N·m ({Count} pas)");
    }

    /// <summary>Slow corner, understeer, power oversteer, ABS braking and lock-up on the Porsche, with the report of the gap.</summary>
    public void PurityReport()
    {
        List<PurityPhase> phases = [];
        // Poids de la voiture (cockpit.steeringWeight), le même que celui du traitement FFB de l'essai et du jeu.
        float weight = vehicle.Cockpit?.SteeringWeight ?? PurityNominalGain;

        // Slow corner then rising speed until the front tires reach their limit (understeer).
        {
            PurityPhase slow = new("virage lent"), understeer = new("sous-virage");
            phases.Add(slow); phases.Add(understeer);
            Trial trial = OnFlat(SurfaceType.TarmacDry, "purete_virage");
            trial.Accelerate(11.5f, gear: null);
            Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 24f);
            int settle = 4 * Hz, limited = 0;
            for (int tick = 0; tick < 40 * Hz; tick++)
            {
                CircleStep(trial, center, 24f, 11.5f + Math.Max(0, tick - settle) * Dt * .6f, 1f);
                (tick < settle ? slow : understeer).Add(trial, weight);
                if (tick > settle && FrontAxleUtilization(trial.Telemetry) >= .985f &&
                    ++limited >= Hz / 2) break;
            }
        }

        // Power oversteer: steady circle, then full throttle with the steering held.
        {
            PurityPhase breakaway = new("décrochage arrière");
            phases.Add(breakaway);
            VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
            specs.TractionControl = null;
            Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "purete_decrochage", trace, Dt, Hz);
            trial.Accelerate(9f, gear: 1);
            Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 20f);
            float held = 0f;
            for (int tick = 0; tick < 5 * Hz; tick++)
            {
                CircleStep(trial, center, 20f, 9f, 1f, 1);
                if (tick >= 4 * Hz) held = trial.Command.SteeringWheelAngleRad;
            }
            for (int tick = 0; tick < 3 * Hz; tick++)
            {
                trial.Step(new DriverInputs { RequestedGear = 1, SteeringWheelAngleRad = held, Throttle = 1f });
                breakaway.Add(trial, weight);
            }
        }

        // Straight braking from 160 km/h: ABS at level 8, then without ABS (lock-up).
        foreach ((string name, int level) in new[] { ("freinage ABS", 8), ("blocage des roues", 0) })
        {
            PurityPhase phase = new(name);
            phases.Add(phase);
            Trial trial = OnFlat(SurfaceType.TarmacDry, $"purete_{level}");
            trial.Accelerate(160f / 3.6f, timeoutSeconds: 90f, gear: 4);
            for (int tick = 0; tick < 30 * Hz && trial.Speed > 20f / 3.6f; tick++)
            {
                trial.Step(new DriverInputs { RequestedGear = 4, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = level } });
                phase.Add(trial, weight);
            }
        }

        foreach (PurityPhase phase in phases) Console.WriteLine(phase.Report());
        Require(phases.All(phase => phase.Peak < 1e-3f), $"consigne ≠ NominalGain × T + mécanique de direction : crête {phases.Max(phase => phase.Peak):E2} N·m (seuil 1e-3)");
        Require(phases.All(phase => phase.PartitionResidual <= 1e-4f), "la partition LateralNm + VerticalNm + LongitudinalNm ne referme pas le couple physique à 1e-4 N·m");
        Require(phases.All(phase => phase.Count > Hz / 2), "trace de pureté trop courte : une phase n’a pas été jouée");
        string directory = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "artifacts", "ffb-physique-pure");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllLines(Path.Combine(directory, "purete-rapport.txt"), phases.Select(phase => phase.Report()));
        }
        catch (IOException) { }
    }

    private readonly record struct PuritySample(float T, float Lateral, float Vertical, float Longitudinal, float Mechanics, float Setpoint);

    private List<PuritySample> PurityRun(RacingGame.ForceFeedback.ForceFeedbackSettings settings)
    {
        Trial.SettingsOverride = settings;
        try
        {
            List<PuritySample> samples = [];
            Trial trial = OnFlat(SurfaceType.TarmacDry, "purete_curseurs");
            trial.Accelerate(11.5f, gear: null);
            Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 24f);
            for (int tick = 0; tick < 8 * Hz; tick++)
            {
                CircleStep(trial, center, 24f, 11.5f + tick * Dt * .6f, 1f);
                Record(trial, samples);
            }
            for (int tick = 0; tick < 2 * Hz; tick++)
            {
                trial.Step(new DriverInputs { RequestedGear = 2, Brake = 1f, SteeringWheelAngleRad = trial.Command.SteeringWheelAngleRad });
                Record(trial, samples);
            }
            return samples;
        }
        finally { Trial.SettingsOverride = null; }

        static void Record(Trial trial, List<PuritySample> samples)
        {
            ForceFeedbackOutput o = trial.Frame.ForceFeedback.GetValueOrDefault();
            samples.Add(new(o.SteeringWheelTorqueNm, o.LateralNm, o.VerticalNm, o.LongitudinalNm,
                trial.Mixed.SteeringSystemNm ?? 0f, trial.Mixed.BeforeLimitNm ?? 0f));
        }
    }

    /// <summary>Linearity of each F8 slider on the same deterministic run, and null setpoint for a still wheel without physical torque.</summary>
    public void PuritySliders()
    {
        RacingGame.ForceFeedback.ForceFeedbackSettings baseline = new(GainRampSeconds: 0f);
        List<PuritySample> reference = PurityRun(baseline);
        Require(reference.Count > Hz, "trace de curseurs trop courte");
        const float g = PurityNominalGain;

        (string Name, RacingGame.ForceFeedback.ForceFeedbackSettings Settings, Func<PuritySample, float> Expected)[] cases =
        [
            ("poids ×0,5", baseline with { NominalGain = g / 2f }, s => g / 2f * s.T + s.Mechanics),
            ("efforts latéraux ×2", baseline with { LateralGain = 2f }, s => g * (2f * s.Lateral + s.Vertical + s.Longitudinal) + s.Mechanics),
            ("charge et route ×3", baseline with { VerticalGain = 3f }, s => g * (s.Lateral + 3f * s.Vertical + s.Longitudinal) + s.Mechanics),
            ("freinage et motricité ×3", baseline with { LongitudinalGain = 3f }, s => g * (s.Lateral + s.Vertical + 3f * s.Longitudinal) + s.Mechanics),
            ("mécanique de direction ×2", baseline with { SteeringSystemGain = 2f }, s => g * s.T + 2f * s.Mechanics),
            ("mécanique de direction ×0", baseline with { SteeringSystemGain = 0f }, s => g * s.T),
        ];
        foreach (var (name, settings, expected) in cases)
        {
            List<PuritySample> run = PurityRun(settings);
            float peak = 0f;
            for (int i = 0; i < run.Count; i++) peak = MathF.Max(peak, MathF.Abs(run[i].Setpoint - expected(reference[i])));
            Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"  curseur {name} : écart crête {peak:E1} N·m"));
            Require(peak < 1e-3f, $"curseur {name} non linéaire : écart {peak:E2} N·m");
        }

        // Detail gain: high band of T only, so the setpoint is affine in the gain (g = 0, 1, 2 on the same samples).
        List<PuritySample> d0 = PurityRun(baseline with { DetailGain = 0f }), d2 = PurityRun(baseline with { DetailGain = 2f });
        float detailPeak = 0f, detailAmplitude = 0f;
        for (int i = 0; i < reference.Count; i++)
        {
            detailPeak = MathF.Max(detailPeak, MathF.Abs(d0[i].Setpoint + d2[i].Setpoint - 2f * reference[i].Setpoint));
            detailAmplitude = MathF.Max(detailAmplitude, MathF.Abs(d2[i].Setpoint - d0[i].Setpoint));
        }
        Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"  curseur détails : écart d’affinité {detailPeak:E1} N·m (amplitude de la bande haute ×2 : {detailAmplitude:F3} N·m)"));
        Require(detailPeak < 1e-3f, $"curseur détails non linéaire : écart {detailPeak:E2} N·m");

        // Still wheel, zero physical torque: null setpoint.
        RacingGame.ForceFeedback.ForceFeedbackProcessor processor = new(baseline, 100, new SimulationRate(Hz), vehicle.Steering?.System);
        RacingGame.ForceFeedback.SimulatedForceFeedbackOutput output = new();
        float worst = 0f;
        for (int tick = 1; tick <= Hz; tick++)
        {
            long stamp = (long)(tick * (double)System.Diagnostics.Stopwatch.Frequency / Hz);
            ForceFeedbackOutput zero = new(0f, 0f, 0f, true);
            RacingGame.ForceFeedback.ForceFeedbackTelemetry mixed = processor.Update(
                SteeringTorqueSample.From(in zero, 1, tick, stamp, 0f, 0f), 1, true, stamp, output);
            worst = MathF.Max(worst, MathF.Abs(mixed.BeforeLimitNm ?? 0f));
        }
        Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"  volant immobile, couple physique nul : consigne max {worst:E1} N·m"));
        Require(worst < 1e-6f, $"consigne non nulle ({worst:E2} N·m) volant immobile sans couple physique");
    }
}
