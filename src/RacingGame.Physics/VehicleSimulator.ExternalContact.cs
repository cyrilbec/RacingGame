using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>Contacts with other cars: impulses accumulated as velocity changes, applied at the start of the next step.</summary>
public sealed partial class VehicleSimulator : IWheelContactBody, IExternalImpulseTarget
{
    private Vector3 _pendingLinearVelocity, _pendingAngularVelocity, _pendingPositionShift;
    private bool _hasPendingContact;

    private ReadOnlySpan<ChassisCollisionSphere> ContactSpheres => _crushedSpheres ?? _specs.ChassisCollisionSpheres;

    public int CollisionSphereCount => ContactSpheres.Length;

    public void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs)
    {
        if (!_configured) return;
        NoteExternalContact(worldPointMeters, impulseNs);
        AccumulateImpulse(impulseNs, Vector3.Cross(worldPointMeters - _position, impulseNs));
    }

    public void ApplyExternalImpulse(Vector3 linearNs, Vector3 angularNmsAboutPosition, Vector3 shiftMeters)
    {
        if (!_configured) return;
        // The point of the line of the impulse closest to the centre of mass.
        NoteExternalContact(_position + Vector3.Cross(linearNs, angularNmsAboutPosition) / MathF.Max(linearNs.LengthSquared(), 1e-9f), linearNs);
        AccumulateImpulse(linearNs, angularNmsAboutPosition);
        _pendingPositionShift += shiftMeters;
    }

    /// <summary>
    /// The velocity changes the external impulse would cause if the car had <paramref name="orientation"/> (the one it had when the impulse was resolved);
    /// nothing is applied. For a late correction of a contact that another client resolved.
    /// </summary>
    public void ExternalImpulseResponse(Quaternion orientation, Vector3 linearNs, Vector3 angularNmsAboutPosition, out Vector3 deltaLinearVelocity, out Vector3 deltaAngularVelocity)
    {
        if (!_configured) { deltaLinearVelocity = deltaAngularVelocity = Vector3.Zero; return; }
        Quaternion inverse = Quaternion.Inverse(orientation);
        var (linear, angular) = _bodyResponse.Solve(Vector3.Transform(linearNs, inverse), Vector3.Transform(angularNmsAboutPosition, inverse));
        deltaLinearVelocity = Vector3.Transform(linear, orientation);
        deltaAngularVelocity = Vector3.Transform(angular, orientation);
    }

    private void AccumulateImpulse(Vector3 impulseNs, Vector3 angularImpulse)
    {
        Quaternion inverse = Quaternion.Inverse(_orientation);
        Vector3 localImpulse = Vector3.Transform(impulseNs, inverse);
        Vector3 arm = Vector3.Transform(angularImpulse, inverse);
        var (linear, angular) = _bodyResponse.Solve(localImpulse, arm);
        _pendingLinearVelocity += Vector3.Transform(linear, _orientation);
        _pendingAngularVelocity += Vector3.Transform(angular, _orientation);
        _hasPendingContact = true;
    }

    /// <summary>Geometry and response of the body, to build a ghost of this car in another session. The spheres are the nominal ones (not crushed).</summary>
    public CarDescription Describe()
    {
        ChassisCollisionSphere[] nominal = _specs.ChassisCollisionSpheres ?? [];
        Vector3 localCenterOfMass = _specs.CenterOfMassFromAxleMidpointMeters + _chassis.CenterOffset;
        int count = Math.Min(nominal.Length, CarDescription.MaxSpheres);
        Span<CarCollisionSphere> spheres = stackalloc CarCollisionSphere[CarDescription.MaxSpheres];
        float reach = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector3 center = nominal[i].CenterMeters - localCenterOfMass;
            spheres[i] = new CarCollisionSphere(center, nominal[i].RadiusMeters, nominal[i].Friction, nominal[i].Restitution);
            reach = MathF.Max(reach, center.Length() + nominal[i].RadiusMeters);
        }
        // Rebuilt from the current state, as at the start of every step: the stored copy is empty until the first step.
        return new CarDescription(spheres[..count], _configured ? BuildBodyResponse() : default, reach, _chassis.CenterOffset);
    }

    public void ApplyContactPositionShift(Vector3 shiftMeters)
    {
        if (!_configured) return;
        _pendingPositionShift += shiftMeters;
        _hasPendingContact = true;
    }

    /// <summary>The contact waiting to be applied at the start of the next step, as it is now (absolute state).</summary>
    public PendingContactState ReadPendingContact() =>
        new(_pendingLinearVelocity, _pendingAngularVelocity, _pendingPositionShift, _hasPendingContact);

    /// <summary>Replaces the waiting contact by <paramref name="state"/> (the replay of a recorded resolution).</summary>
    public void WritePendingContact(in PendingContactState state)
    {
        _pendingLinearVelocity = state.LinearVelocity;
        _pendingAngularVelocity = state.AngularVelocity;
        _pendingPositionShift = state.PositionShift;
        _hasPendingContact = state.HasContact;
    }

    private void ApplyPendingContact()
    {
        _velocity += _pendingLinearVelocity;
        _angularVelocity += _pendingAngularVelocity;
        _position += _pendingPositionShift;
        ClearPendingContact();
    }

    private void ClearPendingContact()
    {
        _pendingLinearVelocity = _pendingAngularVelocity = _pendingPositionShift = Vector3.Zero;
        _hasPendingContact = false;
    }

    public void GetBoundingSphere(out Vector3 centerMeters, out float radiusMeters)
    {
        ReadOnlySpan<ChassisCollisionSphere> spheres = ContactSpheres;
        Vector3 localCenterOfMass = _specs.CenterOfMassFromAxleMidpointMeters + _chassis.CenterOffset;
        float reach = 0f;
        for (int i = 0; i < spheres.Length; i++)
            reach = MathF.Max(reach, (spheres[i].CenterMeters - localCenterOfMass).Length() + spheres[i].RadiusMeters);
        centerMeters = _position;
        radiusMeters = reach;
    }

    public void GetCollisionSphere(int index, out Vector3 centerMeters, out float radiusMeters, out float friction, out float restitution)
    {
        ChassisCollisionSphere sphere = ContactSpheres[index];
        Vector3 localCenterOfMass = _specs.CenterOfMassFromAxleMidpointMeters + _chassis.CenterOffset;
        centerMeters = _position + Vector3.Transform(sphere.CenterMeters - localCenterOfMass, _orientation);
        radiusMeters = sphere.RadiusMeters;
        friction = sphere.Friction;
        restitution = sphere.Restitution;
    }

    public int WheelContactCount => _localWheelOffsets.Length;

    public void GetWheelContact(int index, out Vector3 centerMeters, out Vector3 axle, out float radiusMeters, out float halfWidthMeters)
    {
        bool front = index < 2;
        Vector3 hub = _localWheelOffsets[index] + Vector3.UnitZ * _suspensionCompression[index];
        Vector3 localAxle = Vector3.UnitY;
        float yaw = front ? FrontYaw((index & 1) != 0) : 0f;
        if (_hasKinematics && _kinematicWheels[index].Active)
        {
            hub = _kinematicWheels[index].HubLocal;
            localAxle = KinematicAxle(in _kinematicWheels[index].Pose, index);
            // The pose of a racked wheel already holds its steering.
            if (_rackSteering) yaw = 0f;
        }
        (float sin, float cos) = MathF.SinCos(yaw);
        localAxle = new Vector3(localAxle.X * cos - localAxle.Y * sin, localAxle.X * sin + localAxle.Y * cos, localAxle.Z);
        centerMeters = _position + Vector3.Transform(hub, _orientation) + MountSetbackOffset(index);
        axle = Vector3.Transform(localAxle, _orientation);
        radiusMeters = _specs.WheelRadius(front);
        halfWidthMeters = (_specs.TireWidthMeters ?? radiusMeters * .64f) * .5f;
    }

    public Vector3 ContactVelocityAt(Vector3 worldPointMeters) =>
        _velocity + _pendingLinearVelocity + Vector3.Cross(_angularVelocity + _pendingAngularVelocity, worldPointMeters - _position);

    public float InverseContactMass(Vector3 worldPointMeters, Vector3 direction) =>
        GetInverseContactMass(worldPointMeters - _position, direction, Quaternion.Inverse(_orientation));

    private float GetInverseContactMass(Vector3 offset, Vector3 direction, Quaternion inverseOrientation)
    {
        Vector3 localDirection = Vector3.Transform(direction, inverseOrientation);
        Vector3 localOffset = Vector3.Transform(offset, inverseOrientation);
        Vector3 arm = Vector3.Cross(localOffset, localDirection);
        var (linear, angular) = _bodyResponse.Solve(localDirection, arm);
        return Vector3.Dot(linear, localDirection) + Vector3.Dot(angular, arm);
    }

    private void ApplyBodyImpulse(Vector3 offset, Vector3 impulse, Quaternion inverseOrientation)
    {
        Vector3 localImpulse = Vector3.Transform(impulse, inverseOrientation);
        Vector3 arm = Vector3.Transform(Vector3.Cross(offset, impulse), inverseOrientation);
        var (linear, angular) = _bodyResponse.Solve(localImpulse, arm);
        _velocity += Vector3.Transform(linear, _orientation);
        _angularVelocity += Vector3.Transform(angular, _orientation);
    }
}
