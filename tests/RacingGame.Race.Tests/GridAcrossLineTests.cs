using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>La route d'un circuit déborde de sa ligne de départ : le même endroit a deux stations, à un tour d'écart. La grille et la vue de course comptent en tours, pas en longueur de route.</summary>
public sealed class GridAcrossLineTests
{
    private const int Cars = 6;

    /// <summary>Un pilote à l'arrêt qui lit la vue.</summary>
    private sealed class Watching : IDriverCommandSource
    {
        public RaceView? View { get; private set; }
        public bool UsesRaceView => true;
        public void BindRaceView(RaceView? view, int participantId) => View = view;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new() { Brake = 1f };
    }

    [Fact(DisplayName = "Grille : sur une route qui déborde de la ligne, toutes les rangées sont derrière le joueur")]
    public void Rows_are_behind_the_player()
    {
        StageSetup stage = SyntheticStage.Oval();
        Assert.True(stage.Course.TryGetLapLength(out double lap) && stage.Course.Road.Length > lap + 5);
        (_, VehicleSpecs specs) = Load();
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        Vector3 forward = Vector3.Transform(Vector3.UnitX, player.Orientation);
        VehicleSpawn[] grid = GridSpawns.Behind(stage, player, Cars);
        for (int i = 0; i < Cars; i++)
            Assert.InRange(Vector3.Dot(grid[i].PositionMeters - player.PositionMeters, forward), -8f * (i / 2 + 1) - .5f, -8f * (i / 2 + 1) + 1f);
    }

    [Fact(DisplayName = "Vue de course : deux voitures de part et d'autre de la ligne sont à leur vraie distance")]
    public void View_wraps_at_the_lap()
    {
        StageSetup stage = SyntheticStage.Oval();
        (VehicleConfiguration configuration, VehicleSpecs specs) = Load();
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        OpponentRequest[] opponents = [.. GridSpawns.Behind(stage, player, Cars).Select(spawn => new OpponentRequest(configuration, specs, spawn, null))];
        Watching driver = new();
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(SimulationRate.DefaultFrequencyHz),
            DriverOverride: new Watching(), Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: _ => driver));
        try
        {
            composed.Session.Reset(composed.Spawn);
            for (int i = 0; i < 100; i++) composed.Session.Advance();
            RaceView view = driver.View!;
            stage.Course.TryGetLapLength(out double lap);
            Assert.True(view.IsLoop);
            Assert.Equal((float)lap, view.LengthMeters);
            Assert.Equal(Cars + 1, view.Count);
            for (int id = 1; id <= Cars; id++) Assert.InRange(view.GapAhead(id, 0), 8f * ((id + 1) / 2) - 1f, 8f * ((id + 1) / 2) + 1f);
        }
        finally { composed.Session.Dispose(); }
    }

    private static (VehicleConfiguration, VehicleSpecs) Load()
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", "porsche_992_gt3_cup", "vehicle.json")).Physics;
        return (configuration, configuration.ToVehicleSpecs());
    }
}
