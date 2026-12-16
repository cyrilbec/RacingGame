using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/TerrainWildlifeChecks.cs (plan 126).</summary>
[Collection("Allocations")]
public sealed class TerrainWildlifeAllocationsTests
{
    [Fact(DisplayName = "météo : échelle d'intensité, interpolation, préréglages, Random, validation, zéro allocation")]
    public void Weather_Verify()
    {
        WeatherScenarios.Verify();
    }

    [Fact(DisplayName = "dents : profil, valeurs de référence, bornes, allocation et coude")]
    public void KerbTeeth_Verify()
    {
        KerbTeethScenarios.Verify();
    }

    [Fact(DisplayName = "dalles : profil (valeurs de référence du contrat)")]
    public void SlabJoint_Profil()
    {
        SlabJointScenarios.Profil();
    }

    [Fact(DisplayName = "dalles : lecture (bornes refusées)")]
    public void SlabJoint_Lecture()
    {
        SlabJointScenarios.Lecture();
    }

    [Fact(DisplayName = "dalles : allocation (0 octet sur 10 000 requêtes)")]
    public void SlabJoint_Allocation()
    {
        SlabJointScenarios.Allocation();
    }
}
