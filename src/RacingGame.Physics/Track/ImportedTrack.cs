using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Contact queries over the indexed triangles and obstacle volumes of a stage package.</summary>
public sealed class ImportedTrack : ITrackQuery, ITrackChassisCollisionQuery, ITireContactPolicy, ITrackKerbTeeth, ITrackSlabJoints, ITrackRoadProfile
{
    public KerbTeethField? KerbTeeth { get; }
    public SlabJointField? SlabJoints { get; }
    public RoadProfileField? RoadProfile { get; }
    private readonly FlatBvhTrackQuery _surfaceQuery;
    private readonly StageCollisionQuery _collisionQuery;
    private readonly RoadAlignment _road;
    private readonly SurfaceBlend[] _blends;
    public IReadOnlyList<TrackTriangle> Triangles { get; }
    public IReadOnlyList<StageProp> Props { get; }
    public bool TirePatchFollowsSlope { get; }

    private ImportedTrack(RoadAlignment road, TrackTriangle[] triangles, StageProp[] props,
        StageSolid[] obstacles, SurfaceBlend[] blends, bool preferEarlierTriangles, bool tirePatchFollowsSlope,
        KerbTeethField? kerbTeeth, SlabJointField? slabJoints, RoadProfileField? roadProfile)
    {
        KerbTeeth = kerbTeeth;
        SlabJoints = slabJoints;
        RoadProfile = roadProfile;
        TirePatchFollowsSlope = tirePatchFollowsSlope;
        _road = road;
        _blends = (SurfaceBlend[])blends.Clone();
        Triangles = Array.AsReadOnly(triangles);
        Props = Array.AsReadOnly((StageProp[])props.Clone());
        _surfaceQuery = new FlatBvhTrackQuery(triangles, [], copyTriangles: false, preferEarlierTriangles);
        _collisionQuery = new StageCollisionQuery(props.SelectMany(prop => prop.Solids).Concat(obstacles).ToArray());
    }

    public static ImportedTrack Read(Stream stream, RoadAlignment road, StageProp[] props,
        StageSolid[] obstacles, SurfaceBlend[] blends, bool preferEarlierTriangles = false, bool tirePatchFollowsSlope = false,
        KerbTeethField? kerbTeeth = null, SlabJointField? slabJoints = null, RoadProfileField? roadProfile = null)
    {
        using BinaryReader reader = new(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        // BinaryWriter's four-character UTF-8 string is prefixed by its byte length.
        if (reader.ReadByte() != 4 || reader.ReadUInt32() != 0x31545352)
            throw new InvalidDataException("Terrain header must be RST1.");
        int vertexCount = reader.ReadInt32();
        int faceCount = reader.ReadInt32();
        if (vertexCount is < 3 or > 4_000_000 || faceCount is < 1 or > 8_000_000 ||
            (stream.CanSeek && stream.Length - stream.Position != 24L * vertexCount + 13L * faceCount))
            throw new InvalidDataException("Invalid terrain size.");

        Vector3[] vertices = new Vector3[vertexCount];
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (!IsFinite(vertices[i])) throw new InvalidDataException($"Non-finite terrain vertex {i}.");
            // Reserved for station, lateral UV and signed curb coverage in the source mesh.
            reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadSingle();
        }

        TrackTriangle[] triangles = new TrackTriangle[faceCount];
        for (int i = 0; i < triangles.Length; i++)
        {
            int a = reader.ReadInt32(), b = reader.ReadInt32(), c = reader.ReadInt32();
            SurfaceMaterialId material = (SurfaceMaterialId)reader.ReadByte();
            if ((uint)a >= vertexCount || (uint)b >= vertexCount || (uint)c >= vertexCount || !Enum.IsDefined(material))
                throw new InvalidDataException($"Invalid indices or material on terrain face {i}.");
            Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (!IsFinite(normal) || normal.LengthSquared() < 1e-14f)
                throw new InvalidDataException($"Degenerate terrain face {i}.");
            triangles[i] = new(vertices[a], vertices[b], vertices[c], material, 1);
        }
        if (stream.ReadByte() != -1) throw new InvalidDataException("Unexpected data after terrain faces.");
        return new ImportedTrack(road, triangles, props, obstacles, blends, preferEarlierTriangles, tirePatchFollowsSlope, kerbTeeth, slabJoints, roadProfile);
    }

    public bool TryQuery(in Vector3 worldPositionMeters, out TrackSurfaceSample sample)
    {
        if (!_surfaceQuery.TryQuery(in worldPositionMeters, out sample)) return false;
        if (_blends.Length == 0) return true;
        RoadProjection road = _road.Project(new(worldPositionMeters.X, worldPositionMeters.Y));
        if (road.Station <= 0 || road.Station >= _road.Length) return true;

        foreach (SurfaceBlend blend in _blends)
        {
            float distance = MathF.Abs(road.Distance - blend.OffsetMeters);
            if (distance >= blend.HalfWidthMeters ||
                (sample.MaterialId != blend.Inside && sample.MaterialId != blend.Outside)) continue;
            SurfaceMaterialId other = sample.MaterialId == blend.Inside ? blend.Outside : blend.Inside;
            float fraction = 1f - distance / blend.HalfWidthMeters;
            float weight = .5f * fraction * fraction * (3f - 2f * fraction);
            sample.SecondarySurface = FlatBvhTrackQuery.ToSurfaceType(other);
            sample.SecondarySurfaceWeight = weight;
            sample.SurfaceRoughness = float.Lerp(sample.SurfaceRoughness, FlatBvhTrackQuery.Roughness(other), weight);
            break;
        }
        return true;
    }

    /// <summary>Height, normal and material only. Skips the surface blends, which do not change the geometry.</summary>
    internal bool TryQueryGeometry(in Vector3 worldPositionMeters, out TrackSurfaceSample sample) =>
        _surfaceQuery.TryQuery(in worldPositionMeters, out sample);

    /// <summary>Triangles under a horizontal box and the bound of their heights, for <see cref="TryQueryGeometryRegion"/>.</summary>
    internal int GatherGeometryRegion(Vector2 min, Vector2 max, Span<int> slots, out float maxHeight) =>
        _surfaceQuery.GatherRegion(min, max, slots, out maxHeight);

    /// <summary><see cref="TryQueryGeometry"/> for a point of a box gathered by <see cref="GatherGeometryRegion"/>.</summary>
    internal bool TryQueryGeometryRegion(ReadOnlySpan<int> slots, in Vector3 worldPositionMeters, out TrackSurfaceSample sample) =>
        _surfaceQuery.TryQueryRegion(slots, in worldPositionMeters, out sample);

    internal static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    public bool TryQueryCollision(in Vector3 worldPositionMeters, float radiusMeters, out TrackCollisionSample sample) =>
        _collisionQuery.TryQueryCollision(in worldPositionMeters, radiusMeters, out sample);

    public int CollectChassisContacts(in Vector3 centerMeters, float radiusMeters, Span<TrackCollisionSample> contacts) =>
        _collisionQuery.CollectChassisContacts(in centerMeters, radiusMeters, contacts);

    public bool TrySweepChassisSphere(in ChassisSphereSweep sweep, bool includeInitialOverlap, out float fraction) =>
        _collisionQuery.TrySweepChassisSphere(in sweep, includeInitialOverlap, out fraction);
}

public readonly record struct SurfaceBlend(float OffsetMeters, float HalfWidthMeters, SurfaceMaterialId Inside, SurfaceMaterialId Outside);
