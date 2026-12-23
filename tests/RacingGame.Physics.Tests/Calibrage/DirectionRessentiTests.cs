using System.Text.Json.Nodes;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Chantier « ressenti » de la direction : chasse mécanique au sol réduite, assistance linéaire à saturation, poids par voiture.</summary>
public sealed class DirectionRessentiTests
{
    private const double Knee = 40, Low = 0.35, High = 0;

    [Fact(DisplayName = "direction : l'assistance linéaire à saturation retire une part de l'effort puis un maximum constant")]
    public void LinearSaturatingAssist()
    {
        double maximum = Low * Knee;
        foreach (double column in new[] { 6d, 30d, 54d, 90d, -90d })
        {
            SteeringDynamics.SolveAssist(column, true, Knee, Low, High, out double bar, out double assist);
            Assert.True(Math.Abs(bar + assist - column) < 1e-4, $"T_barre + A = T_colonne ({column})");
            Assert.True(Math.Abs(assist) <= maximum + 1e-9, $"assistance bornée à {maximum} N·m ({column})");
            if (Math.Abs(column) <= Knee * (1 + Low)) Assert.True(Math.Abs(bar - column / (1 + Low)) < 1e-6, $"linéaire sous la saturation ({column})");
            else Assert.True(Math.Abs(Math.Abs(bar) - (Math.Abs(column) - maximum)) < 1e-6, $"assistance constante au-delà ({column})");
        }
        SteeringDynamics.SolveAssist(30, false, Knee, Low, High, out double plain, out double none);
        Assert.True(plain == 30 && none == 0, "sans assistance, T_barre = T_colonne");
    }

    // GT3 R : chasse de 40 mm (avant 29 mm, voir docs/force-feedback.md, « Rappel de l'arrière ») : à poids égal le rappel de l'arrière gagne
    // 24 % de plus qu'à 29 mm ; AMG et Cup restent à 28 à 30 mm.
    [Theory(DisplayName = "direction : chasse mécanique au sol, assistance et poids livrés")]
    [InlineData("2024_porsche_992_gt3_r", true, 39f, 41f)]
    [InlineData("mercedes_amg_gt3", true, 28f, 30f)]
    [InlineData("porsche_992_gt3_cup", false, 28f, 30f)]
    public void ShippedFrontGeometryAndAssist(string id, bool assisted, float minTrailMm, float maxTrailMm)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(TestPaths.VehicleManifest(id)))!;
        JsonNode kinematics = root["physics"]!["suspension"]!["front"]!["kinematics"]!;
        float[] upper = kinematics["upperOuter"]!.AsArray().Select(v => (float)v!).ToArray();
        float[] lower = kinematics["lowerOuter"]!.AsArray().Select(v => (float)v!).ToArray();
        float[] wheel = kinematics["wheelCenter"]!.AsArray().Select(v => (float)v!).ToArray();
        float groundX = lower[0] + (0f - lower[2]) / (upper[2] - lower[2]) * (upper[0] - lower[0]);
        float trailMm = (groundX - wheel[0]) * 1000f;
        Assert.InRange(trailMm, minTrailMm, maxTrailMm);

        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id)).Physics.ToVehicleSpecs();
        SteeringAssistSpecs? assist = specs.Steering!.Value.Assist;
        Assert.Equal(assisted, assist is not null);
        if (assist is { } curve) Assert.True(curve.HighSlope == 0f && curve.LowSlope * curve.KneeNm is >= 10f and <= 20f, "saturation de 10 à 20 N·m");
        Assert.Equal(0.07f, specs.Steering.Value.System.FrictionNm);
        Assert.InRange(specs.Cockpit!.SteeringWeight!.Value, 0.2f, 0.5f);
    }
}
