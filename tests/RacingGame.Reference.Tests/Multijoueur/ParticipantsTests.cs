using RacingGame.Harness;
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
}
