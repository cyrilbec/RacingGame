using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/FrontiereClientChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class FrontiereClientTests
{
    [Fact(DisplayName = "contrat d'hôte : composition (racine chargée par nom, même identité de type, session ouverte par IHostFactory)")]
    public void ContratHoteCompositionScenarios_VerifyComposition()
    {
        ContratHoteCompositionScenarios.VerifyComposition();
    }

    [Fact(DisplayName = "frontière : client factice (ProbeClient : RacingGame.Host seul, 10 s en pluie, collision, reset ; 0 octet par Tick et par lecture)")]
    public void FrontiereClientScenarios_VerifyDummy()
    {
        FrontiereClientScenarios.VerifyDummy();
    }

    [Fact(DisplayName = "frontière : adversaires (GameHost avec 3 adversaires : OpponentCount, SessionInfo.Opponents, poses finies, roues, 0 octet par Tick)")]
    public void FrontiereClientScenarios_VerifyOpponents()
    {
        FrontiereClientScenarios.VerifyOpponents();
    }

    [Fact(DisplayName = "hôte : adversaires IA roulent (GameHost avec 2 adversaires et la capacité de conduite : plus de 30 m depuis la grille en 5 s, 0 octet par Tick)")]
    public void FrontiereClientScenarios_VerifyAiOpponents()
    {
        FrontiereClientScenarios.VerifyAiOpponents();
    }

    [Fact(DisplayName = "hôte : vue rejouée identique (session de pluie, deux adversaires, oiseaux, 600 images, changement d'essai à l'image 300 ; empreinte de chaque champ de FrameView égale à testdata/hote-reference.txt hors masque)")]
    public void HoteReferenceVerify_Verify()
    {
        HoteReferenceVerify.Verify();
    }

    [Fact(DisplayName = "frontière : écrivain unique (chaque champ de premier niveau de FrameView a un seul écrivain : table statique disjointe, octets modifiés par chaque Publish déclarés, table fictive à deux écrivains refusée)")]
    public void EcrivainUniqueScenarios_Verify()
    {
        EcrivainUniqueScenarios.Verify();
    }
}
