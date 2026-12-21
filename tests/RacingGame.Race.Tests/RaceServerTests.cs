using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Race.Tests;

public sealed class RaceServerTests
{
    [Fact(DisplayName = "serveur local : sans IA il avance, vide la file du joueur et annonce le départ")]
    public void ServerWithoutAi_DrainsPlayerAndStarts()
    {
        InMemoryRaceLink link = new(new RaceLinkOptions());
        using RaceServer server = new(link.Server, null, new RaceDirector());
        IRaceConnection client = link.Client(ParticipantId.Local);
        Assert.Null(server.World);

        VehicleState state = new(new Vector3(1f, 2f, 3f), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 0);
        client.Post(new CarStateMessage(new MessageHeader(client.Local, ParticipantId.Server, 4, 0, 0), client.Local, state, default, default, 0));
        server.AdvanceStep(4);
        Assert.Equal(-1, server.LastPlayerStep);
        server.AdvanceStep(5);
        Assert.Equal(4, server.LastPlayerStep);
        Assert.True(server.Director.Started);
        Assert.Equal(0, link.Server.Dropped);
    }

    [Fact(DisplayName = "voitures distantes : l'état reçu est publié sans prédiction, dans l'ordre des emplacements")]
    public void RemoteCarSet_PublishesReceivedStates()
    {
        RemoteCarSet set = new(new SimulationRate(1000));
        OpponentState sent = new(new Vector3(5f, 6f, 7f), Quaternion.Identity, new Vector3(10f, 0f, 0f), Vector4.One, Vector4.Zero, Vector4.Zero);
        MessageHeader header = new(new ParticipantId(2), ParticipantId.Broadcast, 3, 4, 1);
        CarStateMessage message = RaceStateCodec.ToMessage(in sent, in header, new ParticipantId(2));
        set.OnCarState(in message);
        Assert.Equal(2, set.Count);
        Assert.False(set.IsPresent(0));
        Span<OpponentState> published = new OpponentState[2];
        set.Fill(published);
        Assert.True(published[1].SameAs(in sent));
    }
}
