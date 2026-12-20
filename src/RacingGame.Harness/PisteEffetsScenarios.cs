using System.Security.Cryptography;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Race;

namespace RacingGame.Harness;

/// <summary>
/// Plan 136, prompt 06 : les IA sous la pluie, avec gomme. Leurs effets sur la piste passent par les journaux différés livrés par la connexion
/// (contrat-piste.md) : appliqués, reproductibles au bit près, sans débordement ni pool vide.
/// </summary>
public static class PisteEffetsScenarios
{
    private const int Hz = 1000;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Effets de piste : {message}.");
    }

    public sealed record Result(string RubberHash, string WaterHash, WaterBudget Budget, long Applied, long Overflow, long EmptyPool, long TouchedOverflow,
        long RubberCellsSeen, long WaterCellsSeen, int MaxCellsPerBatch, long Bytes);

    private sealed class CellCounter : ITrackEffectsObserver
    {
        public long Rubber, Water;
        public int MaxPerBatch;
        public void OnApplied(long step, ReadOnlySpan<int> rubberCells, ReadOnlySpan<int> waterCells)
        {
            Rubber += rubberCells.Length;
            Water += waterCells.Length;
            MaxPerBatch = Math.Max(MaxPerBatch, rubberCells.Length + waterCells.Length);
        }
    }

    private static ComposedSession Compose(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup dry, int opponents, int workers)
    {
        StageSetup stage = dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, .8f);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        OpponentRequest[] requests = [.. GridSpawns.Behind(stage, player, opponents).Select(s => new OpponentRequest(configuration, specs, s, null))];
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(Hz),
            DriverOverride: NewDriver(), RubberLevel: 1f, Opponents: requests, Race: LocalRaceComposer.Attach, OpponentDriverFactory: _ => NewDriver()));
        composed.Session.ConfigureOpponentWorkers(workers);
        composed.Session.Reset(composed.Spawn);
        return composed;
    }

    /// <summary>Une course de <paramref name="seconds"/> s ; <paramref name="measureFromSeconds"/> et après : octets alloués par la session, mesurés à part.</summary>
    public static Result Run(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int opponents, int workers, double seconds,
        double measureFromSeconds = double.MaxValue)
    {
        ComposedSession composed = Compose(configuration, vehicleId, specs, stage, opponents, workers);
        PhysicsSession session = composed.Session;
        CellCounter counter = new();
        session.TrackEffects!.Observer = counter;
        Require(composed.Water is not null && composed.Rubber is not null, "la pluie et la gomme doivent être actives");
        long measuredFrom = (long)(measureFromSeconds * Hz), before = -1, tick = 0;
        while (tick < (long)(seconds * Hz))
        {
            if (before < 0 && tick >= measuredFrom) before = GC.GetTotalAllocatedBytes(precise: true);
            tick = session.AdvanceBatch(out _).Tick;
        }
        long bytes = before < 0 ? 0 : GC.GetTotalAllocatedBytes(precise: true) - before;
        TrackEffectsApplier effects = session.TrackEffects!;
        return new Result(Convert.ToHexString(composed.Rubber!.Grid.ContentHash()), Convert.ToHexString(composed.Water!.ContentHash()), composed.Water.Budget,
            effects.Applied, effects.ServerOverflow, effects.ServerEmptyPool, effects.TouchedOverflow, counter.Rubber, counter.Water, counter.MaxPerBatch, bytes);
    }

    /// <summary>8 IA sous la pluie pendant 20 s : effets appliqués, deux exécutions identiques au bit près, sans débordement, série et parallèle égaux.</summary>
    public static void EightOpponentsRain(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage)
    {
        Result alone = Run(configuration, vehicleId, specs, stage, 0, 0, 20);
        Result first = Run(configuration, vehicleId, specs, stage, 8, 0, 20);
        Result second = Run(configuration, vehicleId, specs, stage, 8, 0, 20);
        Result parallel = Run(configuration, vehicleId, specs, stage, 8, 4, 20);
        Console.WriteLine($"    piste : {first.Applied} lots appliqués, {first.RubberCellsSeen} cellules de gomme et {first.WaterCellsSeen} d'eau annoncées (au plus {first.MaxCellsPerBatch} par lot)");
        Require(first.Applied >= 20 * 4 - 8, $"{first.Applied} lots appliqués en 20 s (attendu environ 80)");
        Require(first.RubberCellsSeen > 0 && first.WaterCellsSeen > 0, "l'observateur n'a vu aucune cellule");
        Require(first.RubberHash != alone.RubberHash, "la gomme est celle d'une course sans IA");
        Require(first.WaterHash != alone.WaterHash && first.Budget != alone.Budget, "l'eau est celle d'une course sans IA");
        Require(first == second, "deux exécutions différentes");
        Require(first.RubberHash == parallel.RubberHash && first.WaterHash == parallel.WaterHash && first.Budget == parallel.Budget && first.Applied == parallel.Applied,
            "la série et le parallèle diffèrent");
        Require(first.Overflow == 0 && first.EmptyPool == 0 && first.TouchedOverflow == 0,
            $"débordement {first.Overflow}, pool vide {first.EmptyPool}, cellules perdues {first.TouchedOverflow}");
    }

    /// <summary>Zéro octet alloué par la session pendant 2 s de course (8 livraisons), observateur branché, après 3 s d'échauffement.</summary>
    public static void NoAllocation(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage)
    {
        Result result = Run(configuration, vehicleId, specs, stage, 8, 4, 5, measureFromSeconds: 3);
        Require(result.Applied >= 10, $"{result.Applied} lots appliqués en 5 s");
        Require(result.Bytes == 0, $"{result.Bytes} octet(s) alloués sur 2 s de course avec 8 IA sous la pluie");
    }
}
