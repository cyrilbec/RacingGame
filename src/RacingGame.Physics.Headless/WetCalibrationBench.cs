using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using static RacingGame.Physics.Headless.CalibrationBenchSetup;

namespace RacingGame.Physics.Headless;

internal enum WetKind { Lateral, Braking }

/// <summary>Freinage au seuil : décélération moyenne, pédale retenue et plus longue durée de blocage de la passe rendue.</summary>
internal readonly record struct ThresholdBraking(float DecelG, float Pedal, float LockedSeconds);

/// <summary>Mesures des deux composés sur les hauteurs de <see cref="WetCalibrationBench.DepthsMeters"/> ; le dénominateur des ratios est le slick sur le sec.</summary>
internal sealed class WetTable(float[,,] decelG, float[,] lateralG)
{
    public float DecelG(int compound, int depth, int speed) => decelG[compound, depth, speed];
    public float LateralG(int compound, int depth) => lateralG[compound, depth];

    /// <summary>Ratio à la hauteur <paramref name="depth"/> ; l'accélération latérale n'est mesurée qu'à 80 km/h (<paramref name="speed"/> = 0).</summary>
    public float Ratio(int compound, int depth, WetKind kind, int speed)
        => kind == WetKind.Braking ? decelG[compound, depth, speed] / decelG[0, 0, speed]
            : speed == 0 ? lateralG[compound, depth] / lateralG[0, 0] : float.NaN;
}

/// <summary>Banc mouillé : freinage et tenue de route à hauteur d'eau imposée (route plate, 1000 Hz). Mesure seulement.</summary>
internal static class WetCalibrationBench
{
    public static readonly float[] DepthsMeters = [0f, 1e-4f, 5e-4f, 1e-3f, 2.5e-3f];
    public static readonly float[] SpeedsKph = [80f, 150f, 220f];

    private const float Kph = 1f / 3.6f, LockSlip = -.5f, LockSeconds = .05f, FullSpeedKph = 240f;
    private const int Bisections = 6;

    private readonly record struct Run(float[] Time, float[] X, float LockedSeconds);

    /// <summary>Décélération moyenne (g) sur [v − 10 ; v + 10] km/h pour chaque v de <see cref="SpeedsKph"/> ; NaN si la voiture sans ABS bloque dès 0,2.</summary>
    public static float[] BrakingDecelG(VehicleSpecs specs, int compound, float depthMeters)
    {
        _ = compound; // les specs reçues portent déjà le composé (CalibrationBenchSetup.SpecsFor)
        float[] result = new float[SpeedsKph.Length];
        if (specs.Abs is null)
        {
            for (int i = 0; i < result.Length; i++) result[i] = BrakingAtThreshold(specs, depthMeters, SpeedsKph[i]).DecelG;
            return result;
        }
        float[] marks = new float[2 * SpeedsKph.Length];
        for (int i = 0; i < SpeedsKph.Length; i++)
        {
            int slot = SpeedsKph.Length - 1 - i;
            marks[2 * slot] = (SpeedsKph[i] + 10f) * Kph;
            marks[2 * slot + 1] = (SpeedsKph[i] - 10f) * Kph;
        }
        Run run = Pass(specs, depthMeters, FullSpeedKph * Kph, 1f, marks, float.MaxValue);
        for (int i = 0; i < result.Length; i++)
        {
            int slot = SpeedsKph.Length - 1 - i;
            result[i] = Decel(run, 2 * slot, 20f * Kph);
        }
        return result;
    }

    /// <summary>Freinage à la vitesse <paramref name="speedKph"/> : avec ABS, pédale à fond ; sans ABS, plus forte pédale constante qui ne bloque pas.</summary>
    public static ThresholdBraking BrakingAtThreshold(VehicleSpecs specs, float depthMeters, float speedKph)
    {
        float[] marks = [(speedKph + 10f) * Kph, (speedKph - 10f) * Kph];
        (Run run, float pedal) = Threshold(specs, depthMeters, (speedKph + 25f) * Kph, marks, 3f);
        return new ThresholdBraking(float.IsNaN(pedal) ? float.NaN : Decel(run, 0, 20f * Kph), pedal, run.LockedSeconds);
    }

    /// <summary>Distance de freinage sec, slick, de <paramref name="fromKph"/> à 0,3 m/s (blocage compté au-dessus de 3 m/s).</summary>
    public static float BrakingDistanceMeters(VehicleSpecs specs, float fromKph)
    {
        float[] marks = [fromKph * Kph, .3f];
        (Run run, float pedal) = Threshold(specs, 0f, fromKph * Kph, marks, 3f);
        return float.IsNaN(pedal) ? float.NaN : run.X[1] - run.X[0];
    }

