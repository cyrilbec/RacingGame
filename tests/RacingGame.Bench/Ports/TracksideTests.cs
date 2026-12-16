using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Sites porte:Bench portés de Registres/TracksideChecks.cs (plan 127).</summary>
[Collection("Horloge")]
public sealed class TracksideTests
{
    public static IEnumerable<TheoryDataRow<int>> Cadences() =>
        new[] { 1000, 2000 }.Select(hz => new TheoryDataRow<int>(hz) { TestDisplayName = $"barrières pneus : cadence chargée {hz} Hz" });

    public static IEnumerable<TheoryDataRow<int, bool>> Pilotes() =>
        new[] { 1000, 2000 }.SelectMany(hz => new[] { false, true }.Select(loaded => new TheoryDataRow<int, bool>(hz, loaded)
        {
            TestDisplayName = $"pilote Sebring {hz} Hz {(loaded ? "chargé" : "référence")}",
        }));

    [Theory]
    [MemberData(nameof(Cadences))]
    public void RealtimeBench_TireBarrierCadence(int hz) => Banc.Run(() => RealtimeBench.TireBarrierCadence(TestVehicles.Specs(TestVehicles.ReferenceId), hz));

    [Theory]
    [MemberData(nameof(Pilotes))]
    public void RealtimeBench_TracksidePilot(int hz, bool loaded) => Banc.Run(() => RealtimeBench.TracksidePilot(TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value, hz, loaded));
}
