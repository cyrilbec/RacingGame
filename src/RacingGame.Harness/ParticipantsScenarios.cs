using RacingGame.Race.Protocol;

namespace RacingGame.Harness;

/// <summary>
/// Arrivée d'un humain en cours de course (plan 139, contrat-participants.md, sections 3 et 6) : ovale, course de 3 tours, 2 IA, 1 000 Hz, le client A au départ,
/// le client B arrive à 20 s. Mesure : la durée de l'instantané de la piste, la place de B dans le classement de A à son apparition, les contacts de A et de B
/// pendant les 5 s sans contact, les messages de cellules par pas du serveur et les pas de A.
/// </summary>
public static class ParticipantsScenarios
{
    public const int AiCount = 2, Hz = 1000, RaceLaps = 3;
    public const double JoinSeconds = 20, Seconds = 36;

    /// <param name="TrackSyncedSeconds">Secondes vraies de l'arrivée de B au dernier morceau de l'instantané de la piste.</param>
    /// <param name="BListed">B figure dans le classement reçu par A, puis dans celui reçu par B.</param>
    /// <param name="BPosition">Place de B dans le classement de A à sa première apparition, avec le nombre de voitures classées à cet instant.</param>
    /// <param name="GhostWindow">Pas de début et de fin de la fenêtre sans contact de B (serveur).</param>
    /// <param name="GhostContacts">Paires résolues par la session de A et par celle de B pendant cette fenêtre.</param>
    /// <param name="MaxCellMessagesInStep">Plus grand nombre de messages de cellules envoyés par le serveur en un pas.</param>
    /// <param name="SnapshotMessages">Morceaux de l'instantané de la piste envoyés à B ; <paramref name="SnapshotChunksReceived"/> : reçus par B.</param>
    public sealed record ArriveeResult(double TrackSyncedSeconds, bool[] BListed, int BPosition, int BCount, long[] GhostWindow, long[] GhostContacts,
        int MaxCellMessagesInStep, long SnapshotMessages, long SnapshotChunksReceived, long[] Dropped, long[] Steps, long ServerSteps, int[] RemoteCars);

    public static ArriveeResult Arrivee() => Arrivee("oval", wet: false, JoinSeconds, Seconds);

    /// <param name="stage">« oval », ou un circuit : l'instantané porte alors toute la grille de gomme et d'eau.</param>
    public static ArriveeResult Arrivee(string stage, bool wet, double joinSeconds, double seconds)
    {
        NetworkRigSetup setup = new(stage, HarnessLoader.ReferenceVehicle, Hz, AiCount, 1, new NetworkConditions(1, 0, 0, 0, 1), [0],
            RaceLaps: stage == "oval" ? RaceLaps : 0, ComposeNetwork: true, Wet: wet, Rubber: wet);
        using NetworkRig rig = new(setup);
        RigClient a = rig.Clients[0];
        rig.RunFor(joinSeconds);

        int bPosition = 0, bCount = 0;
        bool seenInA = false, seenInB = false;
        RigClient? b = null;
        rig.AfterClientStep = who =>
        {
            if (b is null) return;
            bool isA = who == a;
            if (!isA && who != b) return;
            if (isA ? seenInA : seenInB) return;
            RacingGame.Session.Race.RaceStatus status = who.Race;
            ReadOnlySpan<RacingGame.Race.Protocol.StandingsEntry> entries = status.Entries;
            for (int i = 0; i < status.Count && i < entries.Length; i++)
            {
                if (entries[i].Participant != b.Id.Value) continue;
                if (isA) { seenInA = true; bPosition = entries[i].Position; bCount = status.Count; }
                else seenInB = true;
                return;
            }
        };
        b = rig.AddClient();

        long[] window = [0, 0];
        long[] contacts = [0, 0];
        long aBefore = 0, bBefore = 0;
        bool done = false;
        double end = joinSeconds + seconds;
        while (rig.TrueSeconds < end)
        {
            rig.RunFor(.05);
            long until = rig.RaceServer.GhostEndStep(b.Id);
            if (until <= 0) continue;
            long now = rig.Server.Steps;
            if (window[0] == 0)
            {
                window[0] = until - (long)RacingGame.Session.PhysicsSession.GhostSeconds * Hz;
                window[1] = until;
                aBefore = a.Session.CarContactCount;
                bBefore = b.Session.CarContactCount;
            }
            if (!done && now >= until)
            {
                contacts[0] = a.Session.CarContactCount - aBefore;
                contacts[1] = b.Session.CarContactCount - bBefore;
                done = true;
            }
        }
        return new ArriveeResult(b.TrackSyncedAfterSeconds, [seenInA, seenInB], bPosition, bCount, window, contacts,
            rig.RaceServer.MaxCellMessagesInStep, rig.RaceServer.SnapshotMessages, b.Session.TrackEffects!.SnapshotChunks,
            [rig.Server.Dropped, a.Dropped, b.Dropped], [a.Steps, b.Steps], rig.Server.Steps, [a.RemoteCars, b.RemoteCars]);
    }
}
