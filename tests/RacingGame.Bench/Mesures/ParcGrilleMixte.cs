using RacingGame.Race.Server;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Bench;

/// <summary>
/// Les quatre voitures livrées (bloc <c>physicsModel</c>) : signatures des fichiers de trajectoire optimale et grille du banc du peloton.
/// </summary>
internal static class ParcGrilleMixte
{
    private static readonly string[] Cars = ["indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup", "2024_porsche_992_gt3_r"];

    private static string Manifest(string packagesDirectory, string id) => Path.Combine(packagesDirectory, id, "vehicle.json");

    private static VehicleConfiguration Configuration(string path) => VehicleConfigLoader.LoadPackage(path).Physics;

    private static (VehicleConfiguration Configuration, VehicleSpecs Specs) Load(string packagesDirectory, string id, string? compound = null)
    {
        VehicleConfiguration configuration = Configuration(Manifest(packagesDirectory, id));
        return (configuration, configuration.ToVehicleSpecs(tireCompound: compound));
    }

    private static AiLineSource? _rosterLines;

    /// <summary>Résolution des lignes partagée entre les compositions du banc : le pilote à la limite des couples sans bloc se calcule une fois.</summary>
    private static AiLineSource RosterLines(string contentDirectory) => _rosterLines ??= new AiLineSource(
        relative => { string path = Path.Combine(contentDirectory, relative.Replace('/', Path.DirectorySeparatorChar)); return File.Exists(path) ? path : null; },
        Path.Combine(Path.GetTempPath(), "rg-ia-banc-" + Environment.ProcessId.ToString()));

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("parc : grille mixte : " + message);
    }

    // ---- circuit mouillé -----------------------------------------------------------------------------------------------

    /// <summary>
    /// Session de 31 adversaires IA des quatre voitures sur Sebring sous pluie, gomme active, joueur GT3 R livré : voitures livrées. Partagée avec le banc temps réel du peloton.
    /// </summary>
    /// <param name="contentDirectory">Dossier <c>content</c> : les adversaires sont alors les pilotes de <see cref="AiRoster"/> (pilote à la limite du couple, sinon historique, plan 143) ; nul : l'ancien pilote constant.</param>
    internal static ComposedSession ComposePack(string packagesDirectory, StageSetup dry, int hz, int workers, bool wet, string? contentDirectory = null)
    {
        StageSetup stage = wet ? dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null) : dry;
        (VehicleConfiguration configuration, VehicleSpecs specs) = Load(packagesDirectory, Cars[3]);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        IDriverCommandSource NewDriver(string id, in VehicleSpecs of) => new AiDriver(in of, line, AiDriverScenarios.CapabilityOf(id, in of), .8f);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        float length = stage.Course.Road.Length;
        List<VehicleSpawn> spawns = [.. GridSpawns.Behind(stage, player, ParallelismeScenarios.GridOpponents)];
        spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 5f, 0f));
        spawns.Add(ParallelismeScenarios.OnRoad(stage, player, length - 5f, 0f));
        for (int k = 1; k <= 8; k++) spawns.Add(ParallelismeScenarios.OnRoad(stage, player, 150f * k, k % 2 == 0 ? 2f : -2f));
        Require(spawns.Count == ParallelismeScenarios.OpponentTotal, $"{spawns.Count} poses au lieu de {ParallelismeScenarios.OpponentTotal}");
        string[] ids = new string[spawns.Count];
        VehicleSpecs[] opponentSpecs = new VehicleSpecs[spawns.Count];
        OpponentRequest[] opponents = new OpponentRequest[spawns.Count];
        AiRosterCar[] rosterCars = new AiRosterCar[spawns.Count];
        for (int i = 0; i < spawns.Count; i++)
        {
            ids[i] = Cars[i % Cars.Length];
            (VehicleConfiguration opponentConfiguration, opponentSpecs[i]) = Load(packagesDirectory, ids[i]);
            opponents[i] = new OpponentRequest(opponentConfiguration, opponentSpecs[i], spawns[i], null);
            rosterCars[i] = new AiRosterCar(ids[i], opponentSpecs[i], opponentConfiguration);
        }
        Func<int, IDriverCommandSource>? roster = contentDirectory is null ? null : new AiRoster(RosterLines(contentDirectory), 100).Factory(stage, "sebring", rosterCars);
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: NewDriver(Cars[3], in specs), RubberLevel: 1f, Opponents: opponents, Race: LocalRaceComposer.Attach,
            OpponentDriverFactory: roster ?? (index => NewDriver(ids[index], in opponentSpecs[index]))));
        composed.Session.ConfigureOpponentWorkers(workers);
        composed.Session.Reset(composed.Spawn);
        return composed;
    }

}
