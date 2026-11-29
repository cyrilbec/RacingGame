using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Airflow map (65 x 33 nodes) of the glass, precomputed at construction (contract forces).</summary>
internal sealed class WindscreenAirflow
{
    public const int NodesX = 65, NodesY = 33;

    private readonly float[] _mx = new float[NodesX * NodesY];
    private readonly float[] _my = new float[NodesX * NodesY];

    public WindscreenAirflow(WindscreenGlass glass)
    {
        ArgumentNullException.ThrowIfNull(glass);
        WidthMeters = glass.WidthMeters;
        HeightMeters = glass.HeightMeters;
        for (int j = 0; j < NodesY; j++)
        {
            float y = j * HeightMeters / (NodesY - 1);
            for (int i = 0; i < NodesX; i++)
            {
                float x = i * WidthMeters / (NodesX - 1);
                Vector2 m = WindscreenDropPhysics.AirflowFactors(x, y, WidthMeters, HeightMeters, glass.ParkLineMeters);
                _mx[j * NodesX + i] = m.X;
                _my[j * NodesX + i] = m.Y;
            }
        }
    }

    public float WidthMeters { get; }
    public float HeightMeters { get; }

    /// <summary>Bilinear (m_x, m_y) at (x, y), clamped to the edges.</summary>
    public Vector2 Sample(float x, float y)
    {
        float gx = Math.Clamp(x / WidthMeters * (NodesX - 1), 0f, NodesX - 1);
        float gy = Math.Clamp(y / HeightMeters * (NodesY - 1), 0f, NodesY - 1);
        int i = Math.Min((int)gx, NodesX - 2), j = Math.Min((int)gy, NodesY - 2);
        float tx = gx - i, ty = gy - j;
        int k = j * NodesX + i;
        float mx = Lerp2(_mx, k, tx, ty), my = Lerp2(_my, k, tx, ty);
        return new Vector2(mx, my);
    }

    private static float Lerp2(float[] a, int k, float tx, float ty)
    {
        float bottom = a[k] + (a[k + 1] - a[k]) * tx;
        float top = a[k + NodesX] + (a[k + NodesX + 1] - a[k + NodesX]) * tx;
        return bottom + (top - bottom) * ty;
    }
}
