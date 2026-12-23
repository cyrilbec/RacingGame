using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Plats profonds sur les quatre voitures et de 400 à 2 000 Hz : efforts et couple à la fréquence de roue, ampleur selon la profondeur, instantané et arrêt.</summary>
public sealed class TireFlatSpotLocalReferenceTests
{
    public static IEnumerable<object[]> Cars() =>
        new[] { TestVehicles.ReferenceId, TestVehicles.SecondId, "porsche_992_gt3_cup", "indycar_2026_road" }.Select(id => new object[] { id });

    [Theory(DisplayName = "plat profond : roulage à 1 000 Hz, efforts et couple à la fréquence de roue : {0}")]
    [MemberData(nameof(Cars))]
    public void Rolling_1000Hz(string id) => TireFlatSpotLocalScenarios.Rolling(TestVehicles.Specs(id), 1000);

    [Theory(DisplayName = "plat profond : roulage de la Porsche 992 à 400 et 2 000 Hz")]
    [InlineData(400)]
    [InlineData(2000)]
    public void Rolling_Rates(int hz) => TireFlatSpotLocalScenarios.Rolling(TestVehicles.Specs(TestVehicles.ReferenceId), hz);

    [Theory(DisplayName = "plat profond : l'ampleur croît avec la profondeur : {0}")]
    [MemberData(nameof(Cars))]
    public void Depths(string id) => TireFlatSpotLocalScenarios.RollingDepths(TestVehicles.Specs(id), 1000);

    [Theory(DisplayName = "plat profond : blocage réel, instantané, zéro allocation, arrêt stable : {0}")]
    [MemberData(nameof(Cars))]
    public void Snapshot(string id) => TireFlatSpotLocalScenarios.Snapshot(TestVehicles.Specs(id));
}
