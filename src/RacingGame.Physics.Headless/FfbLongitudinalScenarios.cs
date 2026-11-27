using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 07, Prompt 05. Lock-up, wheelspin, ABS and traction control as the physics gives them: the longitudinal-force moment about the
/// front pivots (<c>LongitudinalForcePivotMomentNm</c> x <c>WheelToColumnRatio</c>, the future <c>LongitudinalNm</c>), without any synthetic cue.
/// The scenario reads the frequency content of that signal and checks it is the same at 400 and 4 000 Hz.
/// </summary>
internal sealed partial class FfbPhysicsScenarios
{
    private readonly record struct LongitudinalContent(float RmsNm, float PeakNm, float DominantHz, float DominantNm, float BandRatio, float CyclesPerSecond, int Samples);

    /// <summary>Column-side longitudinal moment of the front axle (N·m at the wheel, before NominalGain), one value per solver step.</summary>
    private static float LongitudinalColumnNm(in PhysicsTelemetry t) =>
        t.FrontLeft.LongitudinalForcePivotMomentNm * t.FrontLeft.WheelToColumnRatio + t.FrontRight.LongitudinalForcePivotMomentNm * t.FrontRight.WheelToColumnRatio;

    /// <summary>
    /// Runs one braking or traction manoeuvre and analyses the longitudinal moment: signal averaged to at most 1 kHz like the session
    /// decimation, mean removed, RMS and peak above 8 Hz, strongest component between 5 and 150 Hz and its share of the 5-150 Hz energy.
    /// </summary>
    private static LongitudinalContent MeasureLongitudinal(VehicleSpecs vehicle, FfbPhysicsTrace? trace, int hz, string name, Action<VehicleSpecs> adjust,
        float startSpeed, int gear, float seconds, float minSpeed, Func<float, DriverInputs> inputs)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        adjust(specs);
        FfbPhysicsScenarios scenarios = new(specs, trace, hz);
        Trial trial = scenarios.OnFlat(SurfaceType.TarmacDry, name);
        if (startSpeed > 0f) trial.Accelerate(startSpeed, gear: gear, timeoutSeconds: 90f);
        int sub = hz > 1000 ? hz / 1000 : 1;
        float dt = sub / (float)hz;
        List<float> series = [];
        double batch = 0;
        int inBatch = 0;
        float firstCycles = -1f, lastCycles = 0f;
        int steps = 0;
        for (int tick = 0; tick < (int)(seconds * hz); tick++)
        {
            trial.Step(inputs(tick / (float)hz));
            if (minSpeed > 0f && trial.Speed < minSpeed) break;
            steps++;
            batch += LongitudinalColumnNm(trial.Telemetry);
            float cycles = (trial.Telemetry.AbsModulator.CycleCount.X + trial.Telemetry.AbsModulator.CycleCount.Y) * .5f;
            if (firstCycles < 0f) firstCycles = cycles;
            lastCycles = cycles;
            if (++inBatch < sub) continue;
            series.Add((float)(batch / sub)); batch = 0; inBatch = 0;
        }
        float duration = steps / (float)hz;
        Require(series.Count > 1 / dt && series.All(float.IsFinite), $"{name} : manœuvre trop courte ({series.Count} échantillons) ou valeurs non finies");
        // 8 Hz one-pole high-pass, like the detail band of the processor.
        float k = 1f - MathF.Exp(-2f * MathF.PI * 8f * dt), low = series[0];
        float[] high = new float[series.Count];
        for (int i = 0; i < high.Length; i++) { low += (series[i] - low) * k; high[i] = series[i] - low; }
        double sum = 0; float peak = 0f;
        foreach (float v in high) { sum += v * v; peak = MathF.Max(peak, MathF.Abs(v)); }
        float rms = MathF.Sqrt((float)(sum / high.Length));
        float bestHz = 0f, bestAmp = 0f; double energy = 0;
        for (float f = 5f; f <= 150f; f += 1f)
        {
            float amp = Tone(high, dt, f);
            energy += amp * amp * .5;
            if (amp > bestAmp) { bestAmp = amp; bestHz = f; }
        }
        float ratio = energy > 0 ? (float)(bestAmp * bestAmp * .5 / energy) : 0f;
        return new LongitudinalContent(rms, peak, bestHz, bestAmp, ratio, duration > 0f ? (lastCycles - firstCycles) / duration : 0f, series.Count);
    }

    private static float Tone(float[] x, float dt, float frequencyHz)
    {
        double re = 0, im = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double phase = 2.0 * Math.PI * frequencyHz * i * dt;
            re += x[i] * Math.Cos(phase); im += x[i] * Math.Sin(phase);
        }
        return (float)(2.0 * Math.Sqrt(re * re + im * im) / x.Length);
    }

    /// <summary>
    /// Lock-up, ABS and wheelspin through the physical longitudinal moment only. Thresholds (N·m at the wheel before NominalGain; x0.19 by default):
    /// lock-up and ABS carry at least 0.2 N·m RMS above 8 Hz, their strongest component lies in 10-40 Hz, that of the ABS follows the modulator
    /// cycles per second (within 20 % + 2 Hz), and 400 and 4 000 Hz agree on the RMS (25 % for the lock-up; 40 % for the ABS, whose modulator
    /// follows another cycle branch at 400 Hz, see <see cref="AbsFeltAtWheel"/>). The Porsche is rear-wheel drive: wheelspin and traction
    /// control put no longitudinal force on the front pivots, so that signal stays at 0 (printed, bounded below 0.05 N·m).
    /// </summary>
    public static void LongitudinalPhysicalFelt(VehicleSpecs vehicle, FfbPhysicsTrace? trace)
    {
        DriverInputs Lock(float t) => new() { RequestedGear = 3, Brake = Math.Min(1f, t * 1.2f) };
        DriverInputs AbsBrake(float t) => new() { RequestedGear = 4, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = 8 } };
        DriverInputs Spin(float t) => new() { RequestedGear = 2, Throttle = 1f };
        Dictionary<int, (LongitudinalContent Lock, LongitudinalContent Abs)> results = [];
        foreach (int hz in new[] { 400, 4000 })
        {
            LongitudinalContent lockUp = MeasureLongitudinal(vehicle, trace, hz, $"ffb_long_blocage_{hz}", s => { s.Abs = null; s.TractionControl = null; },
                32f, 3, 3f, 5f, Lock);
            LongitudinalContent abs = MeasureLongitudinal(vehicle, trace, hz, $"ffb_long_abs_{hz}", _ => { }, 160f / 3.6f, 4, 30f, 20f / 3.6f, AbsBrake);
            LongitudinalContent spin = MeasureLongitudinal(vehicle, trace, hz, $"ffb_long_patinage_{hz}", s => { s.TractionControl = null; },
                8f, 2, 4f, 0f, Spin);
            results[hz] = (lockUp, abs);
            Console.WriteLine($"  {hz} Hz : blocage RMS {lockUp.RmsNm:F4} N·m (crête {lockUp.PeakNm:F3}, pic {lockUp.DominantHz:F0} Hz {lockUp.DominantNm:F4}, part {lockUp.BandRatio:P0}) ; " +
                $"ABS RMS {abs.RmsNm:F4} (crête {abs.PeakNm:F3}, pic {abs.DominantHz:F0} Hz {abs.DominantNm:F4}, part {abs.BandRatio:P0}, {abs.CyclesPerSecond:F1} cycles/s par roue) ; " +
                $"patinage RMS {spin.RmsNm:F4} (crête {spin.PeakNm:F3})");
            Require(lockUp.RmsNm >= .2f && lockUp.DominantHz is >= 10f and <= 40f, $"{hz} Hz : blocage : RMS {lockUp.RmsNm:F3} N·m, pic à {lockUp.DominantHz:F0} Hz (attendu >= 0,2 N·m et 10 à 40 Hz)");
            Require(abs.RmsNm >= .2f && abs.DominantHz is >= 10f and <= 40f, $"{hz} Hz : ABS : RMS {abs.RmsNm:F3} N·m, pic à {abs.DominantHz:F0} Hz (attendu >= 0,2 N·m et 10 à 40 Hz)");
            Require(MathF.Abs(abs.DominantHz - abs.CyclesPerSecond) <= .2f * abs.CyclesPerSecond + 2f,
                $"{hz} Hz : le pic de l’ABS ({abs.DominantHz:F0} Hz) doit suivre les cycles du modulateur ({abs.CyclesPerSecond:F1} par seconde et par roue)");
            Require(lockUp.BandRatio >= .1f && abs.BandRatio >= .1f, $"{hz} Hz : le contenu doit être concentré dans une bande (parts {lockUp.BandRatio:P0}, {abs.BandRatio:P0})");
            Require(spin.RmsNm < .05f, $"{hz} Hz : le patinage ne doit rien mettre sur les pivots avant d’une propulsion ({spin.RmsNm:F4} N·m)");
        }
        var (l4, a4) = (results[400], results[4000]);
        Require(MathF.Abs(l4.Lock.RmsNm - a4.Lock.RmsNm) <= .25f * a4.Lock.RmsNm, $"blocage : RMS {l4.Lock.RmsNm:F3} (400 Hz) contre {a4.Lock.RmsNm:F3} N·m (4 000 Hz), écart > 25 %");
        Require(MathF.Abs(l4.Abs.RmsNm - a4.Abs.RmsNm) <= .4f * a4.Abs.RmsNm, $"ABS : RMS {l4.Abs.RmsNm:F3} (400 Hz) contre {a4.Abs.RmsNm:F3} N·m (4 000 Hz), écart > 40 %");
    }
}
