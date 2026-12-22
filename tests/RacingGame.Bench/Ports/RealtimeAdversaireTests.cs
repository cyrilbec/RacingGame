using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Sites porte:Bench portés de Registres/RealtimeAdversaireChecks.cs (plan 127).</summary>
[Collection("Horloge")]
public sealed class RealtimeAdversaireTests
{
    public static IEnumerable<TheoryDataRow<string, int>> Peintures() =>
    [
        new("réparti", 2000) { TestDisplayName = "adversaires : charge sur circuit (31 adversaires, gomme et eau, 2 000 Hz, réparti, sans seuil)" },
        new("peloton", 2000) { TestDisplayName = "adversaires : charge sur circuit (31 adversaires, gomme et eau, 2 000 Hz, en peloton, sans seuil)" },
        new("réparti", 1000) { TestDisplayName = "adversaires : charge sur circuit (31 adversaires, gomme et eau, 1 000 Hz, réparti, sans seuil)" },
        new("peloton", 1000) { TestDisplayName = "adversaires : charge sur circuit (31 adversaires, gomme et eau, 1 000 Hz, en peloton, sans seuil)" },
        new("course", 1000) { TestDisplayName = "adversaires : charge sur circuit (31 adversaires, course de 3 tours après le départ, 1 000 Hz, sans seuil)" },
        new("course", 2000) { TestDisplayName = "adversaires : charge sur circuit (31 adversaires, course de 3 tours après le départ, 2 000 Hz, sans seuil)" },
    ];

    [Fact(DisplayName = "filtrage du reset et arrêt du thread temps réel")]
    public void RealtimeLoopScenarios_ResetAndStop() => Banc.Run(RealtimeLoopScenarios.ResetAndStop);

    [Fact(DisplayName = "pause du chrono et reprise du couple au pas suivant")]
    public void RealtimeLoopScenarios_PauseAndResume() => Banc.Run(RealtimeLoopScenarios.PauseAndResume);

    [Fact(DisplayName = "Rattrapage borné après un retard à 400 Hz")]
    public void RealtimeLoopScenarios_CatchUpAfterLongStall() => Banc.Run(RealtimeLoopScenarios.CatchUpAfterLongStall);

    [Fact(DisplayName = "Cadence physique à 400 Hz : fenêtre stable entre deux lectures")]
    public void RealtimeLoopScenarios_MetricsReadsKeepCompletedWindow() => Banc.Run(RealtimeLoopScenarios.MetricsReadsKeepCompletedWindow);

    [Fact(DisplayName = "Fréquence physique 2 000 Hz : lots de 2 pas, cadencement en temps virtuel, replays 2 000 et 400 Hz (Porsche 992)")]
    public void RealtimeLoopScenarios_Physics2000Hz() => Banc.Run(() => RealtimeLoopScenarios.Physics2000Hz(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Fact(DisplayName = "Fréquence physique 2 000 Hz temps réel : 1 990 à 2 010 pas/s, aucun lot abandonné (Porsche 992)")]
    public void RealtimeBench_Physics2000HzRealtime() => Banc.Run(() => RealtimeBench.Physics2000HzRealtime(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Fact(DisplayName = "fréquences configurées 400/800/1000/2000 Hz, temps, reset et pause")]
    public void RealtimeLoopScenarios_ConfiguredRates() => Banc.Run(RealtimeLoopScenarios.ConfiguredRates);

    [Fact(DisplayName = "échelle de temps de la boucle : cadence proportionnelle, états identiques au pas près (Porsche 992)")]
    public void RealtimeLoopScenarios_TimeScaleKeepsStepsAndResults() => Banc.Run(() => RealtimeLoopScenarios.TimeScaleKeepsStepsAndResults(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Theory]
    [MemberData(nameof(Peintures))]
    public void AdversairesScenarios_CircuitLoad(string layout, int hz) => Banc.Run(() => AdversairesScenarios.CircuitLoad(
        HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.ReferenceId, TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value, layout, hz));

    public static IEnumerable<TheoryDataRow<string, string, bool, int>> Limites() =>
    [
        .. from couple in new[] { ("sebring", "porsche_992_gt3_cup"), ("long_beach", "indycar_2026_road") }
           from wet in new[] { false, true }
           from hz in new[] { 1000, 2000 }
           select new TheoryDataRow<string, string, bool, int>(couple.Item1, couple.Item2, wet, hz) { TestDisplayName = $"adversaires : charge sur circuit, disposition limite (31 IA de AiRoster, {couple.Item1} {couple.Item2}, {(wet ? "pluie" : "sec")}, {hz:N0} Hz, 0 octet)" },
    ];

    [Theory]
    [MemberData(nameof(Limites))]
    public void AdversairesScenarios_CircuitLoadLimite(string stageId, string vehicleId, bool wet, int hz) => Banc.Run(() =>
    {
        StageSetup dry = HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), stageId);
        StageSetup stage = wet ? dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null) : dry;
        AdversairesScenarios.CircuitLoad(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(vehicleId)), vehicleId, TestVehicles.Specs(vehicleId), stage, "limite", hz,
            s => IaLimiteScenarios.BenchGrid(TestPaths.Content, stageId, vehicleId, s));
    });

    [Theory(DisplayName = "adversaires : monde des IA en pipeline contre synchrone séparé (31 IA, latence de 2 lots, µs par lot, sans seuil de mise en service)")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void AdversairesPipeline_CoutParLot(int hz) => Banc.Run(() => PipelineBench.Run(
        HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.ReferenceId, TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value, hz));

    [Theory(DisplayName = "adversaires : 31 IA avec perception et course contre sans (course de 3 tours après le départ, µs par lot, p99, part d'un cœur, 0 octet)")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void AdversairesVue_CoutParLot(int hz) => Banc.Run(() => VueGrilleBench.Run(
        HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest("porsche_992_gt3_cup")), TestVehicles.Specs("porsche_992_gt3_cup"), SebringFixture.Stage.Value, hz));

    [Fact(DisplayName = "vue de course : construction et planificateurs de 31 IA sur 100 000 cycles (0 octet)")]
    public void RaceViewBench_Cycle() => Banc.Run(() => RaceViewBench.Run(SebringFixture.Stage.Value));
}
