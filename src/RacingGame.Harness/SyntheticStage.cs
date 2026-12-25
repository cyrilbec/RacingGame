using RacingGame.Physics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Builds small flat stages in memory through the real package reader (<c>stage.json</c>, <c>route.json</c>,
/// <c>terrain.bin</c>), so scenarios can run on circuits other than the shipped one. A course is a sequence of
/// straights and constant-radius arcs; a loop repeats its segments past the finish so the road covers the whole lap.
/// </summary>
public static class SyntheticStage
{
    /// <summary>A straight (<c>Radius</c> = 0) or an arc; a positive <c>Radius</c> turns left, a negative one right.</summary>
    public readonly record struct Segment(float LengthMeters, float Radius = 0f)
    {
        public static Segment Straight(float length) => new(length);
        public static Segment Left(float radius, float angleRadians) => new(radius * angleRadians, radius);
        public static Segment Right(float radius, float angleRadians) => new(radius * angleRadians, -radius);
    }

    public const float StartStation = 35f;
    public const float AsphaltHalfWidth = 6f;

    /// <summary>Distance from the axis to the face of the wall of <see cref="Oval"/>: past the run-off, before the edge of the terrain.</summary>
    public const float OvalWallMeters = 14f;

    /// <summary>A stadium: two straights of <paramref name="straight"/> metres joined by two half-circles, walled on the outside so that no car leaves the terrain there.</summary>
    public static StageSetup Oval(float straight = 300f, float radius = 90f, SurfaceMaterialId? surface = null) =>
        Build(OvalSegments(straight, radius), loop: true, surface ?? SurfaceMaterialId.Asphalt, wall: OvalWall(straight, radius));

    private static Segment[] OvalSegments(float straight, float radius) =>
        [Segment.Straight(straight), Segment.Left(radius, MathF.PI), Segment.Straight(straight), Segment.Left(radius, MathF.PI)];

    // One lap of panels: the road runs past the finish over its first metres, which must not be walled twice. Half a metre of slack keeps the last panel.
    private static Wall OvalWall(float straight, float radius) =>
        new(0f, OvalSegments(straight, radius).Sum(s => s.LengthMeters) + .5f, OvalWallMeters);

    /// <summary>A point-to-point stage with a left and a right bend between straights.</summary>
    public static StageSetup Chicane() =>
        Build([Segment.Straight(250f), Segment.Left(70f, MathF.PI / 2), Segment.Right(70f, MathF.PI / 2), Segment.Straight(250f)],
            loop: false, SurfaceMaterialId.Asphalt);

    /// <summary>A thin vertical wall on the right of the road between two stations, its face <c>DistanceRightMeters</c> from the axis.</summary>
    public readonly record struct Wall(float FromStation, float ToStation, float DistanceRightMeters);

    public static StageSetup Build(IReadOnlyList<Segment> segments, bool loop, SurfaceMaterialId surface, float halfWidth = AsphaltHalfWidth,
        Wall? wall = null)
    {
        Dictionary<string, byte[]> files = Files(segments, loop, surface, halfWidth, wall);
        Stream Open(string name) => new MemoryStream(files[name]);
        return StagePackage.Read(Open).Load(Open);
    }

    /// <summary>Writes the stadium <see cref="Oval"/> as a stage package (<c>stage.json</c>, <c>route.json</c>, <c>terrain.bin</c>) under <paramref name="directory"/>, for programs that read a content folder.</summary>
    public static void WriteOval(string directory, float straight = 300f, float radius = 90f)
    {
        Directory.CreateDirectory(directory);
        foreach ((string name, byte[] bytes) in Files(OvalSegments(straight, radius), loop: true, SurfaceMaterialId.Asphalt, AsphaltHalfWidth, OvalWall(straight, radius)))
            File.WriteAllBytes(Path.Combine(directory, name), bytes);
    }

    private static Dictionary<string, byte[]> Files(IReadOnlyList<Segment> segments, bool loop, SurfaceMaterialId surface, float halfWidth, Wall? wall)
    {
        float lap = segments.Sum(s => s.LengthMeters);
        float finish = loop ? StartStation + lap : lap - 10f;
        // The road runs a little past the finish line, and a loop keeps turning along the first segments.
        float roadLength = finish + 12f;
        List<(float Station, Vector2 Position, Vector2 Forward, float Curvature)> frames = [];
        Vector2 position = new(0, 0), forward = Vector2.UnitX;
        double station = 0;
        const float step = 2f;
        while (true)
        {
            // Steps stop at segment boundaries: an arc must turn exactly its angle for the loop to close.
            (Segment segment, float remaining) = Locate(segments, (float)(station % lap));
            float curvature = segment.Radius == 0 ? 0 : 1f / segment.Radius;
            frames.Add(((float)station, position, forward, curvature));
            if (station >= roadLength) break;
            float ds = (float)Math.Min(Math.Min(step, roadLength - station), remaining);
            float turn = curvature * ds;
            // Integrate along the arc through its mid-heading.
            float mid = MathF.Atan2(forward.Y, forward.X) + turn / 2;
            position += ds * new Vector2(MathF.Cos(mid), MathF.Sin(mid));
            float heading = MathF.Atan2(forward.Y, forward.X) + turn;
            forward = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
            station += ds;
        }

        MemoryStream terrain = new();
        WriteTerrain(terrain, frames, halfWidth, surface);
        string route = JsonSerializer.Serialize(new
        {
            frames = frames.Select(f => new
            {
                station = f.Station,
                center = new { x = f.Position.X, y = f.Position.Y, z = 0f },
                forward = new { x = f.Forward.X, y = f.Forward.Y },
                bank = 0f,
                curvature = f.Curvature,
            }),
        });
        float checkpointSpan = (finish - StartStation) / 5f;
        string stage = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            displayName = loop ? "Synthetic loop" : "Synthetic stage",
            route = "route.json",
            terrain = "terrain.bin",
            visual = "synthetic.glb",
            obstacles = wall is null ? null : "obstacles.json",
            timing = new
            {
                spawnStationMeters = 5f,
                startStationMeters = StartStation,
                checkpointsMeters = Enumerable.Range(1, 4).Select(i => StartStation + i * checkpointSpan).ToArray(),
                finishStationMeters = finish,
                gateHalfWidthMeters = halfWidth + 2f,
                gateHalfHeightMeters = 4f,
            },
        });
        Dictionary<string, byte[]> files = new()
        {
            ["stage.json"] = Encoding.UTF8.GetBytes(stage),
            ["route.json"] = Encoding.UTF8.GetBytes(route),
            ["terrain.bin"] = terrain.ToArray(),
        };
        if (wall is { } w) files["obstacles.json"] = Encoding.UTF8.GetBytes(WallJson(frames, w));
        return files;
    }

    private static string WallJson(List<(float Station, Vector2 Position, Vector2 Forward, float Curvature)> frames, Wall wall)
    {
        const float thickness = .1f, height = 2.5f;
        List<object> panels = [];
        for (int i = 0; i < frames.Count - 1; i++)
        {
            if (frames[i].Station < wall.FromStation || frames[i + 1].Station > wall.ToStation) continue;
            Vector2 along = frames[i + 1].Position - frames[i].Position;
            float length = along.Length();
            if (length < 1e-3f) continue;
            Vector2 front = along / length, right = new(front.Y, -front.X);
            Vector2 centre = (frames[i].Position + frames[i + 1].Position) / 2 + right * (wall.DistanceRightMeters + thickness);
            panels.Add(new
            {
                center = new { x = centre.X, y = centre.Y, z = 0f },
                right = new { x = right.X, y = right.Y, z = 0f },
                up = new { x = 0f, y = 0f, z = 1f },
                front = new { x = front.X, y = front.Y, z = 0f },
                halfSize = new { x = thickness, y = height, z = length / 2 + .025f },
            });
        }
        return JsonSerializer.Serialize(panels);
    }

    /// <summary>The segment at a distance along the lap and the length left in it; a point on a boundary belongs to the next segment.</summary>
    private static (Segment Segment, float Remaining) Locate(IReadOnlyList<Segment> segments, float along)
    {
        foreach (Segment segment in segments)
        {
            if (along < segment.LengthMeters - 1e-3f) return (segment, segment.LengthMeters - along);
            along -= segment.LengthMeters;
        }
        // Within a millimetre of the end of the lap: the lap starts over.
        return (segments[0], segments[0].LengthMeters);
    }

    /// <summary>A ribbon along the road: the paved surface between grass margins, as the terrain format stores it.</summary>
    private static void WriteTerrain(Stream output, List<(float Station, Vector2 Position, Vector2 Forward, float Curvature)> frames,
        float halfWidth, SurfaceMaterialId surface)
    {
        const float margin = 10f;
        float[] lateral = [-(halfWidth + margin), -halfWidth, halfWidth, halfWidth + margin];
        SurfaceMaterialId[] material = [SurfaceMaterialId.Grass, surface, SurfaceMaterialId.Grass];
        int columns = lateral.Length;
        using BinaryWriter writer = new(output, Encoding.UTF8, leaveOpen: true);
        writer.Write("RST1");
        writer.Write(frames.Count * columns);
        writer.Write((frames.Count - 1) * (columns - 1) * 2);
        foreach (var frame in frames)
        {
            // The right-hand normal of the heading; the lateral lists run from left to right.
            Vector2 right = new(frame.Forward.Y, -frame.Forward.X);
            foreach (float offset in lateral)
            {
                Vector2 p = frame.Position + offset * right;
                writer.Write(p.X); writer.Write(p.Y); writer.Write(0f);
                writer.Write(0f); writer.Write(0f); writer.Write(0f);
            }
        }
        for (int i = 0; i < frames.Count - 1; i++)
            for (int c = 0; c < columns - 1; c++)
            {
                int a = i * columns + c, b = i * columns + c + 1, d = (i + 1) * columns + c, e = (i + 1) * columns + c + 1;
                // Counter-clockwise seen from above (Z up): (left, right, next left) then (right, next right, next left).
                writer.Write(a); writer.Write(b); writer.Write(d); writer.Write((byte)material[c]);
                writer.Write(b); writer.Write(e); writer.Write(d); writer.Write((byte)material[c]);
            }
    }
}
