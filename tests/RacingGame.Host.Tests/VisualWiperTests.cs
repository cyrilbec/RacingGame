using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/VisualWiperChecks.cs (plan 126).</summary>
public sealed class VisualWiperTests
{
    [Fact(DisplayName = "peluche capybara : visual.keychain du vehicle.json (Porsche, absente, désactivée, surcharges invalides)")]
    public void KeychainScenarios_ConfigurationPorsche()
    {
        KeychainScenarios.Configuration(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "peluche capybara : visual.keychain et visual.nodes du vehicle.json (Mercedes-AMG GT3)")]
    public void KeychainScenarios_ConfigurationMercedes()
    {
        KeychainScenarios.Configuration(TestPaths.VehicleManifest(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "pare-brise : glissement des gouttes (vitesse, vent, mouvements de la caisse)")]
    public void WindscreenScenarios_VerifyDrops()
    {
        WindscreenScenarios.VerifyDrops();
    }

    [Fact(DisplayName = "gerbe : pare-brise reçu")]
    public void WindscreenDropScenarios_SprayReceived()
    {
        WindscreenDropScenarios.SprayReceived();
    }

    [Fact(DisplayName = "pare-brise simulé : impacts")]
    public void WindscreenDropScenarios_Impacts()
    {
        WindscreenDropScenarios.Impacts();
    }

    [Fact(DisplayName = "pare-brise simulé : adhérence et gravité")]
    public void WindscreenDropScenarios_AdhesionAndGravity()
    {
        WindscreenDropScenarios.AdhesionAndGravity();
    }

    [Fact(DisplayName = "pare-brise simulé : traînée et écoulement")]
    public void WindscreenDropScenarios_DragAndFlow()
    {
        WindscreenDropScenarios.DragAndFlow();
    }

    [Fact(DisplayName = "pare-brise simulé : inertie et vibrations")]
    public void WindscreenDropScenarios_InertiaAndVibrations()
    {
        WindscreenDropScenarios.InertiaAndVibrations();
    }

    [Fact(DisplayName = "pare-brise simulé : coalescence")]
    public void WindscreenDropScenarios_Coalescence()
    {
        WindscreenDropScenarios.Coalescence();
    }

    [Fact(DisplayName = "pare-brise simulé : film et sillages")]
    public void WindscreenDropScenarios_FilmAndTrails()
    {
        WindscreenDropScenarios.FilmAndTrails();
    }

    [Fact(DisplayName = "pare-brise simulé : balai")]
    public void WindscreenDropScenarios_Blade()
    {
        WindscreenDropScenarios.Blade();
    }
}

/// <summary>Contrôles portés de Registres/VisualWiperChecks.cs (plan 126).</summary>
[Collection("Allocations")]
public sealed class VisualWiperAllocationsTests
{
    [Fact(DisplayName = "pare-brise simulé : budget")]
    public void WindscreenDropScenarios_Budget()
    {
        WindscreenDropScenarios.Budget();
    }
}
