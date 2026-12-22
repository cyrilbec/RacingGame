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
    // Contact sequence received and sequence whose effect the car's state includes, per car; step counts before the step, to see which cars really stepped.
    private readonly uint[] _receivedSequence = new uint[CarWorld.MaxCars], _appliedSequence = new uint[CarWorld.MaxCars];
    private readonly VehicleSimulator?[] _simulators = new VehicleSimulator?[CarWorld.MaxCars];
    private readonly int[] _stepMarks = new int[CarWorld.MaxCars];
    // Tick of the last real step of each car (a scheduled car skips some ticks and holds its state), long.MinValue when unknown.
    private readonly long[] _sampleTick = new long[CarWorld.MaxCars];

    public AiWorld(SimulationRate rate, ITrackQuery? assistTrack = null)
    {
        World = new CarWorld(rate, assistTrack) { DeferTrackEffects = true };
        Array.Fill(_sampleTick, long.MinValue);
    }

    public CarWorld World { get; }

    public int Count => World.Count;

    /// <summary>Builds the view of the race the drivers read; null when none of them reads it.</summary>
    public RaceViewBuilder? ViewBuilder { get; set; }

    /// <summary>Description of a car, as given at its addition.</summary>
    public ref readonly CarDescription Description(int index) => ref _descriptions[index];

    /// <summary>Adds a car; its solver must share the track of the player with <c>AdvancesTrackState = false</c>. Rend son identifiant.</summary>
    public ParticipantId Add(IVehicleSimulation solver, IDriverCommandSource driver, in VehicleSpawn spawn)
    {
        int index = World.Count;
        World.Add(solver, driver, in spawn);
        _simulators[index] = solver as VehicleSimulator;
        _descriptions[index] = solver is VehicleSimulator simulator ? simulator.Describe() : default;
        return new ParticipantId((byte)(index + 1));
    }

    /// <summary>Steps every car to <paramref name="step"/>, then resolves the contacts between them (the player is not part of the world).</summary>
    public void Advance(long step)
    {
        int count = World.Count;
        for (int i = 0; i < count; i++) _stepMarks[i] = World.StepCount(i);
        World.Advance(step);
        World.ResolveContacts();
        // The impulse received before this step acts at the start of the car's next real step (a scheduled car skips some ticks): acknowledged from then on.
        for (int i = 0; i < count; i++)
        {
            if (World.StepCount(i) == _stepMarks[i]) continue;
            _sampleTick[i] = step;
            if (_appliedSequence[i] < _receivedSequence[i]) _appliedSequence[i] = _receivedSequence[i];
        }
    }

    /// <summary>Applies the impulse the player's resolver sent to a car, at the step of delivery; the car takes it at its next step. The ledger sees one application.</summary>
    public bool ApplyContact(in ContactMessage message, long step, ContactLedger? ledger)
    {
        int index = message.Target.Value - 1;
        if (!World.ApplyExternalImpulse(index, message.LinearImpulseNs, message.AngularImpulseNms, message.PositionShiftMeters)) return false;
        if (message.ContactSequence > _receivedSequence[index]) _receivedSequence[index] = message.ContactSequence;
        ledger?.RecordApplied(index, step, message.LinearImpulseNs);
        return true;
    }

    public const float MaxImpulseSpeedMps = 30f, MaxImpulseSpinRadPerSec = 30f;

    /// <summary>The impulse stays within |J| &lt;= m * 30 m/s and |dL| &lt;= I * 30 rad/s for the mass and inertia of the target; true when the target is not a described AI of the world.</summary>
    public bool ImpulseWithinBounds(in ContactMessage message)
    {
        int index = message.Target.Value - 1;
        if ((uint)index >= (uint)World.Count || _simulators[index] is not { } simulator) return true;
        BodyResponseData body = simulator.Describe().Response;
        float inverseMass = MathF.Min(body.InverseMass.X, MathF.Min(body.InverseMass.Y, body.InverseMass.Z));
        float inertia = MathF.Max(body.InertiaDiagonal.X, MathF.Max(body.InertiaDiagonal.Y, body.InertiaDiagonal.Z));
        if (inverseMass <= 0f || inertia <= 0f) return true;
        return message.LinearImpulseNs.Length() <= MaxImpulseSpeedMps / inverseMass && message.AngularImpulseNms.Length() <= inertia * MaxImpulseSpinRadPerSec;
    }

    public void Reset(long attempt)
    {
        World.Reset(attempt);
        Array.Clear(_receivedSequence);
        Array.Clear(_appliedSequence);
        Array.Clear(_sampleTick); // every car starts at its spawn, state of the tick 0
    }

    /// <summary>After a restored snapshot the held states are those of the restored solvers: no lag is known.</summary>
    public void ForgetSampleLag() => Array.Fill(_sampleTick, long.MinValue);

    /// <summary>Sends the description of each car, emitted at <paramref name="step"/>, to everyone or to the connection <paramref name="to"/>.</summary>
    public void PostDescriptions(IRaceConnection server, long step, ParticipantId? to = null)
    {
        for (int i = 0; i < World.Count; i++)
        {
            ParticipantId id = new((byte)(i + 1));
            server.Post(new CarDescriptionMessage(new MessageHeader(id, to ?? ParticipantId.Broadcast, step, 0, 0), id, _descriptions[i]));
        }
    }

    /// <summary>Sends the state of each car at the end of step <paramref name="step"/>.</summary>
    public void PostStates(IRaceConnection server, long step, ParticipantId? to = null)
    {
        for (int i = 0; i < World.Count; i++)
        {
            ParticipantId id = new((byte)(i + 1));
            ref VehicleStepResult result = ref World.Result(i);
            OpponentState state = OpponentState.From(in result);
            MessageHeader header = new(id, to ?? ParticipantId.Broadcast, step, 0, 0);
            ref readonly DriverInputs command = ref World.LastCommand(i);
            CarControls controls = new(command.Throttle, command.Brake, command.Clutch, .5f * (state.WheelSteerRad.X + state.WheelSteerRad.Y));
            CarStateMessage message = RaceStateCodec.ToMessage(in state, in header, id, controls) with { State = result.State, AppliedContactSequence = _appliedSequence[i], SampleLagSteps = _sampleTick[i] == long.MinValue ? 0 : Math.Max(0, step - _sampleTick[i]) };
            server.Post(in message);
        }
    }

    public void Dispose() => World.Dispose();
}
