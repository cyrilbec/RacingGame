using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>How a corridor is read from a stage. Defaults suit a tarmac circuit.</summary>
public sealed record CorridorOptions
{
    /// <summary>Nominal distance between nodes, in metres. The real spacing divides the course evenly.</summary>
    public float SpacingMeters { get; init; } = 5f;
    /// <summary>Furthest lateral reach scanned on each side of the road axis, in metres.</summary>
    public float MaxHalfWidthMeters { get; init; } = 14f;
    /// <summary>Distance kept from the edge of the drivable surface, in metres (negative lets a wheel run past it).</summary>
    public float EdgeMarginMeters { get; init; }
    /// <summary>Materials a driver may run on. Anything else (grass, gravel...) bounds the corridor.</summary>
    public IReadOnlyList<SurfaceMaterialId> DrivableMaterials { get; init; } = [SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb];
    /// <summary>The limits never get wider than the nearest obstacle (a wall, a bollard: anything the probe of the scan collides with) within one node on either side.
    /// False (default): the limits are the moving average of the scan, which smooths the ripples of the road material but also widens a local pinch
    /// (the end of a pit wall) by the width of its neighbours, so a line that follows the limits runs into the obstacle.</summary>
    public bool KeepPinches { get; init; }
    /// <summary>With <see cref="KeepPinches"/>, the edge of the drivable materials counts as an obstacle: the apex of a tight corner, narrower than what the moving
    /// average leaves there, keeps its kerb or its grass out of the corridor.</summary>
    public bool KeepEdges { get; init; }
    /// <summary>Largest rise or fall of the surface between two readings of the scan (0.25 m apart), in metres: past it (a pavement drawn in the material
    /// of the road) the corridor ends there. Infinite by default: only the material and the obstacles count.</summary>
    public float MaxStepMeters { get; init; } = float.PositiveInfinity;
    /// <summary>Gap left between an obstacle and the edge of the car (<see cref="EdgeMarginMeters"/>), in metres. The scan stops with its probe, a sphere of 0.4 m, against
    /// the obstacle: by default that radius adds to the margin and the car stays 0.4 m further from the walls than the margin says.</summary>
    public float ObstacleGapMeters { get; init; } = ProbeRadius;
    internal const float ProbeRadius = .4f;
    /// <summary>Largest height of a kerb over the road it borders (its cross slope extended), in metres: a higher one throws the car in the air and
    /// bounds the corridor. Infinite by default.</summary>
    public float MaxCurbHeightMeters { get; init; } = float.PositiveInfinity;
}

/// <summary>
/// The drivable ribbon of a stage, sampled at even stations: axis, drivable limits on each side, and grade.
/// It knows nothing about vehicles. Offsets are signed metres to the right of the axis, as <see cref="RoadFrame.Right"/>.
/// A circuit whose finish line is its start line is a loop; any other course is open.
/// </summary>
public sealed class DrivableCorridor
{
    private readonly Vector2[] _centre;
    private readonly Vector2[] _normal;
    private readonly float[] _lower;
    private readonly float[] _upper;
    private readonly float[] _grade;
    private readonly float[] _bank;
    private readonly float[] _crest;

    public bool IsLoop { get; }
    public int Count { get; }
    public float SpacingMeters { get; }
    /// <summary>Station of node zero on the road axis.</summary>
    public float FirstStation { get; }
    /// <summary>Distance covered from node zero to the last node (a loop closes back on node zero).</summary>
    public float LengthMeters { get; }

