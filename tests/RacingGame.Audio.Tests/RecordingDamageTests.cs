using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/RecordingDamageChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class RecordingDamageAllocationsTests
{
    [Fact(DisplayName = "synthèse des chocs : déterminisme, niveaux, matières, vue, voix, allocations")]
    public void ImpactSynthScenarios_Verify()
    {
        ImpactSynthScenarios.Verify();
    }

    [Fact(DisplayName = "frottement contre un mur : silence, niveau, hauteur, déterminisme, allocations")]
    public void ScrapeSynthScenarios_Verify()
    {
        ScrapeSynthScenarios.Verify();
    }

    [Fact(DisplayName = "champ acoustique : lecture, interpolation, matière, absences")]
    public void AcousticFieldScenarios_Verify()
    {
        AcousticFieldScenarios.Verify();
    }
}

/// <summary>Contrôles portés de Registres/RecordingDamageChecks.cs (plan 126).</summary>
public sealed class RecordingDamageTests
{
    [Fact(DisplayName = "branchement des chocs : filtrage par réglage, matière, gain, frottement, Studio muet")]
    public void ImpactRoutingScenarios_Verify()
    {
        ImpactRoutingScenarios.Verify();
    }

    [Fact(DisplayName = "échantillons de choc : manifeste, paliers, variantes, fichiers absents")]
    public void ImpactSampleScenarios_Verify()
    {
        ImpactSampleScenarios.Verify();
    }

    [Fact(DisplayName = "réverbération : modèle, lissage, réglages")]
    public void ReverbScenarios_Verify()
    {
        ReverbScenarios.Verify();
    }

    [Fact(DisplayName = "réverbération appliquée : écouteur, vue, interrupteur, tentative")]
    public void ReverbScenarios_VerifyApplied()
    {
        ReverbScenarios.VerifyApplied();
    }
}
