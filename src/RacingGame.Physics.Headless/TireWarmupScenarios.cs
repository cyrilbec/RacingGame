using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Cold start on Imola: the slicks must reach their window in three laps (contrat-thermique.md).</summary>
internal static class TireWarmupScenarios
{
    public static void Imola(StageSetup stage, in VehicleSpecs specs, string id)
    {
        LapRun lap = Drive(stage, in specs, id, .92f, out List<(int Loop, VehicleRenderSnapshot Snapshot)> laps);
        if (!lap.Valid)
        {
            Console.WriteLine($"  AVERT : tour invalide à 0,92 ({lap.FailureReason ?? "limites"}), reprise à 0,85");
            lap = Drive(stage, in specs, id, .85f, out laps);
        }
        Require(lap.Valid, $"tour chronométré invalide à 0,85 ({lap.FailureReason ?? "limites"})");
        float nominalFront = specs.GetTireModel(true).NominalPressureBar, nominalRear = specs.GetTireModel(false).NominalPressureBar;
        foreach ((int loop, VehicleRenderSnapshot s) in laps)
            Console.WriteLine($"  fin tour {loop} : surface {Fmt(Surface(s))} | masse {Fmt(s.TireBulkTemperatureC)} | air {Fmt(s.TireGasTemperatureC)} | pression {Fmt(s.TirePressureBar)}");
        // Loops 1 to 3 are the warm-up laps; the timed lap ends with the last loop crossing seen by the run.
        VehicleRenderSnapshot Lap(int n)
        {
            if (laps.Count < 4) throw new InvalidOperationException($"fins de tour insuffisantes ({laps.Count})");
            return n == 4 ? laps[^1].Snapshot : laps[n - 1].Snapshot;
        }
        Vector4 first = Surface(Lap(1)), third = Surface(Lap(3)), fourth = Surface(Lap(4));
        Require(Min4(first) < 65f, $"fin tour 1 : au moins un pneu doit rester sous 65 °C ({Fmt(first)})");
        Require(Min4(third) >= 65f, $"fin tour 3 : les quatre pneus doivent atteindre 65 °C ({Fmt(third)})");
        Require(Min4(fourth) >= 65f && Max4(fourth) <= 100f, $"fin tour 4 : les quatre pneus dans [65, 100] °C ({Fmt(fourth)})");
        Vector4 pressure = Lap(4).TirePressureBar;
        Require(MathF.Abs(pressure.X - nominalFront) <= .15f && MathF.Abs(pressure.Y - nominalFront) <= .15f &&
                MathF.Abs(pressure.Z - nominalRear) <= .15f && MathF.Abs(pressure.W - nominalRear) <= .15f,
            $"fin tour 4 : pression à ±0,15 bar de {nominalFront:F2} / {nominalRear:F2} ({Fmt(pressure)})");
    }

    private static LapRun Drive(StageSetup stage, in VehicleSpecs specs, string id, float pace, out List<(int, VehicleRenderSnapshot)> laps)
    {
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        AiDriver driver = new(in specs, line, capability, pace);
        List<(int, VehicleRenderSnapshot)> seen = [];
        laps = seen;
        LapRunOptions options = new()
        {
            MaxSimulatedSeconds = 900f, TireStart = new TireStartConditions(20f, 0f, 0f),
            LoopCompleted = (loop, snapshot) => seen.Add((loop, snapshot)),
        };
        return LapSimulation.Run(stage, in specs, driver, 3, options);
    }

    private static Vector4 Surface(VehicleRenderSnapshot s) =>
        new(s.TireTempFrontLeftC, s.TireTempFrontRightC, s.TireTempRearLeftC, s.TireTempRearRightC);
    private static float Min4(Vector4 v) => MathF.Min(MathF.Min(v.X, v.Y), MathF.Min(v.Z, v.W));
    private static float Max4(Vector4 v) => MathF.Max(MathF.Max(v.X, v.Y), MathF.Max(v.Z, v.W));
    private static string Fmt(Vector4 v) => $"{v.X:F1} {v.Y:F1} {v.Z:F1} {v.W:F1}";

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
