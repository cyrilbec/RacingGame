using System.Numerics;

namespace RacingGame.Physics.Track;

public enum StagePropKind
{
    StoneHouse, PlasterHouse, Barn, Church, Wall, HayBale, Hedge, Chevron, Bridge,
    StartArch, FinishArch, Guardrail, RailPost, Checkpoint, Pine, Rock
}

/// <summary>A Godot model pose expressed in physical world coordinates. Facing is the model's +Z.</summary>
public readonly record struct StageProp(
    StagePropKind Kind, float Station, Vector3 Origin, Vector2 Facing, Vector3 Scale, Vector3 ModelSize,
    float LocalRoll, IReadOnlyList<StageSolid> Solids)
{
    public Vector2 ModelRight => new(-Facing.Y, Facing.X);
    public Vector3 Right => new Vector3(ModelRight, 0) * MathF.Cos(LocalRoll) + Vector3.UnitZ * MathF.Sin(LocalRoll);
    public Vector3 Up => Vector3.Cross(new Vector3(Facing, 0), Right);

    public IEnumerable<StageFootprint> Footprints()
    {
        // A bridge and arch span the course above or below the driving envelope.
        // Their low parts are confined to the independently checked parapets and feet.
        if (Kind is StagePropKind.Bridge or StagePropKind.StartArch or StagePropKind.FinishArch)
            return Solids.Select(solid => solid.Footprint);
        Vector2 center = new(Origin.X, Origin.Y);
        Vector2 half = new(
            .5f * (ModelSize.X * MathF.Abs(Scale.X * MathF.Cos(LocalRoll)) +
                ModelSize.Y * Scale.Y * MathF.Abs(MathF.Sin(LocalRoll))),
            .5f * ModelSize.Z * Scale.Z);
        return [new StageFootprint(center, ModelRight, half)];
    }
}

public readonly record struct StageFootprint(Vector2 Center, Vector2 Right, Vector2 HalfSize)
{
    public float RoadClearance(RoadAlignment road)
    {
        Vector2 front = new(Right.Y, -Right.X);
        Vector2 center = Center, right = Right, half = HalfSize;
        float best = road.Project(Center).Distance;
        IReadOnlyList<RoadFrame> frames = road.Frames;
        Vector2 a = ToLocal(frames[0].XY);
        for (int i = 1; i < frames.Count; i++)
        {
            Vector2 b = ToLocal(frames[i].XY);
            // The closest pair includes a vertex unless the segment intersects the rectangle.
            if (Intersects(a, b)) return 0;
            best = MathF.Min(best, Vector2.Max(Vector2.Abs(a) - HalfSize, Vector2.Zero).Length());
            best = MathF.Min(best, Vector2.Max(Vector2.Abs(b) - HalfSize, Vector2.Zero).Length());
            Vector2 edge = b - a;
            for (int side = 0; side < 4; side++)
            {
                Vector2 corner = new((side & 1) == 0 ? -half.X : half.X, (side & 2) == 0 ? -half.Y : half.Y);
                float t = Math.Clamp(Vector2.Dot(corner - a, edge) / edge.LengthSquared(), 0, 1);
                best = MathF.Min(best, Vector2.Distance(corner, a + t * edge));
            }
            a = b;
        }
        return best;

        Vector2 ToLocal(Vector2 point) => new(Vector2.Dot(point - center, right), Vector2.Dot(point - center, front));

        bool Intersects(Vector2 p, Vector2 q)
        {
            Vector2 delta = q - p;
            float enter = 0, exit = 1;
            return Clip(p.X, delta.X, half.X, ref enter, ref exit) &&
                Clip(p.Y, delta.Y, half.Y, ref enter, ref exit);
        }
    }

    private static bool Clip(float origin, float delta, float halfWidth, ref float enter, ref float exit)
    {
        if (MathF.Abs(delta) < 1e-6f) return MathF.Abs(origin) <= halfWidth;
        float a = (-halfWidth - origin) / delta, b = (halfWidth - origin) / delta;
        enter = MathF.Max(enter, MathF.Min(a, b));
        exit = MathF.Min(exit, MathF.Max(a, b));
        return enter <= exit;
    }

}

public readonly record struct StageSolid(Vector3 Center, Vector3 Right, Vector3 Up, Vector3 Front, Vector3 HalfSize)
{
    public StageFootprint Footprint => new(new(Center.X, Center.Y), Vector2.Normalize(new(Right.X, Right.Y)),
        new(HalfSize.X * new Vector2(Right.X, Right.Y).Length() + HalfSize.Y * new Vector2(Up.X, Up.Y).Length(), HalfSize.Z));
}
