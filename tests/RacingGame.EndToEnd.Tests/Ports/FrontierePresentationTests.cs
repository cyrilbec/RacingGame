using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/FrontierePresentationChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class FrontierePresentationTests
{
    [Fact(DisplayName = "frontière : rejeu refusé au lancement (erreur rendue par la session, aucun processus démarré)")]
    public void FrontiereRejeuScenarios_LancementRefuse()
    {
        FrontiereRejeuScenarios.LancementRefuse();
    }
}
