using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/FrontiereClientChecks.cs (plan 126).</summary>
public sealed class FrontiereClientTests
{
    [Fact(DisplayName = "contrat d'hôte : constantes de scène (copies du contrat égales aux valeurs du cœur)")]
    public void ContratHoteScenarios_VerifyConstants()
    {
        ContratHoteScenarios.VerifyConstants();
    }
}

/// <summary>Contrôles portés de Registres/FrontiereClientChecks.cs (plan 126), jamais en parallèle (mesure d'allocation).</summary>
[Collection("Allocations")]
public sealed class FrontiereClientAllocationsTests
{
    [Fact(DisplayName = "contrat d'hôte : 0 octet par Tick (session de la fabrique, client factice sur le contrat seul)")]
    public void ContratHoteCompositionScenarios_VerifyZeroAllocation()
    {
        ContratHoteCompositionScenarios.VerifyZeroAllocation();
    }

    [Fact(DisplayName = "frontière : champs consommés : écrits par l'hôte (chaque champ feuille de FrameView, sessions factices)")]
    public void FrontiereClientScenarios_VerifyWritten()
    {
        FrontiereClientScenarios.VerifyWritten();
    }
}
