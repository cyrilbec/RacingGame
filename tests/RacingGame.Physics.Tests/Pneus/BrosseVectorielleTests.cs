using RacingGame.Physics.Components.Tires;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Calcul rapide de la brosse (noyaux à voies fixes, raccourcis d'éléments adhérents) : même résultat au bit que le calcul de référence élément par élément, de même ordre de sommation, quel que soit le nombre d'éléments.</summary>
public sealed class BrosseVectorielleTests
{
    public static IEnumerable<TheoryDataRow<string, int>> Cas() =>
        new[] { TestVehicles.ReferenceId, "porsche_992_gt3_cup", TestVehicles.SecondId, "indycar_2026_road" }
            .SelectMany(vehicle => new[] { 32, 10, 1, 7, 13, 20 }.Select(elements => new TheoryDataRow<string, int>(vehicle, elements)
            {
                TestDisplayName = $"calcul rapide de la brosse = calcul de référence au bit près : {vehicle}, {elements} éléments",
            }));

    [Theory]
    [MemberData(nameof(Cas))]
    public void Le_calcul_rapide_est_identique_au_bit_au_calcul_de_reference(string vehicle, int elements)
    {
        var specs = TestVehicles.Specs(vehicle);
        ulong reference = BrushSweep.Run(specs, elements, fast: false), fast = BrushSweep.Run(specs, elements, fast: true);
        Assert.Equal(reference, fast);
    }

    [Fact(DisplayName = "empreinte du balayage, comparable entre deux versions du code (information)")]
    public void Empreinte_du_balayage()
    {
        foreach (string vehicle in new[] { TestVehicles.ReferenceId, "porsche_992_gt3_cup", TestVehicles.SecondId, "indycar_2026_road" })
            foreach (int elements in new[] { 32, 10 })
                Console.WriteLine($"BRUSHHASH {vehicle} {elements} {BrushSweep.Run(TestVehicles.Specs(vehicle), elements, fast: null):X16}");
    }
}
