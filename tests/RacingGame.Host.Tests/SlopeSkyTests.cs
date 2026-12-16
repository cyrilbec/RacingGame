using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/SlopeSkyChecks.cs (plan 126).</summary>
public sealed class SlopeSkyTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "température de couleur : le cœur seul convertit K en couleur, contrat et JSON de description (1900, 4000, 5600, 6500 K)")]
    public void ColorTemperatureScenarios_Verify()
    {
        ColorTemperatureScenarios.Verify(Stages);
    }
}

/// <summary>Contrôles portés de Registres/SlopeSkyChecks.cs (plan 126), jamais en parallèle (mesure d'allocation).</summary>
[Collection("Allocations")]
public sealed class SlopeSkyAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "frontend : caméra (cycle des vues, poursuite, convergence du lissage, FOV, zéro allocation)")]
    public void CameraRigScenarios_Verify()
    {
        CameraRigScenarios.Verify();
    }

    [Fact(DisplayName = "replay tv : hôte (droite de 600 m, plans 5, 1, 3, 1)")]
    public void ReplayTvScenarios_VerifyHost()
    {
        ReplayTvScenarios.VerifyHost();
    }

    [Fact(DisplayName = "vue du ciel : blocs FrameView.Sky et FrameView.Season (mode Actuel, Road Atlanta à 13 h 30 en juin, saisons de janvier et d'octobre, site absent, zéro allocation)")]
    public void SkyViewScenarios_Verify()
    {
        SkyViewScenarios.Verify(Stages);
    }

    [Fact(DisplayName = "host : frameview (tailles, absence de référence, cas Unreal, ordre des roues, version, zéro allocation)")]
    public void FrameViewScenarios_Verify()
    {
        FrameViewScenarios.Verify();
    }
}
