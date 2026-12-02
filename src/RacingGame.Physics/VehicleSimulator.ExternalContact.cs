using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>Contacts with other cars (plan 29): impulses accumulated as velocity changes, applied at the start of the next step.</summary>
public sealed partial class VehicleSimulator : IChassisCollisionBody
{
    private Vector3 _pendingLinearVelocity, _pendingAngularVelocity;
    private bool _hasPendingContact;

    private ReadOnlySpan<ChassisCollisionSphere> ContactSpheres => _crushedSpheres ?? _specs.ChassisCollisionSpheres;

    public int CollisionSphereCount => ContactSpheres.Length;

    public void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs)
    {
        if (!_configured) return;
        Quaternion inverse = Quaternion.Inverse(_orientation);
        Vector3 localImpulse = Vector3.Transform(impulseNs, inverse);
        Vector3 arm = Vector3.Transform(Vector3.Cross(worldPointMeters - _position, impulseNs), inverse);
        var (linear, angular) = _bodyResponse.Solve(localImpulse, arm);
        _pendingLinearVelocity += Vector3.Transform(linear, _orientation);
        _pendingAngularVelocity += Vector3.Transform(angular, _orientation);
        _hasPendingContact = true;
    }

    private void ApplyPendingContact()
    {
        _velocity += _pendingLinearVelocity;
        _angularVelocity += _pendingAngularVelocity;
        ClearPendingContact();
    }

    private void ClearPendingContact()
    {
        _pendingLinearVelocity = _pendingAngularVelocity = Vector3.Zero;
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
