using System.Numerics;

namespace RacingGame.Physics.Track;

public enum SurfaceMaterialId : byte
{
    Asphalt = 0, Curb = 1, Grass = 2, Gravel = 3, Sand = 4, Snow = 5, Ice = 6,
    Dirt = 7
}

/// <summary>Solver-specific surface family, independently queried at every wheel.</summary>
public enum SurfaceType : byte { TarmacDry, TarmacWet, Grass, Gravel, Sand, Dirt, Curb }

/// <summary>Surface information at a world-space query point in ISO 8855 coordinates.</summary>
public struct TrackSurfaceSample
{
    public float HeightMeters;
    /// <summary>Unit world-space normal pointing up from the surface.</summary>
    public Vector3 Normal;
    public SurfaceMaterialId MaterialId;
    /// <summary>Dimensionless positive grip multiplier.</summary>
    public float GripScale;
    public SurfaceType Surface;
    /// <summary>Optional second profile and its weight, in [0, 1], at this point.</summary>
    public SurfaceType SecondarySurface;
    public float SecondarySurfaceWeight;
    /// <summary>Dimensionless normalized roughness in [0, 1].</summary>
    public float SurfaceRoughness;
    public float WaterDepthMeters;
}

/// <summary>Host-provided vertical surface query at world X/Y in metres. False means no sample.
/// Queries are allocation-free and must support concurrent readers when shared with presentation.</summary>
public interface ITrackQuery
{
    bool TryQuery(in Vector3 worldPositionMeters, out TrackSurfaceSample sample);
}

/// <summary>Optional world-space lateral collision query against barriers and rock walls.
/// A hit returns a unit separation normal and positive penetration in metres.</summary>
public interface ITrackCollisionQuery
{
    bool TryQueryCollision(in Vector3 worldPositionMeters, float radiusMeters, out TrackCollisionSample sample);
}

/// <summary>Optional allocation-free manifold and continuous query for static chassis obstacles.</summary>
public interface ITrackChassisCollisionQuery : ITrackCollisionQuery
{
    /// <summary>Writes distinct overlapping constraints in stable order, up to the span's length.</summary>
    int CollectChassisContacts(in Vector3 centerMeters, float radiusMeters, Span<TrackCollisionSample> contacts);

    /// <summary>Returns the earliest contact in [0,1], including initial overlaps at zero when requested.</summary>
    bool TrySweepChassisSphere(in ChassisSphereSweep sweep, bool includeInitialOverlap, out float fraction);
}

/// <summary>Motion of a sphere around a translating, rotating body, in world coordinates and SI units.</summary>
/// <remarks>Translation and the rotation vector from the initial pose each have a linear and a quadratic term.</remarks>
public readonly record struct ChassisSphereSweep(Vector3 Origin, Vector3 Travel, Vector3 TravelCorrection,
    Vector3 Offset, Vector3 RotationTravel, Vector3 RotationCorrection, float RadiusMeters)
{
    public Vector3 CenterAt(float fraction) => RelativeCenterAt(Origin, fraction);

    internal Vector3 RelativeCenterAt(Vector3 origin, float fraction) =>
        origin + (Travel + TravelCorrection * fraction) * fraction +
        Vector3.Transform(Offset, RotationAt(RotationTravel, RotationCorrection, fraction));

    internal static Quaternion RotationAt(Vector3 travel, Vector3 correction, float fraction)
    {
        Vector3 rotation = (travel + correction * fraction) * fraction;
        float angle = rotation.Length();
        return angle > 1e-8f ? Quaternion.CreateFromAxisAngle(rotation / angle, angle) : Quaternion.Identity;
    }

    internal float ChordDeviation
    {
        get
        {
            // Over [0,1], the distance to the chord is bounded by one eighth of the
            // maximum second derivative. Rotation adds curvature and angular acceleration.
            float angularAcceleration = 2 * RotationCorrection.Length();
            float angularSpeed = RotationTravel.Length() + angularAcceleration;
            return ((angularSpeed * angularSpeed + angularAcceleration) * Offset.Length() +
                2 * TravelCorrection.Length()) * .125f;
        }
    }
}

public struct TrackCollisionSample
{
    public Vector3 Normal;
    public float PenetrationMeters;
    public float Restitution;
    public float Friction;
}

/// <summary>Immutable triangle in ISO 8855 coordinates.</summary>
public readonly record struct TrackTriangle(Vector3 A, Vector3 B, Vector3 C, SurfaceMaterialId MaterialId, float GripScale);