    public static float LateralPeakG(VehicleSpecs specs, int compound, float depthMeters, float speedKph)
    {
        TrackWaterState? water = depthMeters > 0f ? NewWater(WeatherTimeline.Dry) : null;
        water?.Fill(depthMeters);
        return HandlingBench.UndersteerConstantSpeed(specs, speedKph * Kph, compound, water).PeakLateralG;
    }

    /// <summary>Les deux composés (index 0 = slick, 1 = pluie) sur toutes les hauteurs ; avec <paramref name="wanted"/>, les seules cases
    /// retenues (composé, hauteur) sont mesurées, les autres restent NaN.</summary>
    public static WetTable Measure(VehicleConfiguration configuration, Func<int, int, bool>? wanted = null)
    {
        float[,,] decel = new float[2, DepthsMeters.Length, SpeedsKph.Length];
        float[,] lateral = new float[2, DepthsMeters.Length];
        for (int compound = 0; compound < 2; compound++)
        {
            VehicleSpecs specs = SpecsFor(configuration, compound);
            for (int d = 0; d < DepthsMeters.Length; d++)
            {
                if (wanted is not null && !wanted(compound, d))
                {
                    for (int s = 0; s < SpeedsKph.Length; s++) decel[compound, d, s] = float.NaN;
                    lateral[compound, d] = float.NaN;
                    continue;
                }
                float[] braking = BrakingDecelG(specs, compound, DepthsMeters[d]);
                for (int s = 0; s < braking.Length; s++) decel[compound, d, s] = braking[s];
                lateral[compound, d] = LateralPeakG(specs, compound, DepthsMeters[d], SpeedsKph[0]);
            }
        }
        return new WetTable(decel, lateral);
    }

    private static float Decel(Run run, int index, float deltaMps)
        => deltaMps / (run.Time[index + 1] - run.Time[index]) / Gravity;

    /// <summary>Pédale constante la plus forte sans blocage ; NaN si 0,2 bloque déjà. Avec ABS : une passe à fond.</summary>
    private static (Run Run, float Pedal) Threshold(VehicleSpecs specs, float depth, float startMps, float[] marks, float lockAboveMps)
    {
        if (specs.Abs is not null) return (Pass(specs, depth, startMps, 1f, marks, float.MaxValue), 1f);
        Run top = Pass(specs, depth, startMps, 1f, marks, lockAboveMps);
        if (top.LockedSeconds <= LockSeconds) return (top, 1f);
        float low = .2f, high = 1f;
        Run best = Pass(specs, depth, startMps, low, marks, lockAboveMps);
        if (best.LockedSeconds > LockSeconds) return (best, float.NaN);
        for (int i = 0; i < Bisections; i++)
        {
            float middle = .5f * (low + high);
            Run run = Pass(specs, depth, startMps, middle, marks, lockAboveMps);
            if (run.LockedSeconds > LockSeconds) high = middle;
            else { low = middle; best = run; }
        }
        return (best, low);
    }

    /// <summary>Mise en vitesse sur le sec, eau imposée, puis freinage à pédale constante au point mort ; temps et abscisse à chaque passage sous une vitesse de <paramref name="marks"/> (décroissantes).</summary>
    private static Run Pass(VehicleSpecs specs, float depth, float startMps, float pedal, float[] marks, float lockAboveMps)
    {
        TrackWaterState? water = depth > 0f ? NewWater(WeatherTimeline.Dry) : null;
        VehicleSimulator sim = NewSim(specs, water);
        AbsModulatorScenarios.Drive(sim, specs, startMps, Hz);
        water?.Fill(depth);
        float[] time = new float[marks.Length], x = new float[marks.Length];
        Array.Fill(time, float.NaN);
        Array.Fill(x, float.NaN);
        int next = 0;
        float locked = 0f, longest = 0f;
        for (int i = 0; i < 60 * Hz; i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            float v = new Vector2(s.LinearVelocityMps.X, s.LinearVelocityMps.Y).Length();
            while (next < marks.Length && v <= marks[next]) { time[next] = i * Dt; x[next] = s.PositionMeters.X; next++; }
            if (next == marks.Length) break;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y;
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = pedal, SteeringWheelAngleRad = steer * specs.SteeringRatio });
            sim.Step(Dt);
            PhysicsTelemetry t = sim.ReadTelemetry();
            float worst = MathF.Min(MathF.Min(t.FrontLeft.LongitudinalSlipRatio, t.FrontRight.LongitudinalSlipRatio), MathF.Min(t.RearLeft.LongitudinalSlipRatio, t.RearRight.LongitudinalSlipRatio));
            locked = v > lockAboveMps && worst < LockSlip ? locked + Dt : 0f;
            longest = MathF.Max(longest, locked);
        }
        return new Run(time, x, longest);
    }
}
