using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.Session;

/// <summary>
/// Contacts between the local car and the cars of the server. The session is the resolver of these pairs: it predicts each remote car to the current
/// step (<see cref="RemoteCarBody"/>), resolves the pairs whose first body is the player, keeps the impulse of the player and sends the one of each
/// remote car as a <see cref="ContactMessage"/> that its owner applies at the step of delivery. The pairs between server cars stay with the server.
/// </summary>
public sealed partial class PhysicsSession
{
    private readonly ContactLedger _ledger = new();
    private IChassisCollisionBody?[] _contactBodies = [];
    private Vector3[] _contactCenters = [];
    private float[] _contactRadii = [];
    private LocalContactBody? _localBody;
    private long _ghostContacts;

    /// <summary>Register of the impulses exchanged with the cars of the server (one application per step and per side).</summary>
    public ContactLedger ContactLedger => _ledger;

    /// <summary>Impulses overwritten before being acknowledged, in the ghosts of the remote cars. Must stay 0.</summary>
    internal int RemoteInFlightOverflow
    {
        get
        {
            int total = 0;
            if (_remote is { } remote)
                for (int i = 0; i < remote.Count; i++) total += remote.Body(i)?.InFlightOverflow ?? 0;
            return total;
        }
    }

    /// <summary>Impulses sent to the remote cars and not yet acknowledged by a received state, over all the ghosts.</summary>
    internal int RemoteInFlightCount
    {
        get
        {
            int total = 0;
            if (_remote is { } remote)
                for (int i = 0; i < remote.Count; i++) total += remote.Body(i)?.InFlightCount ?? 0;
            return total;
        }
    }

    /// <summary>Messages the local end of the connection could not queue.</summary>
    internal long ConnectionDropped => _connection?.Dropped ?? 0;

    private void ConfigureContacts()
    {
        _contactBodies = new IChassisCollisionBody?[1 + CarWorld.MaxCars];
        _contactCenters = new Vector3[1 + CarWorld.MaxCars];
        _contactRadii = new float[1 + CarWorld.MaxCars];
        _localBody = solver is IChassisCollisionBody local ? new LocalContactBody(local) : null;
        (_localServer as ILocalCarServer)?.UseLedger(_ledger);
    }

    private void ResetContacts()
    {
        _ghostContacts = 0;
        _ledger.Reset();
    }

    /// <summary>At the end of step <paramref name="step"/>: predicts the remote cars, resolves their contacts with the player and posts the impulses of the remote cars.</summary>
    private void ResolveRemoteContacts(IRaceConnection connection, long step)
    {
        RemoteCarSet remote = _remote!;
        int count = remote.Count;
        if (count == 0 || _localBody is not { } local) return;
        _contactBodies[0] = local;
        for (int i = 0; i < count; i++)
        {
            RemoteCarBody? body = remote.IsPresent(i) ? remote.Body(i) : null;
            body?.PredictTo(step);
            _contactBodies[1 + i] = body;
        }
        local.Clear();
        _ghostContacts += CarContactSolver.Resolve(_contactBodies, _contactCenters, _contactRadii, 1 + count, 1);
        if (local.Impulse != Vector3.Zero) _ledger.RecordLocal(local.Impulse);
        for (int i = 0; i < count; i++)
        {
            if (_contactBodies[1 + i] is not RemoteCarBody body || !body.TakeImpulse(out Vector3 linear, out Vector3 angular, out Vector3 shift, out uint sequence)) continue;
            ParticipantId target = remote.IdOf(i);
            connection.Post(new ContactMessage(new MessageHeader(connection.Local, ParticipantId.Server, step, 0, 0), connection.Local, target, step, sequence, linear, angular, shift));
            _ledger.RecordSent(i, step, in linear);
        }
    }

    private void PostPlayerState(IRaceConnection connection, long step, in DriverInputs command)
    {
        MessageHeader header = new(connection.Local, ParticipantId.Server, step, 0, 0);
        float steer = _playerStep.WheelSteeringAnglesRad is { } angles ? .5f * (angles.X + angles.Y) : 0f;
        CarControls controls = new(command.Throttle, command.Brake, command.Clutch, steer);
        connection.Post(new CarStateMessage(header, connection.Local, _playerStep.State, controls, default, 0));
    }

    /// <summary>The body of the player in its contacts with the remote cars: forwards to the solver and sums the impulses it receives in the step.</summary>
    private sealed class LocalContactBody(IChassisCollisionBody body) : IChassisCollisionBody
    {
        public Vector3 Impulse { get; private set; }
        public void Clear() => Impulse = Vector3.Zero;
        public int CollisionSphereCount => body.CollisionSphereCount;
        public void GetBoundingSphere(out Vector3 centerMeters, out float radiusMeters) => body.GetBoundingSphere(out centerMeters, out radiusMeters);
        public void GetCollisionSphere(int index, out Vector3 centerMeters, out float radiusMeters, out float friction, out float restitution) =>
            body.GetCollisionSphere(index, out centerMeters, out radiusMeters, out friction, out restitution);
        public Vector3 ContactVelocityAt(Vector3 worldPointMeters) => body.ContactVelocityAt(worldPointMeters);
        public float InverseContactMass(Vector3 worldPointMeters, Vector3 direction) => body.InverseContactMass(worldPointMeters, direction);
        public void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs) { Impulse += impulseNs; body.ApplyContactImpulse(worldPointMeters, impulseNs); }
        public void ApplyContactPositionShift(Vector3 shiftMeters) => body.ApplyContactPositionShift(shiftMeters);
    }
}
