using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>Rapport du pilote de référence (outil de <see cref="LapDriver"/>).</summary>
internal static class LapDriverReport
{
    private const float Gravity = LapDriver.Gravity;

    /// <summary>Measures the envelope, runs the quasi-steady estimate and the reference driver, and prints key figures.</summary>
    public static LapDriver.Result Report(StageSetup stage, VehicleSpecs specs, string name, string artifactDirectory, int maxIterations = 300)
    {
        Directory.CreateDirectory(artifactDirectory);
        CalibrationEnvelope.Envelope envelope = CalibrationEnvelope.MeasureEnvelope(specs);
        LapDriver driver = new(stage, specs, envelope);
        CultureInfo c = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Create(c, $"LAP  {name} : quasi-statique {Format(driver.QuasiSteadySeconds)} " +
            $"(latéral {envelope.LateralBaseG:F2} g + {envelope.LateralPerSpeedSqG * 1e4:F2}e-4 v², vmax {envelope.MaxSpeedMps * 3.6f:F0} km/h)"));
        driver.WriteProfile(Path.Combine(artifactDirectory, $"{name}_profile.csv"));
        StringBuilder table = new();
        for (int kph = 40; kph <= 260; kph += 20)
            table.Append(string.Create(c, $" {kph}:{envelope.Acceleration(kph / 3.6f) / Gravity:F2}/{envelope.Deceleration(kph / 3.6f) / Gravity:F2}"));
        Console.WriteLine($"LAP  enveloppe km/h:accélération/décélération (g){table}");
        if (Environment.GetEnvironmentVariable("LAP_QSS_ONLY") == "1") return new LapDriver.Result(false, 0, [], 0, 0, [], 0, 0);
        LapDriver.Result result = driver.Calibrate(maxIterations, Path.Combine(artifactDirectory, $"{name}_lap.csv"),
            Path.Combine(artifactDirectory, $"{name}_scales.txt"));
        if (!result.Completed)
        {
            Console.WriteLine(string.Create(c, $"LAP  {name} : tour non terminé après {result.Iterations} essais (sortie à {result.FailureStation:F0} m)"));
            return result;
        }
        string splits = string.Join(" / ", result.SplitSeconds.Select(s => s.ToString("F1", c)));
        string corners = string.Join(", ", result.Corners.Select(k => k.Station.ToString("F0", c) + " m " + k.SpeedKph.ToString("F0", c)));
        float gap = (float)(result.LapSeconds / driver.QuasiSteadySeconds - 1);
        Console.WriteLine(string.Create(c, $"LAP  {name} : tour lancé {Format((float)result.LapSeconds)} (écart QSS {gap:P1}), passages {splits} s, " +
            $"vmax {result.MaxSpeedKph:F0} km/h, g lat. max {result.MaxLateralG:F2}, {result.Iterations} essais"));
        Console.WriteLine(string.Create(c, $"LAP  F3 couple de colonne sur le tour : maximum {result.ColumnMaxNm:F1} N·m, 99e centile {result.ColumnP99Nm:F1} N·m ; " +
            $"demandé à la base (poids 0,19, 12 N·m) : poids seul maximum {result.WeightedMaxNm:F2} N·m, 99e centile {result.WeightedP99Nm:F2} N·m ; " +
            $"avec la mécanique de direction (pilote IA, volant rapide) maximum {result.BaseMaxNm:F2} N·m, 99e centile {result.BaseP99Nm:F2} N·m ; maximum de la colonne à {result.ColumnMaxStation:F0} m"));
        Console.WriteLine(string.Create(c, $"LAP  pneus (bande moyenne max) : avant {result.MaxFrontTireC:F0} °C, arrière {result.MaxRearTireC:F0} °C"));
        Console.WriteLine($"LAP  vitesses mini (station km/h) : {corners}");
        return result;
    }

    private static string Format(float seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return $"{t.Minutes}:{t.Seconds:00}.{t.Milliseconds:000}";
    }
}
