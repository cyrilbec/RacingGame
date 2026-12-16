using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles portés de Registres/TireStateChecks.cs (plan 126).</summary>
public sealed class TireStateTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "thermique pneu : couvertures en session (80 °C au départ, 25 °C sans)")]
    public void TireWarmupScenarios_BlanketsInSession()
    {
        TireWarmupScenarios.BlanketsInSession(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "interpolation entre publications espacées")]
    public void PresentationScenarios_SpacedPublications()
    {
        PresentationScenarios.SpacedPublications();
    }

    [Fact(DisplayName = "rejeu en pause : l'horloge de présentation et la rotation des roues s'arrêtent")]
    public void PresentationScenarios_PausedClockStopsAdvancing()
    {
        PresentationScenarios.PausedClockStopsAdvancing();
    }

    [Fact(DisplayName = "transmission et interpolation de la déflexion des pneus")]
    public void PresentationScenarios_TireDeflectionPresentation()
    {
        PresentationScenarios.TireDeflectionPresentation();
    }

    [Fact(DisplayName = "transmission du plat de pneu à la présentation")]
    public void PresentationScenarios_TireFlatSpotPresentation()
    {
        PresentationScenarios.TireFlatSpotPresentation();
    }

    [Fact(DisplayName = "émissions : transmission à la présentation sans interpolation")]
    public void PresentationScenarios_TireEmissionPresentation()
    {
        PresentationScenarios.TireEmissionPresentation();
    }

    [Fact(DisplayName = "transmission et interpolation des déformations de pneus (contrat)")]
    public void TireDeformationScenarios_ContractInterpolation()
    {
        TireDeformationScenarios.ContractInterpolation();
    }

    [Fact(DisplayName = "déformations de pneus : publication du solveur (Porsche 992)")]
    public void TireDeformationScenarios_SolverPublishes()
    {
        TireDeformationScenarios.SolverPublishes(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "réinitialisation de l’interpolation au changement d’essai")]
    public void PresentationScenarios_AttemptChange()
    {
        PresentationScenarios.AttemptChange();
    }
}