    public DrivableCorridor(StageSetup stage, CorridorOptions? options = null)
    {
        options ??= new CorridorOptions();
        StageCourse course = stage.Course;
        RoadAlignment road = course.Road;
        RoadFrame start = road.At(course.StartStation), finish = road.At(course.FinishStation);
        IsLoop = Vector3.Distance(start.Center, finish.Center) < 1f && Vector2.Dot(start.Forward, finish.Forward) > .999f;
        FirstStation = IsLoop ? course.StartStation : MathF.Min(course.SpawnStation, course.StartStation);
        float span = course.FinishStation - FirstStation;
        if (span < 2 * options.SpacingMeters)
            throw new InvalidOperationException("The course is too short to build a corridor.");

        int intervals = Math.Max(4, (int)MathF.Round(span / options.SpacingMeters));
        Count = IsLoop ? intervals : intervals + 1;
        SpacingMeters = span / intervals;
        LengthMeters = span;
        _centre = new Vector2[Count];
        _normal = new Vector2[Count];
        _lower = new float[Count];
        _upper = new float[Count];
        _grade = new float[Count];
        _bank = new float[Count];
        _crest = new float[Count];
        float[] height = new float[Count];
        for (int i = 0; i < Count; i++)
        {
            RoadFrame frame = road.At(FirstStation + i * SpacingMeters);
            _centre[i] = frame.XY;
            _normal[i] = frame.Right;
            height[i] = frame.Center.Z;
            _lower[i] = -Reach(stage.Terrain, frame, -1, options) + options.EdgeMarginMeters;
            _upper[i] = Reach(stage.Terrain, frame, +1, options) - options.EdgeMarginMeters;
            _bank[i] = Bank(stage.Terrain, frame);
        }
        // A kerb tip can lie between two nodes: its scan is four times finer than the nodes.
        int fine = options.KeepEdges ? 4 : 1;
        float[]? rawLower = options.KeepPinches ? new float[Count * fine] : null, rawUpper = options.KeepPinches ? new float[Count * fine] : null;
        if (rawLower is not null && rawUpper is not null)
            for (int i = 0; i < rawLower.Length; i++)
            {
                RoadFrame frame = road.At(FirstStation + MathF.Min(i * SpacingMeters / fine, span));
                rawLower[i] = -Reach(stage.Terrain, frame, -1, options, obstaclesOnly: !options.KeepEdges) + options.EdgeMarginMeters;
                rawUpper[i] = Reach(stage.Terrain, frame, +1, options, obstaclesOnly: !options.KeepEdges) - options.EdgeMarginMeters;
            }
        Smooth(_lower);
        Smooth(_upper);
        if (rawLower is not null && rawUpper is not null)
            for (int i = 0; i < Count; i++)
                for (int k = -fine; k <= fine; k++)
                {
                    int at = i * fine + k, last = Count * fine - 1;
                    at = IsLoop ? (at + Count * fine) % (Count * fine) : Math.Clamp(at, 0, last);
                    _lower[i] = MathF.Max(_lower[i], rawLower[at]);
                    _upper[i] = MathF.Min(_upper[i], rawUpper[at]);
                }
        for (int i = 0; i < Count; i++)
        {
            if (_lower[i] > _upper[i]) _lower[i] = _upper[i] = (_lower[i] + _upper[i]) / 2;
            // Sine of the road grade over a four-node base: climbs cost drive force and help braking.
            int before = Index(i - 2), after = Index(i + 2), separation = IsLoop ? 4 : after - before;
            _grade[i] = separation == 0 ? 0 : (height[after] - height[before]) / (separation * SpacingMeters);
            // Vertical curvature over an eight-node base: the car is heavier in a dip and lighter over a crest.
            int back = Index(i - 4), front = Index(i + 4);
            float half = 4 * SpacingMeters;
            _crest[i] = IsLoop || front - back == 8 ? (height[front] - 2 * height[i] + height[back]) / (half * half) : 0f;
        }
    }

    /// <summary>Node index after a step of <paramref name="i"/>: wrapped on a loop, clamped on an open course.</summary>
    public int Index(int i) => IsLoop ? ((i % Count) + Count) % Count : Math.Clamp(i, 0, Count - 1);

