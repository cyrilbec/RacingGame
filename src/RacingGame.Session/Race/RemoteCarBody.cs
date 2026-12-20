using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Race;

/// <summary>
/// Ghost of a car simulated elsewhere, seen by a session as a body of its contact solver. It is fed with the state of the remote car at the end
/// of a step, then predicted to the current step of the session at constant velocity. The impulses it receives are accumulated, not applied to
/// the real car: <see cref="TakeImpulse"/> hands them to the owner of the car. ISO 8855 world coordinates, SI units; no allocation after the construction.
/// </summary>
public sealed class RemoteCarBody : IChassisCollisionBody
{
    private readonly CarDescription _description;
    private readonly float _stepSeconds;

    private Vector3 _sampledPosition, _sampledVelocity, _sampledAngularVelocity;
    private Quaternion _sampledOrientation = Quaternion.Identity;
    private long _sampleStep;

    private Vector3 _position, _velocity, _angularVelocity;
    private Quaternion _orientation = Quaternion.Identity;
    private Vector3 _impulse, _angularImpulse, _shift;
    private Vector3 _deltaVelocity, _deltaAngularVelocity;
    private long _predictedStep;

    // Impulses sent to the remote car and not yet acknowledged in a received state ("in flight"), oldest first, in a preallocated ring.
    public const int InFlightCapacity = 64;
    private readonly uint[] _flightSequence = new uint[InFlightCapacity];
    private readonly long[] _flightStep = new long[InFlightCapacity];
    private readonly Vector3[] _flightVelocity = new Vector3[InFlightCapacity], _flightAngular = new Vector3[InFlightCapacity], _flightShift = new Vector3[InFlightCapacity];
    private int _flightHead, _flightCount;
    private uint _nextSequence = 1;

    public RemoteCarBody(in CarDescription description, SimulationRate rate)
    {
        _description = description;
        _stepSeconds = rate.StepDeltaSeconds;
    }

    public Vector3 PositionMeters => _position;
    public Quaternion Orientation => _orientation;
    public Vector3 LinearVelocityMps => _velocity;
    public Vector3 AngularVelocityRadPerSec => _angularVelocity;

    /// <summary>Impulses overwritten in the ring before being acknowledged. Must stay 0.</summary>
    public int InFlightOverflow { get; private set; }

    /// <summary>Number of impulses sent and not yet acknowledged.</summary>
    public int InFlightCount => _flightCount;

    /// <summary>
    /// Records the state received from the remote car at the end of step <paramref name="step"/>. <paramref name="appliedSequence"/> is the
    /// highest impulse number whose effect is already included in that state: the impulses up to it leave the ring.
    /// </summary>
    public void SetSample(long step, in VehicleState state, uint appliedSequence = 0)
    {
        while (_flightCount > 0 && _flightSequence[_flightHead] <= appliedSequence)
        {
            _flightHead = (_flightHead + 1) % InFlightCapacity;
            _flightCount--;
        }
        _sampleStep = step;
        // The state is read at the reference position of the car; the body works at its center of mass.
        Vector3 offset = Vector3.Transform(_description.CenterOfMassOffsetMeters, state.Orientation);
        _sampledPosition = state.PositionMeters + offset;
        _sampledOrientation = state.Orientation;
        _sampledVelocity = state.LinearVelocityMps + Vector3.Cross(state.AngularVelocityRadPerSec, offset);
        _sampledAngularVelocity = state.AngularVelocityRadPerSec;
    }

    /// <summary>Predicts the body to the end of step <paramref name="step"/> from the last sample and the impulses in flight, and clears the accumulated impulses.</summary>
    public void PredictTo(long step)
    {
        float elapsed = (step - _sampleStep) * _stepSeconds;
        Vector3 velocity = _sampledVelocity, angular = _sampledAngularVelocity, position = _sampledPosition + _sampledVelocity * elapsed;
        for (int i = 0; i < _flightCount; i++)
        {
            int k = (_flightHead + i) % InFlightCapacity;
            velocity += _flightVelocity[k];
            angular += _flightAngular[k];
            position += _flightShift[k] + _flightVelocity[k] * ((step - _flightStep[k]) * _stepSeconds);
        }
        _position = position;
        float rate = angular.Length();
        _orientation = rate < 1e-6f
            ? _sampledOrientation
            : Quaternion.Normalize(Quaternion.Concatenate(_sampledOrientation,
                Quaternion.CreateFromAxisAngle(angular / rate, rate * elapsed)));
        _velocity = velocity;
        _angularVelocity = angular;
        _predictedStep = step;
        _impulse = _angularImpulse = _shift = _deltaVelocity = _deltaAngularVelocity = Vector3.Zero;
    }

