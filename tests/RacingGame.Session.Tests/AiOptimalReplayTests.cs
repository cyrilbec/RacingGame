using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles portés de Registres/AiOptimalReplayChecks.cs (plan 126).</summary>
public sealed class AiOptimalReplayTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "pas léger : identique au bit à Step (dix manœuvres de l'empreinte, 400 et 1 000 Hz)")]
    public void PasLegerScenarios_Verify()
    {
        PasLegerScenarios.Verify(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "session : pas léger identique au bit (joueur, 5 adversaires, essuie-glaces, 400, 1 000 et 2 000 Hz)")]
    public void PasLegerScenarios_VerifySession()
    {
        PasLegerScenarios.VerifySession(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Replay : taille bornée d’un flux de 160 000 pas qui varient à chaque pas")]
    public void ReplayScenarios_SizeBound()
    {
        ReplayScenarios.SizeBound();
    }

    [Fact(DisplayName = "Replay : fichiers tronqués, de signature ou de version fausse, altérés ou aux comptes incohérents refusés")]
    public void ReplayScenarios_InvalidFiles()
    {
        ReplayScenarios.InvalidFiles();
    }

    [Fact(DisplayName = "Replay : compatibilité (exact, avertissement, refus)")]
    public void ReplayScenarios_Compatibility()
    {
        ReplayScenarios.Compatibility();
    }
}