    public Vector2 Centre(int i) => _centre[Index(i)];
    /// <summary>Unit vector to the right of the road axis at a node.</summary>
    public Vector2 Right(int i) => _normal[Index(i)];
    public float LowerOffset(int i) => _lower[Index(i)];
    public float UpperOffset(int i) => _upper[Index(i)];
    /// <summary>Sine of the road grade at a node (positive uphill).</summary>
    public float Grade(int i) => _grade[Index(i)];
    /// <summary>Sine of the cross slope at the axis: positive when the road falls to the left, which helps a left turn.</summary>
    public float Bank(int i) => _bank[Index(i)];
    /// <summary>Vertical curvature of the axis (1/m): positive in a dip, negative over a crest.</summary>
    public float VerticalCurvature(int i) => _crest[Index(i)];

    /// <summary>A point of the corridor at a signed lateral offset (positive to the right), clamped to its limits.</summary>
    public Vector2 Point(int i, float offsetMeters)
    {
        i = Index(i);
        return _centre[i] + Math.Clamp(offsetMeters, _lower[i], _upper[i]) * _normal[i];
    }

    /// <summary>Signed curvature (1/m, positive to the left) of the circle through three points.</summary>
    public static float Curvature(Vector2 p0, Vector2 p1, Vector2 p2)
    {
        Vector2 a = p1 - p0, b = p2 - p1;
        float denominator = a.Length() * b.Length() * (p2 - p0).Length();
        return denominator < 1e-6f ? 0 : 2 * (a.X * b.Y - a.Y * b.X) / denominator;
    }

    private static float Bank(ImportedTrack terrain, RoadFrame frame)
    {
        const float Half = 2.5f;
        bool right = terrain.TryQuery(new Vector3(frame.XY + Half * frame.Right, frame.Center.Z + .5f), out TrackSurfaceSample r);
        bool left = terrain.TryQuery(new Vector3(frame.XY - Half * frame.Right, frame.Center.Z + .5f), out TrackSurfaceSample l);
        float rise = right && left ? r.HeightMeters - l.HeightMeters : 0f;
        return MathF.Abs(rise) > 2 * Half ? 0f : rise / MathF.Sqrt(rise * rise + 4 * Half * Half);
    }

    // Lateral reach over drivable surface, level with the axis and clear of obstacles, scanned every 0.25 m.
    private static float Reach(ImportedTrack terrain, RoadFrame frame, int side, CorridorOptions options, bool obstaclesOnly = false)
    {
        float reach = 0, height = float.NaN, edge = float.NaN, slope = 0f, edgeAt = 0f, inner = float.NaN;
        for (float d = .25f; d <= options.MaxHalfWidthMeters; d += .25f)
        {
            Vector2 point = frame.XY + side * d * frame.Right;
            if (!terrain.TryQuery(new Vector3(point, frame.Center.Z + .5f), out TrackSurfaceSample sample) ||
                (!obstaclesOnly && (!options.DrivableMaterials.Contains(sample.MaterialId) || MathF.Abs(sample.HeightMeters - frame.Center.Z) > .6f)))
                break;
            if (terrain.TryQueryCollision(new Vector3(point, sample.HeightMeters + .65f), CorridorOptions.ProbeRadius, out _)) return reach + (CorridorOptions.ProbeRadius - options.ObstacleGapMeters);
            if (MathF.Abs(sample.HeightMeters - height) > options.MaxStepMeters)
                break;
            height = sample.HeightMeters;
            if (sample.MaterialId != SurfaceMaterialId.Curb)
            {
                // Cross slope of the road over its last metre.
                if (d % 1f == 0f) (slope, inner) = (float.IsNaN(inner) ? 0f : height - inner, height);
                (edge, edgeAt) = (height, d);
            }
            else if (MathF.Abs(height - (edge + slope * (d - edgeAt))) > options.MaxCurbHeightMeters) break;
            reach = d;
        }
        return reach;
    }

    /// <summary>The scan is quantised to 0.25 m; a moving average keeps the limit from carving ripples.</summary>
    private void Smooth(float[] bound)
    {
        float[] copy = (float[])bound.Clone();
        for (int i = 0; i < Count; i++)
        {
            float sum = 0;
            for (int k = -3; k <= 3; k++) sum += copy[Index(i + k)];
            bound[i] = sum / 7;
        }
    }
}
