using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/TerrainWildlifeChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class TerrainWildlifeAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "dents : sebring (champ chargé, contact et couverture aux milieux de bande)")]
    public void KerbTeethScenarios_Sebring()
    {
        KerbTeethScenarios.Sebring(Stages);
    }

    [Fact(DisplayName = "dents : long beach (champ chargé, contact, couverture, pas, hauteur et coude)")]
    public void KerbTeethScenarios_LongBeach()
    {
        KerbTeethScenarios.LongBeach(Stages);
    }

    [Fact(DisplayName = "dents : road atlanta (champ chargé, contact, couverture, pas, hauteur et coude)")]
    public void KerbTeethScenarios_RoadAtlanta()
    {
        KerbTeethScenarios.RoadAtlanta(Stages);
    }

    [Fact(DisplayName = "dents : daytona (champ chargé, contact, couverture, pas, hauteur et coude)")]
    public void KerbTeethScenarios_Daytona()
    {
        KerbTeethScenarios.Daytona(Stages);
    }

    [Fact(DisplayName = "dalles : sebring (paquet chargé, chaque joint répond)")]
    public void SlabJointScenarios_Sebring()
    {
        SlabJointScenarios.Sebring(Stages);
    }
}
