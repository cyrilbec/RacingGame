using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Airflow map (65 x 33 nodes) of the glass. Skeleton: <see cref="Sample"/> returns zero until the drag prompt.</summary>
internal sealed class WindscreenAirflow
{
    public const int NodesX = 65, NodesY = 33;

    public WindscreenAirflow(WindscreenGlass glass)
    {
        ArgumentNullException.ThrowIfNull(glass);
        WidthMeters = glass.WidthMeters;
        HeightMeters = glass.HeightMeters;
    }

    public float WidthMeters { get; }
    public float HeightMeters { get; }

    /// <summary>Bilinear (m_x, m_y) at (x, y), clamped to the edges.</summary>
    public Vector2 Sample(float x, float y) => Vector2.Zero;
}
