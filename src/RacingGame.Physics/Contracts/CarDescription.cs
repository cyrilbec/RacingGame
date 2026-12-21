using System.Numerics;
using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Contracts;

/// <summary>Collision sphere of a chassis: center in body coordinates from the center of mass (m), radius (m), friction and restitution.</summary>
public readonly record struct CarCollisionSphere(Vector3 CenterMeters, float RadiusMeters, float Friction, float Restitution);

/// <summary>
/// What another session needs to resolve the contacts with a car it does not simulate: the collision spheres (not crushed), the response
/// of the body and the enclosing radius. Blittable, at most <see cref="MaxSpheres"/> spheres.
/// </summary>
public readonly struct CarDescription
{
    public const int MaxSpheres = 16;

    [InlineArray(MaxSpheres)]
    private struct SphereBuffer { private CarCollisionSphere _first; }

    private readonly SphereBuffer _spheres;

    public int SphereCount { get; }

    public BodyResponseData Response { get; }

    /// <summary>Radius (m) of the sphere centered on the center of mass that encloses every collision sphere.</summary>
    public float BoundingRadiusMeters { get; }

    /// <summary>
    /// Offset (m, body coordinates) from the reference position of the car (<see cref="VehicleState.PositionMeters"/>) to its center of mass,
    /// the origin of the sphere centers and of the angular impulses.
    /// </summary>
    public Vector3 CenterOfMassOffsetMeters { get; }

    public CarDescription(ReadOnlySpan<CarCollisionSphere> spheres, in BodyResponseData response, float boundingRadiusMeters, Vector3 centerOfMassOffsetMeters)
    {
        if (spheres.Length > MaxSpheres) throw new ArgumentException($"At most {MaxSpheres} collision spheres.", nameof(spheres));
        SphereBuffer buffer = default;
        for (int i = 0; i < spheres.Length; i++) buffer[i] = spheres[i];
        _spheres = buffer;
        SphereCount = spheres.Length;
        Response = response;
        BoundingRadiusMeters = boundingRadiusMeters;
        CenterOfMassOffsetMeters = centerOfMassOffsetMeters;
    }

    public CarCollisionSphere GetSphere(int index)
    {
        if ((uint)index >= (uint)SphereCount) throw new ArgumentOutOfRangeException(nameof(index));
        return _spheres[index];
    }
}
