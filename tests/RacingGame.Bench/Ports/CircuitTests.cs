using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Sites porte:Bench portés de Registres/CircuitChecks.cs (plan 127), un jeu par circuit livré.</summary>
[Collection("Horloge")]
public sealed class CircuitTests
{
    public static IEnumerable<string> Circuits() =>
        Directory.GetDirectories(Path.Combine(TestPaths.Content, "stages"))
            .Where(directory => File.Exists(Path.Combine(directory, "stage.json")))
            .Select(directory => Path.GetFileName(directory)).Order(StringComparer.Ordinal);

    public static IEnumerable<TheoryDataRow<string, bool>> BordDePiste() =>
        Circuits().SelectMany(stageId => new[] { false, true }.Select(loaded => new TheoryDataRow<string, bool>(stageId, loaded)
        {
            TestDisplayName = $"banc bord de piste {stageId} 1000 Hz {(loaded ? "chargé" : "référence")}",
        }));

    public static IEnumerable<TheoryDataRow<string>> Barrieres() =>
        Circuits().Select(stageId => new TheoryDataRow<string>(stageId)
        {
            TestDisplayName = $"banc barrières {stageId} 2 000 Hz : cadence et coût de AdvanceTireBarriers, à l'arrêt puis en roulant",
        });

    [Theory]
    [MemberData(nameof(BordDePiste))]
    public void RealtimeBench_TracksidePilot(string stageId, bool loaded)
    {
        StageSetup stage = HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), stageId);
        Banc.Run(() => RealtimeBench.TracksidePilot(TestVehicles.Specs(TestVehicles.ReferenceId), stage, 1000, loaded, stageId));
    }

    [Theory]
    [MemberData(nameof(Barrieres))]
    public void RealtimeBench_TireBarrierCost(string stageId)
    {
        StageSetup stage = HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), stageId);
        Banc.Run(() => RealtimeBench.TireBarrierCost(TestVehicles.Specs(TestVehicles.ReferenceId), stage, stageId, 2000));
    }
}
