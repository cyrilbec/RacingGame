using System.Buffers.Binary;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Revue du plan 139 : le serveur ne relaie que les journaux de piste bien formés de la voiture de la connexion (contrat-piste.md, section 4 ; contrat-participants.md, section 2).</summary>
public sealed class RevueJournauxTests
{
    private sealed class ScriptedLink : IRaceConnection
    {
        private readonly Queue<Action<IRaceMessageSink>> _inbox = new();
        public readonly List<(PayloadKind Kind, byte[] Bytes)> Relayed = [];
        public ParticipantId Local => ParticipantId.Server;
        public int LatencySteps => 1;
        public long Dropped => 0;

        public void Send(byte address, PayloadKind kind, byte[] bytes) =>
            _inbox.Enqueue(sink => sink.OnPayload(new PayloadMessage(new MessageHeader(new ParticipantId(address), ParticipantId.Server, 1, 0, 0), kind, 1, bytes.Length), bytes));

        public void Post(in CarDescriptionMessage message) { }
        public void Post(in CarStateMessage message) { }
        public void Post(in ContactMessage message) { }
        public void Post(in TrackEffectsMessage message) { }
        public void Post(in RaceEventMessage message) { }
        public void Post(in StandingsMessage message) { }
        public void Post(in ClockMessage message) { }
        public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload)
        {
            if (message.Kind == PayloadKind.TrackJournals) Relayed.Add((message.Kind, payload.ToArray()));
        }

        public int Drain(long step, IRaceMessageSink sink)
        {
            int count = 0;
            while (_inbox.Count > 0) { _inbox.Dequeue()(sink); count++; }
            return count;
        }
    }

    // Un message de journaux vide pour chacune des voitures données : en-tête, puis par voiture son identifiant et trois compteurs à zéro.
    private static byte[] Journals(params byte[] cars)
    {
        byte[] bytes = new byte[TrackPayloads.JournalHeaderBytes + cars.Length * TrackPayloads.CarBlockBytes];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, 100);
        bytes[8] = (byte)cars.Length;
        for (int i = 0; i < cars.Length; i++) bytes[TrackPayloads.JournalHeaderBytes + i * TrackPayloads.CarBlockBytes] = cars[i];
        return bytes;
    }

    private static (RaceServer Server, ScriptedLink Link) NewServer(out ParticipantId human)
    {
        ScriptedLink link = new();
        RaceServer server = new(link, null, new RaceDirector());
        server.UseSessionSecrets(new SeededSessionSecrets(3));
        server.UseTrack(new ServerTrack(null, null, 100));
        byte[] request = new byte[JoinPayloads.RequestBytes];
        JoinPayloads.WriteRequest(request, server.SessionKey, new byte[JoinPayloads.TokenBytes]);
        link.Send(128, PayloadKind.JoinRequest, request);
        server.AdvanceStep(1);
        human = new ParticipantId((byte)server.ParticipantAt(new ParticipantId(128)));
        return (server, link);
    }

    [Fact(DisplayName = "revue : les journaux de la voiture de la connexion sont relayés, ceux d'une autre voiture ou mal formés sont ignorés")]
    public void OnlyOwnWellFormedJournalsAreRelayed()
    {
        (RaceServer server, ScriptedLink link) = NewServer(out ParticipantId human);
        using (server)
        {
            byte own = human.Value;
            link.Send(128, PayloadKind.TrackJournals, Journals(own));
            server.AdvanceStep(2);
            Assert.Single(link.Relayed);
            Assert.Equal(0, server.Spoofed);

            link.Send(128, PayloadKind.TrackJournals, Journals((byte)(own + 7)));
            link.Send(128, PayloadKind.TrackJournals, Journals(own, (byte)(own + 7)));
            server.AdvanceStep(3);
            Assert.Single(link.Relayed);
            Assert.Equal(2, server.Spoofed);

            byte[] truncated = Journals(own);
            link.Send(128, PayloadKind.TrackJournals, truncated[..^3]);
            byte[] trailing = [.. Journals(own), 0];
            link.Send(128, PayloadKind.TrackJournals, trailing);
            server.AdvanceStep(4);
            Assert.Single(link.Relayed);
            Assert.Equal(2, server.MalformedPayloads);

            // Une valeur non finie empoisonnerait l'eau du serveur : un volume NaN est refusé.
            byte[] poisoned = Journals(own);
            byte[] nan = new byte[poisoned.Length + TrackPayloads.VolumeBytes];
            poisoned.CopyTo(nan, 0);
            BinaryPrimitives.WriteInt32LittleEndian(nan.AsSpan(TrackPayloads.JournalHeaderBytes + 1), 1);
            BinaryPrimitives.WriteDoubleLittleEndian(nan.AsSpan(TrackPayloads.JournalHeaderBytes + 1 + 4), double.NaN);
            // Les deux compteurs suivants (passes, entrées) restent à zéro, déplacés après le volume.
            nan.AsSpan(TrackPayloads.JournalHeaderBytes + 1 + 4 + 8).Clear();
            link.Send(128, PayloadKind.TrackJournals, nan);
            server.AdvanceStep(5);
            Assert.Single(link.Relayed);
            Assert.Equal(3, server.MalformedPayloads);
        }
    }
}
