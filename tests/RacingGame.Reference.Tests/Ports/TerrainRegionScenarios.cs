using RacingGame.Physics;
using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Reference.Tests;

/// <summary>
/// The chassis probes query the terrain through <see cref="ImportedTrack.GatherGeometryRegion"/> and
/// <see cref="ImportedTrack.TryQueryGeometryRegion"/>: over the imported stage, every point of a gathered footprint must give
/// the bits of <see cref="ImportedTrack.TryQueryGeometry"/>, and never a height above the footprint's bound.
/// </summary>
internal static class TerrainRegionScenarios
{
    private const int Footprints = 4000;
    private const int PointsPerFootprint = 48;

    public static void Verify(StageSetup stage)
    {
        ImportedTrack terrain = stage.Terrain;
        RoadAlignment road = stage.Course.Road;
        Random random = new(20261202);
        Span<int> slots = stackalloc int[512];
        int points = 0, supported = 0, overflows = 0, largest = 0;
        for (int footprint = 0; footprint < Footprints; footprint++)
        {
            RoadFrame frame = road.At(random.NextSingle() * road.Length);
            Vector2 side = new(-frame.Forward.Y, frame.Forward.X);
            Vector2 center = frame.XY + side * ((random.NextSingle() * 2f - 1f) * 25f);
            Vector2 half = new(.2f + random.NextSingle() * 3f, .2f + random.NextSingle() * 3f);
            Vector2 min = center - half, max = center + half;
            int count = terrain.GatherGeometryRegion(min, max, slots, out float bound);
            if (count < 0) { overflows++; continue; }
            largest = Math.Max(largest, count);
            for (int i = 0; i < PointsPerFootprint; i++)
            {
                // Corners and edges first: the points the margins must cover.
                Vector2 t = i < 4 ? new(i & 1, i >> 1) : i < 8 ? new(random.NextSingle(), (i & 1)) : new(random.NextSingle(), random.NextSingle());
                Vector2 xy = min + (max - min) * t;
                Vector3 point = new(xy, frame.Center.Z + (random.NextSingle() * 2f - 1f) * 5f);
                bool full = terrain.TryQueryGeometry(in point, out var expected);
                bool region = terrain.TryQueryGeometryRegion(slots[..count], in point, out var actual);
                points++;
                Require(full == region && SameBits(expected, actual),
                    $"zone ({min.X:F2}, {min.Y:F2})-({max.X:F2}, {max.Y:F2}) : requête par zone différente en ({xy.X:F3}, {xy.Y:F3})");
                if (!full) continue;
                supported++;
                Require(expected.HeightMeters <= bound,
                    $"hauteur {expected.HeightMeters:F4} m au-dessus du majorant {bound:F4} m en ({xy.X:F3}, {xy.Y:F3})");
            }
        }
        Require(supported > points / 2, $"{supported}/{points} points sur le terrain : tirage hors de la piste");
        Require(overflows == 0, $"{overflows} emprise(s) de plus de {slots.Length} triangles");
        Console.WriteLine($"    {points} points dans {Footprints} emprises, {supported} sur le terrain, au plus {largest} triangles par emprise");
    }

    private static bool SameBits(TrackSurfaceSample a, TrackSurfaceSample b) =>
        MemoryMarshal.AsBytes(new ReadOnlySpan<TrackSurfaceSample>(ref a)).SequenceEqual(MemoryMarshal.AsBytes(new ReadOnlySpan<TrackSurfaceSample>(ref b)));

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
