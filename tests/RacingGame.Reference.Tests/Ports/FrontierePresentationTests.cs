using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/FrontierePresentationChecks.cs (plan 127) : Équivalences de la frontière.</summary>
public sealed class FrontierePresentationTests
{
    [Fact(DisplayName = "frontière : équivalence rejeu et catalogues (véhicules, spéciales, scène visuelle, repère de Godot, verdicts de rejeu : exact, 2 avertissements, 2 refus, 5 erreurs)")]
    public void FrontiereRejeuScenarios_Verify()
    {
        FrontiereRejeuScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence pilote et vue (torse, tête, angles et ViewMotionPercent à 0, 100 et 200 % contre DriverBodyDynamics)")]
    public void FrontierePariteScenarios_VerifyDriverAndView()
    {
        FrontierePariteScenarios.VerifyDriverAndView();
    }
}
