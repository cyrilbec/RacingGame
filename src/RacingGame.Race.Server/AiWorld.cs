using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>
/// The cars driven by the server: owns the <see cref="CarWorld"/> that steps them. Each car is the participant <c>index + 1</c>.
/// It steps the cars (then resolves the contacts between them) and publishes one <see cref="CarStateMessage"/> per car and per step.
/// </summary>
public sealed class AiWorld : IDisposable
{
    private readonly CarDescription[] _descriptions = new CarDescription[CarWorld.MaxCars];

    public AiWorld(SimulationRate rate, ITrackQuery? assistTrack = null) => World = new CarWorld(rate, assistTrack);

    public CarWorld World { get; }

    public int Count => World.Count;

    /// <summary>Adds a car; its solver must share the track of the player with <c>AdvancesTrackState = false</c>. Rend son identifiant.</summary>
    public ParticipantId Add(IVehicleSimulation solver, IDriverCommandSource driver, in VehicleSpawn spawn)
    {
        int index = World.Count;
        World.Add(solver, driver, in spawn);
        _descriptions[index] = solver is VehicleSimulator simulator ? simulator.Describe() : default;
        return new ParticipantId((byte)(index + 1));
    }

    /// <summary>Steps every car to <paramref name="step"/>, then resolves the contacts between them (the player is not part of the world).</summary>
    public void Advance(long step)
    {
        World.Advance(step);
        World.ResolveContacts();
    }

    public void Reset(long attempt) => World.Reset(attempt);

    /// <summary>Sends the description of each car, emitted at <paramref name="step"/>.</summary>
    public void PostDescriptions(IRaceConnection server, long step)
    {
        for (int i = 0; i < World.Count; i++)
        {
            ParticipantId id = new((byte)(i + 1));
            server.Post(new CarDescriptionMessage(new MessageHeader(id, ParticipantId.Broadcast, step, 0, 0), id, _descriptions[i]));
        }
    }

    /// <summary>Sends the state of each car at the end of step <paramref name="step"/>.</summary>
    public void PostStates(IRaceConnection server, long step)
    {
        for (int i = 0; i < World.Count; i++)
        {
            ParticipantId id = new((byte)(i + 1));
            ref VehicleStepResult result = ref World.Result(i);
            OpponentState state = OpponentState.From(in result);
            MessageHeader header = new(id, ParticipantId.Broadcast, step, 0, 0);
            CarStateMessage message = RaceStateCodec.ToMessage(in state, in header, id) with { State = result.State };
            server.Post(in message);
        }
    }

    public void Dispose() => World.Dispose();
}
