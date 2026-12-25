using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Stationing and projection over an imported axis, in horizontal metres.</summary>
public sealed class RoadAlignment
{
    private const int ProjectionBlockSize = 16;
    private readonly record struct ProjectionBounds(Vector2 Min, Vector2 Max);
    private readonly bool _orderedByX;
    private readonly ProjectionBounds[] _projectionBounds;
    public IReadOnlyList<RoadFrame> Frames { get; }
    public IReadOnlyList<RoadBend> Bends { get; }
    public float Length => Frames[^1].Station;
    /// <summary>True when the last frame is within 10 m of the first (same rule as the water grid).</summary>
    public bool IsLoop { get; }
    /// <summary>Distance (m) between the first and the last frame: the gap the grids close by wrapping their stations.</summary>
    public float ClosingGapMeters { get; }

    public RoadAlignment(IEnumerable<RoadFrame> frames, IEnumerable<RoadBend> bends)
    {
        RoadFrame[] samples = frames.ToArray();
        if (samples.Length < 2 || samples[0].Station != 0)
            throw new InvalidDataException("The route must have at least two frames and start at station zero.");

        _orderedByX = true;
        for (int i = 0; i < samples.Length; i++)
        {
            RoadFrame frame = samples[i];
            if (!float.IsFinite(frame.Station) || !float.IsFinite(frame.Center.X) ||
                !float.IsFinite(frame.Center.Y) || !float.IsFinite(frame.Center.Z) ||
                !(MathF.Abs(frame.Forward.LengthSquared() - 1) < .001f) ||
                !float.IsFinite(frame.Bank) || MathF.Abs(frame.Bank) >= MathF.PI / 2 ||
                !float.IsFinite(frame.Curvature))
                throw new InvalidDataException($"Invalid route frame at index {i}.");
            if (i == 0) continue;

            RoadFrame previous = samples[i - 1];
            if (previous.Station >= frame.Station || Vector2.DistanceSquared(previous.XY, frame.XY) < 1e-8f ||
                Vector2.Dot(previous.Forward, frame.Forward) <= -.999f)
                throw new InvalidDataException($"Invalid route segment ending at frame {i}.");
            _orderedByX &= previous.Center.X <= frame.Center.X;
        }
        Frames = Array.AsReadOnly(samples);
        ClosingGapMeters = Vector2.Distance(samples[0].XY, samples[^1].XY);
        IsLoop = ClosingGapMeters < 10f;
        Bends = Array.AsReadOnly(bends.ToArray());
        _projectionBounds = _orderedByX ? [] : BuildProjectionBounds(samples);
    }

    public RoadFrame At(float station)
    {
        int index = LowerBound(station, byStation: true);
        if (index == 0 || index == Frames.Count) return Frames[Math.Min(index, Frames.Count - 1)];
        RoadFrame a = Frames[index - 1], b = Frames[index];
        float t = (station - a.Station) / (b.Station - a.Station);
        return new(station, Vector3.Lerp(a.Center, b.Center, t),
            Vector2.Normalize(Vector2.Lerp(a.Forward, b.Forward, t)),
            float.Lerp(a.Bank, b.Bank, t), float.Lerp(a.Curvature, b.Curvature, t));
    }

    public RoadProjection Project(Vector2 point)
    {
        int hint = -1;
        return Project(point, ref hint);
    }

