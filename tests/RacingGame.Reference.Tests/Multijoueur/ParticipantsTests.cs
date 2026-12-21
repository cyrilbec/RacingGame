using RacingGame.Harness;
using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>Plan 139, prompt 05 (contrat-participants.md, section 3 et scénario « Arrivée » du § 6) : un humain arrive en cours de course.</summary>
public sealed class ParticipantsTests(ITestOutputHelper output)
{
    private static readonly Lazy<ParticipantsScenarios.ArriveeResult> Arrivee = new(ParticipantsScenarios.Arrivee);

    [Fact(DisplayName = "arrivée : la piste est synchronisée en moins de 2 s, au plus 16 morceaux par pas du serveur")]
    public void PisteSynchronisee()
    {
        ParticipantsScenarios.ArriveeResult r = Arrivee.Value;
        output.WriteLine($"piste synchronisée en {r.TrackSyncedSeconds * 1000:F1} ms, {r.SnapshotMessages} morceaux envoyés, {r.SnapshotChunksReceived} reçus, au plus {r.MaxCellMessagesInStep} par pas");
        Assert.InRange(r.TrackSyncedSeconds, 0.0, 2.0);
        Assert.True(r.TrackSyncedSeconds > 0, "TrackSynced doit attendre le dernier morceau");
        Assert.True(r.SnapshotMessages >= 1);
        Assert.True(r.MaxCellMessagesInStep <= 16, $"{r.MaxCellMessagesInStep} messages de cellules en un pas");
    }

    [Fact(DisplayName = "arrivée : B est dernier du classement à son apparition et figure dans celui de A et le sien")]
    public void BClasse()
    {
        ParticipantsScenarios.ArriveeResult r = Arrivee.Value;
        Assert.All(r.BListed, listed => Assert.True(listed));
        Assert.True(r.BCount >= 4, $"{r.BCount} voitures classées");
        Assert.Equal(r.BCount, r.BPosition);
    }

    [Fact(DisplayName = "arrivée : aucun contact appliqué avec B pendant ses 5 s sans contact")]
    public void CinqSecondesSansContact()
    {
        ParticipantsScenarios.ArriveeResult r = Arrivee.Value;
        output.WriteLine($"fenêtre {r.GhostWindow[0]} à {r.GhostWindow[1]} ; paires résolues A {r.GhostContacts[0]}, B {r.GhostContacts[1]}");
        Assert.Equal(5 * ParticipantsScenarios.Hz, r.GhostWindow[1] - r.GhostWindow[0]);
        Assert.All(r.GhostContacts, n => Assert.Equal(0, n));
    }

    [Fact(DisplayName = "arrivée : A fait tous ses pas sans trou, aucun message ignoré, B voit toutes les voitures")]
    public void ASansTrou()
    {
        ParticipantsScenarios.ArriveeResult r = Arrivee.Value;
        long expected = (long)((ParticipantsScenarios.JoinSeconds + ParticipantsScenarios.Seconds) * ParticipantsScenarios.Hz);
        Assert.Equal(expected, r.ServerSteps);
        Assert.Equal(expected, r.Steps[0]);
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Assert.Equal(ParticipantsScenarios.AiCount + 1, r.RemoteCars[1]);
        Assert.Equal(ParticipantsScenarios.AiCount + 1, r.RemoteCars[0]);
    }

    private static readonly Lazy<ParticipantsScenarios.ReconnexionResult> Reconnexion = new(ParticipantsScenarios.Reconnexion);

    [Fact(DisplayName = "reconnexion : Left reçu par A entre 33 s et 33,5 s, la voiture de B disparaît chez A")]
    public void LeftApresTroisSecondes()
    {
        ParticipantsScenarios.ReconnexionResult r = Reconnexion.Value;
        output.WriteLine($"Left vu à {r.LeftSeenSeconds:F3} s, voitures distantes chez A : {string.Join(" -> ", r.Cars)}");
        Assert.True(r.LeftOnServer);
        Assert.InRange(r.LeftSeenSeconds, 33.0, 33.5);
        Assert.Equal(r.Cars[0] - 1, r.Cars[1]);
    }

