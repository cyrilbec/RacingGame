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

    public static ArriveeResult Arrivee(RigTransport transport) => Arrivee("oval", wet: false, JoinSeconds, Seconds, transport);

    public static ArriveeResult Arrivee(string stage, bool wet, double joinSeconds, double seconds) => Arrivee(stage, wet, joinSeconds, seconds, RigTransport.Simulated);

    /// <param name="stage">« oval », ou un circuit : l'instantané porte alors toute la grille de gomme et d'eau.</param>
    public static ArriveeResult Arrivee(string stage, bool wet, double joinSeconds, double seconds, RigTransport transport)
    {
        NetworkRigSetup setup = new(stage, HarnessLoader.ReferenceVehicle, Hz, AiCount, 1, new NetworkConditions(1, 0, 0, 0, 1), [0],
            RaceLaps: stage == "oval" ? RaceLaps : 0, ComposeNetwork: true, Wet: wet, Rubber: wet, Transport: transport);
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

    public const double DisconnectSeconds = 30, ReconnectSeconds = 40, ReconnectRunSeconds = 8;

    /// <param name="LeftSeenSeconds">Temps vrai où la voiture de B disparaît chez A (nombre de voitures distantes qui baisse), -1 si elle ne disparaît pas.</param>
    /// <param name="Cars">Voitures distantes de A : juste avant la déconnexion, après le <c>Left</c>, à la fin.</param>
    /// <param name="Progress">Chiffres de B avant la déconnexion, puis juste après la reprise : tours, avertissements, pénalité (ms), progression (m).</param>
    /// <param name="OldAddressBound">Participant encore lié à l'ancienne adresse de B après la reprise (-1 : déliée) ; <paramref name="NewAddressBound"/> : à la nouvelle.</param>
    /// <param name="Intruder">Poignée de main du troisième client (jeton inconnu) : état et raison du refus.</param>
    /// <param name="GhostWindow">Pas du serveur à la reconnexion de B, et fin de sa fenêtre sans contact.</param>
    public sealed record ReconnexionResult(double LeftSeenSeconds, int[] Cars, ParticipantId IdBefore, ParticipantId IdAfter, bool Resumed, bool SameToken,
        int[] ProgressBefore, int[] ProgressAfter, double MetersBefore, double MetersAfter, int OldAddressBound, int NewAddressBound,
        double TrackSyncedSeconds, JoinState IntruderState, JoinRefusal IntruderRefusal, long[] GhostWindow, long[] Dropped, long[] Steps, long ServerSteps, bool LeftOnServer);

    public static ReconnexionResult Reconnexion() => Reconnexion(RigTransport.Simulated);

    public static ReconnexionResult Reconnexion(RigTransport transport)
    {
        NetworkRigSetup setup = new("oval", HarnessLoader.ReferenceVehicle, Hz, AiCount, 2, new NetworkConditions(1, 0, 0, 0, 1), [0, 0],
            RaceLaps: RaceLaps, ComposeNetwork: true, Transport: transport);
        using NetworkRig rig = new(setup);
        RigClient a = rig.Clients[0], b = rig.Clients[1];
        ParticipantId id = b.Id;
        double leftSeen = -1;
        int carsBefore = 0;
        bool disconnected = false;
        rig.AfterClientStep = who =>
        {
            if (who != a || !disconnected || leftSeen >= 0) return;
            if (a.RemoteCars < carsBefore) leftSeen = rig.TrueSeconds;
        };

        rig.RunFor(DisconnectSeconds);
        byte[] token = b.Remote.Token.ToArray();
        int oldAddress = rig.RaceServer.AddressOf(id);
        carsBefore = a.RemoteCars;
        int[] before = Standing(a, id);
        double metersBefore = rig.RaceServer.Director.ProgressOf(id.Value);
        b.Disconnect();
        disconnected = true;
        rig.RunFor(ReconnectSeconds - DisconnectSeconds);
        int carsAfterLeft = a.RemoteCars;
        bool leftOnServer = rig.RaceServer.HasLeft(id);

        long reconnectStep = rig.Server.Steps;
        b.Reconnect();
        RigClient intruder = rig.AddClient(previousToken: Enumerable.Repeat((byte)0x5A, JoinPayloads.TokenBytes).ToArray());
        rig.RunFor(.1);
        int[] after = Standing(a, id);
        double metersAfter = rig.RaceServer.Director.ProgressOf(id.Value);
        int oldBound = rig.RaceServer.ParticipantAt(new ParticipantId((byte)oldAddress));
        rig.RunFor(ReconnectRunSeconds);
        int newAddress = rig.RaceServer.AddressOf(id);
        int newBound = newAddress >= 0 ? rig.RaceServer.ParticipantAt(new ParticipantId((byte)newAddress)) : -1;
        if (newAddress == oldAddress) newBound = -2;
        long ghostEnd = rig.RaceServer.GhostEndStep(id);
        return new ReconnexionResult(leftSeen, [carsBefore, carsAfterLeft, a.RemoteCars], id, b.Remote.Participant, b.Remote.Resumed,
            token.AsSpan().SequenceEqual(b.Remote.Token), before, after, metersBefore, metersAfter, oldBound, newBound, b.TrackSyncedAfterSeconds,
            intruder.Remote.State, intruder.Remote.Refusal, [reconnectStep, ghostEnd], [rig.Server.Dropped, a.Dropped], [a.Steps, b.Steps], rig.Server.Steps, leftOnServer);
    }

    public const double TeleportStartSeconds = 20, TeleportEverySeconds = 3, TeleportMeters = 50, CheatSeconds = 90;
    /// <summary>Aux masses réelles, à l'allure 1 le pilote dépasse la limite, perd du temps et ne rejoint plus l'IA ; à 0,97 il la touche vers 75 s.</summary>
    public const float HonestPace = .97f;

    /// <param name="Violations">Violations comptées par le serveur pour A, puis pour B.</param>
    /// <param name="ByKind">Pour B : vitesse, gain de vitesse, téléportation.</param>
    /// <param name="FirstWarningSeconds">Temps de course (secondes de pas du serveur) du premier avertissement de B et de son exclusion, -1 sans.</param>
    /// <param name="Laps">Tours comptés par le directeur pour A, puis pour B ; <paramref name="BProgressMeters"/> : progression cumulée de B (téléportations comprises).</param>
    /// <param name="BWarnings">Avertissements de B dans le directeur ; <paramref name="BPenaltyMs"/> : sa pénalité.</param>
    /// <param name="ReadmitState">État de la poignée de main d'un client qui revient avec le jeton de B après son exclusion, et la raison du refus.</param>
    public sealed record VraisemblanceResult(int[] Violations, int[] ByKind, double FirstWarningSeconds, double ExcludedSeconds, long AContacts, int[] Laps, double BProgressMeters,
        int BWarnings, int BPenaltyMs, bool BLeftOnServer, JoinState ReadmitState, JoinRefusal ReadmitRefusal, long[] Dropped, long[] Steps, long ServerSteps);

    /// <summary>Ovale, 3 tours, 2 IA, client honnête A et client B dont la connexion de test déplace de 50 m vers l'avant ses états postés, toutes les 3 s à partir de 20 s.</summary>
    public static VraisemblanceResult Vraisemblance()
    {
        NetworkRigSetup setup = new("oval", HarnessLoader.ReferenceVehicle, Hz, AiCount, 2, new NetworkConditions(1, 0, 0, 0, 1), [0, 0],
            RaceLaps: RaceLaps, ComposeNetwork: true, HumanPace: h => h == 0 ? HonestPace : .8f);
        using NetworkRig rig = new(setup);
        RigClient a = rig.Clients[0], b = rig.Clients[1];
        System.Numerics.Vector3 offset = default;
        long nextEvent = (long)(TeleportStartSeconds * Hz), every = (long)(TeleportEverySeconds * Hz);
        b.Tamper = message =>
        {
            long step = message.Header.EmitStep;
            if (step >= nextEvent)
            {
                nextEvent += every;
                System.Numerics.Vector3 v = message.State.LinearVelocityMps;
                System.Numerics.Vector3 forward = v.Length() > 1f ? v / v.Length() : System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, message.State.Orientation);
                offset += (float)TeleportMeters * System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(forward.X, forward.Y, 0f));
            }
            return message with { State = message.State with { PositionMeters = message.State.PositionMeters + offset } };
        };
        rig.RunFor(CheatSeconds);
        RacingGame.Race.Server.Plausibility p = rig.RaceServer.Plausibility!;
        RacingGame.Race.Server.RaceDirector director = rig.RaceServer.Director;
        RigClient again = rig.AddClient(previousToken: b.Remote.Token.ToArray());
        rig.RunFor(.1);
        return new VraisemblanceResult([p.Violations(a.Id.Value), p.Violations(b.Id.Value)],
            [p.Violations(b.Id.Value, RacingGame.Race.Server.PlausibilityViolation.Speed), p.Violations(b.Id.Value, RacingGame.Race.Server.PlausibilityViolation.Gain), p.Violations(b.Id.Value, RacingGame.Race.Server.PlausibilityViolation.Teleport)],
            p.FirstWarningStep(b.Id.Value) < 0 ? -1 : (double)p.FirstWarningStep(b.Id.Value) / Hz, p.ExcludedStep(b.Id.Value) < 0 ? -1 : (double)p.ExcludedStep(b.Id.Value) / Hz,
            a.Session.CarContactCount, [director.LapsOf(a.Id.Value), director.LapsOf(b.Id.Value)], director.ProgressOf(b.Id.Value),
            rig.RaceServer.Director.WarningsOf(b.Id.Value), rig.RaceServer.Director.PenaltyMsOf(b.Id.Value), rig.RaceServer.HasLeft(b.Id),
            again.Remote.State, again.Remote.Refusal, [rig.Server.Dropped, a.Dropped], [a.Steps], rig.Server.Steps);
    }

    // Tours, avertissements et pénalité (ms) de B dans le classement de A.
    private static int[] Standing(RigClient viewer, ParticipantId participant)
    {
        RacingGame.Session.Race.RaceStatus status = viewer.Race;
        ReadOnlySpan<RacingGame.Race.Protocol.StandingsEntry> entries = status.Entries;
        for (int i = 0; i < status.Count && i < entries.Length; i++)
            if (entries[i].Participant == participant.Value) return [entries[i].LapsCompleted, entries[i].Warnings, entries[i].PenaltyMs];
        return [-1, -1, -1];
    }
}
