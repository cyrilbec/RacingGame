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

    public RemoteCarBody(in CarDescription description, SimulationRate rate)
    {
        _description = description;
        _stepSeconds = rate.StepDeltaSeconds;
    }

    public Vector3 PositionMeters => _position;
    public Quaternion Orientation => _orientation;
    public Vector3 LinearVelocityMps => _velocity;
    public Vector3 AngularVelocityRadPerSec => _angularVelocity;

    /// <summary>Records the state received from the remote car at the end of step <paramref name="step"/>.</summary>
    public void SetSample(long step, in VehicleState state)
    {
        _sampleStep = step;
        // The state is read at the reference position of the car; the body works at its center of mass.
        Vector3 offset = Vector3.Transform(_description.CenterOfMassOffsetMeters, state.Orientation);
        _sampledPosition = state.PositionMeters + offset;
        _sampledOrientation = state.Orientation;
        _sampledVelocity = state.LinearVelocityMps + Vector3.Cross(state.AngularVelocityRadPerSec, offset);
        _sampledAngularVelocity = state.AngularVelocityRadPerSec;
    }

    /// <summary>Predicts the body to the end of step <paramref name="step"/> from the last sample, and clears the accumulated impulses.</summary>
    public void PredictTo(long step)
    {
        float elapsed = (step - _sampleStep) * _stepSeconds;
        _position = _sampledPosition + _sampledVelocity * elapsed;
        float rate = _sampledAngularVelocity.Length();
        _orientation = rate < 1e-6f
            ? _sampledOrientation
            : Quaternion.Normalize(Quaternion.Concatenate(_sampledOrientation,
                Quaternion.CreateFromAxisAngle(_sampledAngularVelocity / rate, rate * elapsed)));
        _velocity = _sampledVelocity;
        _angularVelocity = _sampledAngularVelocity;
        _impulse = _angularImpulse = _shift = Vector3.Zero;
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
        _velocity += Vector3.Transform(linear, _orientation);
        _angularVelocity += Vector3.Transform(angular, _orientation);
    }

    public void ApplyContactPositionShift(Vector3 shiftMeters)
    {
        _shift += shiftMeters;
        _position += shiftMeters;
    }

    /// <summary>
    /// Hands over the impulses accumulated since the last prediction: linear (N·s), angular about the position of the body (N·m·s) and the
    /// shift (m). True when one of them is not zero; the accumulators are then cleared.
    /// </summary>
    public bool TakeImpulse(out Vector3 linearNs, out Vector3 angularNms, out Vector3 shiftMeters)
    {
        linearNs = _impulse;
        angularNms = _angularImpulse;
        shiftMeters = _shift;
        _impulse = _angularImpulse = _shift = Vector3.Zero;
        return linearNs != Vector3.Zero || angularNms != Vector3.Zero || shiftMeters != Vector3.Zero;
    }
}
