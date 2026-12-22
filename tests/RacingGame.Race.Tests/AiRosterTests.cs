using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 141, prompt 09 : ce que la grille d'IA donne aux pilotes qu'elle fabrique (freinage robuste, eau de la piste sous la pluie).</summary>
public sealed class AiRosterTests
{
    private const string StageId = "oval", VehicleId = "porsche_992_gt3_cup";

    private sealed class Parked : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new() { Brake = 1f };
    }

    private static (VehicleConfiguration Configuration, VehicleSpecs Specs) Load()
    {
        string vehicleJson = Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", VehicleId, "vehicle.json");
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        return (configuration, configuration.ToVehicleSpecs());
    }

    /// <summary>Compose une session sur l'ovale avec deux IA de la grille <see cref="AiRoster"/> et rend les pilotes que la fabrique a créés.</summary>
    private static List<AiDriver> ComposeGrid(StageSetup stage, string cache)
    {
        (VehicleConfiguration configuration, VehicleSpecs specs) = Load();
        AiRosterCar[] cars = [new(VehicleId, specs, configuration), new(VehicleId, specs, configuration)];
        Func<int, IDriverCommandSource> factory = new AiRoster(new AiLineSource(_ => null, cache)).Factory(stage, StageId, cars);
        List<AiDriver> drivers = [];
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        OpponentRequest[] opponents = [.. GridSpawns.Behind(stage, player, 2).Select(spawn => new OpponentRequest(configuration, specs, spawn, null))];
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(SimulationRate.DefaultFrequencyHz),
            DriverOverride: new Parked(), Opponents: opponents, Race: LocalRaceComposer.Attach,
            OpponentDriverFactory: index => { AiDriver driver = (AiDriver)factory(index); drivers.Add(driver); return driver; }));
        composed.Session.Dispose();
        return drivers;
    }

    [Fact(DisplayName = "IA : AiRoster : freinage robuste, style, et eau de la piste liée aux pilotes sous la pluie (ConfigureTrack), pas à sec")]
    public void AiRoster_BrakeFraction_EtEauLieeSousLaPluie()
    {
        string cache = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ai-roster-"));
        try
        {
            StageSetup dry = SyntheticStage.Oval();
            StageSetup wet = dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);

            List<AiDriver> dryDrivers = ComposeGrid(dry, cache);
            Assert.Equal(2, dryDrivers.Count);
            foreach (AiDriver driver in dryDrivers)
            {
                Assert.Equal(SpeedProfile.RobustBrakeFraction, driver.BrakeFraction);
                Assert.NotNull(driver.Style);
                Assert.True(driver.BindsWetGrip);
                Assert.False(driver.ReadsSharedTrackState, "sans eau, pas de champ d'adhérence");
            }

            List<AiDriver> wetDrivers = ComposeGrid(wet, cache);
            Assert.Equal(2, wetDrivers.Count);
            foreach (AiDriver driver in wetDrivers)
                Assert.True(driver.ReadsSharedTrackState, "sous la pluie, ConfigureTrack lie l'eau : le pilote a son champ d'adhérence mouillée");
        }
        finally
        {
            try { Directory.Delete(cache, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