    [Fact(DisplayName = "reconnexion : B revient avec son jeton, même identifiant, progression conservée, de nouveau visible chez A")]
    public void ReprisePourB()
    {
        ParticipantsScenarios.ReconnexionResult r = Reconnexion.Value;
        output.WriteLine($"avant {string.Join("/", r.ProgressBefore)} {r.MetersBefore:F1} m, après {string.Join("/", r.ProgressAfter)} {r.MetersAfter:F1} m ; piste en {r.TrackSyncedSeconds * 1000:F1} ms ; fenêtre {r.GhostWindow[0]} à {r.GhostWindow[1]}");
        Assert.Equal(r.IdBefore, r.IdAfter);
        Assert.True(r.Resumed);
        Assert.True(r.SameToken);
        Assert.True(r.ProgressBefore[0] >= 0, "B figure au classement avant la déconnexion");
        Assert.True(r.ProgressAfter[0] >= r.ProgressBefore[0], "tours conservés");
        Assert.True(r.ProgressAfter[1] >= r.ProgressBefore[1], "avertissements conservés");
        Assert.True(r.ProgressAfter[2] >= r.ProgressBefore[2], "pénalités conservées");
        Assert.True(r.MetersAfter >= r.MetersBefore - 1, $"progression {r.MetersBefore:F1} m puis {r.MetersAfter:F1} m");
        Assert.InRange(r.TrackSyncedSeconds, 0.0, 2.0);
        Assert.Equal(r.Cars[0], r.Cars[2]);
        Assert.Equal(-1, r.OldAddressBound);
        Assert.Equal(r.IdBefore.Value, r.NewAddressBound);
        Assert.InRange(r.GhostWindow[1] - r.GhostWindow[0], 5 * ParticipantsScenarios.Hz, 5 * ParticipantsScenarios.Hz + 50);
    }

    [Fact(DisplayName = "reconnexion : un troisième client avec un jeton inconnu est refusé, A fait tous ses pas")]
    public void JetonInconnu()
    {
        ParticipantsScenarios.ReconnexionResult r = Reconnexion.Value;
        Assert.Equal(JoinState.Refused, r.IntruderState);
        Assert.Equal(JoinRefusal.BadToken, r.IntruderRefusal);
        Assert.Equal(r.ServerSteps, r.Steps[0]);
        Assert.Equal(0, r.Dropped[0]);
        Assert.Equal(0, r.Dropped[1]);
    }

    private static readonly Lazy<ParticipantsScenarios.ArriveeResult> Sebring = new(() => ParticipantsScenarios.Arrivee("sebring", wet: true, 1, 1));

    [Fact(DisplayName = "arrivée sous la pluie à Sebring : toute la grille de gomme et d'eau en moins de 2 s, au plus 16 morceaux par pas")]
    public void PisteComplete()
    {
        ParticipantsScenarios.ArriveeResult r = Sebring.Value;
        output.WriteLine($"piste synchronisée en {r.TrackSyncedSeconds * 1000:F1} ms, {r.SnapshotMessages} morceaux envoyés, {r.SnapshotChunksReceived} reçus, au plus {r.MaxCellMessagesInStep} par pas");
        Assert.InRange(r.TrackSyncedSeconds, 0.0, 2.0);
        Assert.True(r.SnapshotMessages > 100, $"{r.SnapshotMessages} morceaux");
        Assert.True(r.SnapshotChunksReceived >= r.SnapshotMessages, $"{r.SnapshotChunksReceived} morceaux reçus sur {r.SnapshotMessages}");
        Assert.True(r.MaxCellMessagesInStep <= 16, $"{r.MaxCellMessagesInStep} messages de cellules en un pas");
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
    }

    private static readonly Lazy<ParticipantsScenarios.VraisemblanceResult> Vraisemblance = new(ParticipantsScenarios.Vraisemblance);

    [Fact(DisplayName = "vraisemblance : le client honnête n'a aucune violation et touche une IA, tous ses pas sont faits")]
    public void HonneteSansAlerte()
    {
        ParticipantsScenarios.VraisemblanceResult r = Vraisemblance.Value;
        output.WriteLine($"A : {r.Violations[0]} violations, {r.AContacts} contacts, {r.Laps[0]} tours");
        Assert.True(r.AContacts >= 1, $"{r.AContacts} contacts de A");
        Assert.Equal(0, r.Violations[0]);
        Assert.Equal(r.ServerSteps, r.Steps[0]);
        Assert.Equal(0, r.Dropped[0]);
    }

    [Fact(DisplayName = "vraisemblance : B averti avant 35 s, exclu avant 80 s, aucun tour téléporté compté, jeton refusé ensuite")]
    public void TricheurExclu()
    {
        ParticipantsScenarios.VraisemblanceResult r = Vraisemblance.Value;
        output.WriteLine($"B : {r.Violations[1]} violations (vitesse/gain/téléportation {string.Join("/", r.ByKind)}), averti à {r.FirstWarningSeconds:F2} s, exclu à {r.ExcludedSeconds:F2} s, {r.BWarnings} avertissements, {r.BPenaltyMs} ms, {r.Laps[1]} tours, progression {r.BProgressMeters:F0} m");
        Assert.InRange(r.FirstWarningSeconds, 20.0, 35.0);
        Assert.InRange(r.ExcludedSeconds, 20.0, 80.0);
        Assert.True(r.ByKind[2] >= 10, $"{r.ByKind[2]} téléportations");
        Assert.True(r.BLeftOnServer);
        Assert.True(r.BWarnings >= 1);
        Assert.True(r.BPenaltyMs >= 5000);
        Assert.Equal(0, r.Laps[1]);
        Assert.Equal(JoinState.Refused, r.ReadmitState);
        Assert.Equal(JoinRefusal.Excluded, r.ReadmitRefusal);
    }
}