    public int CollisionSphereCount => _description.SphereCount;

    public void GetBoundingSphere(out Vector3 centerMeters, out float radiusMeters)
    {
        centerMeters = _position;
        radiusMeters = _description.BoundingRadiusMeters;
    }

    public void GetCollisionSphere(int index, out Vector3 centerMeters, out float radiusMeters, out float friction, out float restitution)
    {
        CarCollisionSphere sphere = _description.GetSphere(index);
        centerMeters = _position + Vector3.Transform(sphere.CenterMeters, _orientation);
        radiusMeters = sphere.RadiusMeters;
        friction = sphere.Friction;
        restitution = sphere.Restitution;
    }

    public Vector3 ContactVelocityAt(Vector3 worldPointMeters) =>
        _velocity + Vector3.Cross(_angularVelocity, worldPointMeters - _position);

    public float InverseContactMass(Vector3 worldPointMeters, Vector3 direction)
    {
        Quaternion inverse = Quaternion.Inverse(_orientation);
        Vector3 localDirection = Vector3.Transform(direction, inverse);
        Vector3 localOffset = Vector3.Transform(worldPointMeters - _position, inverse);
        Vector3 arm = Vector3.Cross(localOffset, localDirection);
        var (linear, angular) = _description.Response.Solve(localDirection, arm);
        return Vector3.Dot(linear, localDirection) + Vector3.Dot(angular, arm);
    }

    public void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs)
    {
        Vector3 moment = Vector3.Cross(worldPointMeters - _position, impulseNs);
        _impulse += impulseNs;
        _angularImpulse += moment;
        Quaternion inverse = Quaternion.Inverse(_orientation);
        var (linear, angular) = _description.Response.Solve(Vector3.Transform(impulseNs, inverse), Vector3.Transform(moment, inverse));
        Vector3 deltaVelocity = Vector3.Transform(linear, _orientation), deltaAngular = Vector3.Transform(angular, _orientation);
        _velocity += deltaVelocity;
        _angularVelocity += deltaAngular;
        _deltaVelocity += deltaVelocity;
        _deltaAngularVelocity += deltaAngular;
    }

    public void ApplyContactPositionShift(Vector3 shiftMeters)
    {
        _shift += shiftMeters;
        _position += shiftMeters;
    }

    /// <summary>
    /// Hands over the impulses accumulated since the last prediction: linear (N·s), angular about the position of the body (N·m·s) and the
    /// shift (m). True when one of them is not zero; the accumulators are then cleared, the impulse gets the next number and enters the ring of
    /// impulses in flight until a received state acknowledges it.
    /// </summary>
    public bool TakeImpulse(out Vector3 linearNs, out Vector3 angularNms, out Vector3 shiftMeters, out uint sequence)
    {
        linearNs = _impulse;
        angularNms = _angularImpulse;
        shiftMeters = _shift;
        sequence = 0;
        bool any = linearNs != Vector3.Zero || angularNms != Vector3.Zero || shiftMeters != Vector3.Zero;
        if (any)
        {
            sequence = _nextSequence++;
            if (_flightCount == InFlightCapacity)
            {
                _flightHead = (_flightHead + 1) % InFlightCapacity;
                _flightCount--;
                InFlightOverflow++;
            }
            int k = (_flightHead + _flightCount) % InFlightCapacity;
            _flightSequence[k] = sequence;
            _flightStep[k] = _predictedStep;
            _flightVelocity[k] = _deltaVelocity;
            _flightAngular[k] = _deltaAngularVelocity;
            _flightShift[k] = shiftMeters;
            _flightCount++;
        }
        _impulse = _angularImpulse = _shift = _deltaVelocity = _deltaAngularVelocity = Vector3.Zero;
        return any;
    }
}
