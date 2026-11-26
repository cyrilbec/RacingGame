using System.Numerics;

namespace RacingGame.Physics.Track;

public readonly record struct RoadFrame(float Station, Vector3 Center, Vector2 Forward, float Bank, float Curvature)
{
    public Vector2 XY => new(Center.X, Center.Y);
    // The world vertical is Z in the solver and Y in Godot.
    public Vector2 Right
    {
        get
        {
            Vector3 right = Vector3.Cross(new Vector3(Forward, 0), Vector3.UnitZ);
            return new(right.X, right.Y);
        }
    }

    public Vector2 Left => -Right;
    public Vector3 AtOffset(float leftMeters) =>
        Center + new Vector3(Left * leftMeters, MathF.Tan(Bank) * leftMeters);
}

public readonly record struct RoadProjection(float Station, float Offset, float Distance);

public readonly record struct RoadBend(float Entry, float Exit, float TurnRadians, float Radius)
{
    public bool IsHairpin => MathF.Abs(TurnRadians) > 2.5f;
}