    /// <summary>
    /// Same answer, bit for bit, as <see cref="Project(Vector2)"/>. <paramref name="hint"/> is a memo owned by the caller (the block of its previous answer,
    /// any value being accepted): it only lets the search skip blocks farther than that one, so it is not simulation state.
    /// </summary>
    public RoadProjection Project(Vector2 point, ref int hint)
    {
        float best = float.PositiveInfinity;
        float station = 0, offset = 0;
        int segment = -1;
        if (_orderedByX)
        {
            int pivot = LowerBound(point.X, byStation: false);
            for (int i = Math.Min(pivot, Frames.Count - 2); i < Frames.Count - 1; i++)
            {
                if (Frames[i].Center.X - point.X > MathF.Sqrt(best)) break;
                Check(i);
            }
            for (int i = Math.Min(pivot - 1, Frames.Count - 2); i >= 0; i--)
            {
                if (point.X - Frames[i + 1].Center.X > MathF.Sqrt(best)) break;
                Check(i);
            }
        }
        else
        {
            float reach = Reach(point, hint);
            for (int block = 0; block < _projectionBounds.Length; block++)
            {
                ProjectionBounds bounds = _projectionBounds[block];
                Vector2 nearest = Vector2.Clamp(point, bounds.Min, bounds.Max);
                if (Vector2.DistanceSquared(point, nearest) > MathF.Min(best, reach)) continue;

                int first = block * ProjectionBlockSize;
                int end = Math.Min(first + ProjectionBlockSize, Frames.Count - 1);
                for (int i = first; i < end; i++) Check(i);
            }
            if (segment >= 0) hint = segment / ProjectionBlockSize;
        }
        return new(station, offset, MathF.Sqrt(best));

        void Check(int i)
        {
            RoadFrame a = Frames[i], b = Frames[i + 1];
            Vector2 delta = b.XY - a.XY;
            float t = Math.Clamp(Vector2.Dot(point - a.XY, delta) / delta.LengthSquared(), 0, 1);
            Vector2 difference = point - (a.XY + delta * t);
            float distance = difference.LengthSquared();
            if (distance >= best) return;
            best = distance;
            segment = i;
            station = float.Lerp(a.Station, b.Station, t);
            offset = MathF.CopySign(MathF.Sqrt(distance), delta.X * difference.Y - delta.Y * difference.X);
        }
    }

    // Squared distance no block beyond can beat: the nearest segment of the hinted block, widened so that the rounding of the block
    // boxes can never drop the answer. Infinite without a usable hint.
    private float Reach(Vector2 point, int hint)
    {
        float nearest = float.PositiveInfinity;
        if ((uint)hint >= (uint)_projectionBounds.Length) return nearest;
        int first = hint * ProjectionBlockSize;
        int end = Math.Min(first + ProjectionBlockSize, Frames.Count - 1);
        for (int i = first; i < end; i++)
        {
            Vector2 a = Frames[i].XY, delta = Frames[i + 1].XY - a;
            float t = Math.Clamp(Vector2.Dot(point - a, delta) / delta.LengthSquared(), 0, 1);
            float distance = (point - (a + delta * t)).LengthSquared();
            if (distance < nearest) nearest = distance;
        }
        return nearest * 1.001f + .01f;
    }

    private static ProjectionBounds[] BuildProjectionBounds(RoadFrame[] frames)
    {
        int segments = frames.Length - 1;
        ProjectionBounds[] bounds = new ProjectionBounds[(segments - 1) / ProjectionBlockSize + 1];
        for (int block = 0; block < bounds.Length; block++)
        {
            int first = block * ProjectionBlockSize;
            int end = Math.Min(first + ProjectionBlockSize, segments);
            Vector2 min = frames[first].XY, max = min;
            for (int i = first + 1; i <= end; i++)
            {
                min = Vector2.Min(min, frames[i].XY);
                max = Vector2.Max(max, frames[i].XY);
            }
            bounds[block] = new(new(MathF.BitDecrement(min.X), MathF.BitDecrement(min.Y)),
                new(MathF.BitIncrement(max.X), MathF.BitIncrement(max.Y)));
        }
        return bounds;
    }

    private int LowerBound(float value, bool byStation)
    {
        int first = 0, end = Frames.Count;
        while (first < end)
        {
            int middle = (first + end) / 2;
            float coordinate = byStation ? Frames[middle].Station : Frames[middle].Center.X;
            if (coordinate < value) first = middle + 1;
            else end = middle;
        }
        return first;
    }
}
