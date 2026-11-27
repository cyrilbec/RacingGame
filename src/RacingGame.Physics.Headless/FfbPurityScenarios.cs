using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Purity guard of the force feedback (plan 07): the setpoint sent by the processor at default settings (gain 100 %,
/// no ramp) against <c>NominalGain × physical column torque</c>. Report mode: it measures the gap (RMS, peak) and the
/// RMS of each component of the partition (lateral, vertical, longitudinal) and of the steering mechanics of the vehicle, and fails only on non-finite values
/// or on a partition that does not close (1e-4 N·m). It becomes assertive
/// (gap &lt; 1e-3 N·m) in Prompt 08. Vibreurs (kerbs) are not part of this trace yet.
/// </summary>
internal sealed partial class FfbPhysicsScenarios
{
    private const float PurityNominalGain = .19f;

    private sealed class PurityPhase(string name)
    {
        public readonly string Name = name;
        public double Gap, Physical, Mechanics, Lateral, Vertical, Longitudinal;
        public float Peak, PartitionResidual;
        public int Count;

        public void Add(Trial trial)
        {
            ForceFeedbackOutput o = trial.Frame.ForceFeedback.GetValueOrDefault();
            float expected = PurityNominalGain * o.SteeringWheelTorqueNm;
            float actual = trial.Mixed.BeforeLimitNm ?? 0f;
            float gap = actual - expected;
            if (!float.IsFinite(gap)) throw new InvalidOperationException($"{Name} : consigne non finie");
            Gap += gap * gap; Physical += expected * expected;
            float mechanics = trial.Mixed.SteeringSystemNm ?? 0f;
            Mechanics += mechanics * mechanics;
            Lateral += Square(o.LateralNm * PurityNominalGain);
            Vertical += Square(o.VerticalNm * PurityNominalGain);
            Longitudinal += Square(o.LongitudinalNm * PurityNominalGain);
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
                (tick < settle ? slow : understeer).Add(trial);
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
                breakaway.Add(trial);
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
                phase.Add(trial);
            }
        }

        foreach (PurityPhase phase in phases) Console.WriteLine(phase.Report());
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
}
