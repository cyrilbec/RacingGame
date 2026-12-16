using System.Numerics;

namespace RacingGame.Frontend.Scene;

/// <summary>Distance au bord de la route (Godot <c>Track/VergeField.Build</c>) : fenêtre de 128 m, texel de 25 cm, octet jusqu'à 5 m.</summary>
public static class VergeMap
{
    public const int Texels = 512;
    public const float TexelMeters = 0.25f, MaxMeters = 5f, WindowMeters = Texels * TexelMeters;

    public static byte[] Build(ReadOnlySpan<float> triangles, Vector2 origin)
    {
        byte[] bytes = new byte[Texels * Texels];
        BuildInto(triangles, origin, new float[Texels * Texels], bytes);
        return bytes;
    }

    /// <summary>Comme <see cref="Build"/>, dans des tampons fournis (<see cref="Texels"/>² chacun) : aucune allocation.</summary>
    public static void BuildInto(ReadOnlySpan<float> triangles, Vector2 origin, Span<float> distance, Span<byte> bytes)
    {
        const float far = 1e6f, diagonal = 1.4142135f;
        distance = distance[..(Texels * Texels)];
        bytes = bytes[..(Texels * Texels)];
        distance.Fill(far);
        for (int t = 0; t + 5 < triangles.Length; t += 6)
        {
            float ax = (triangles[t] - origin.X) / TexelMeters, az = (triangles[t + 1] - origin.Y) / TexelMeters;
            float bx = (triangles[t + 2] - origin.X) / TexelMeters, bz = (triangles[t + 3] - origin.Y) / TexelMeters;
            float cx = (triangles[t + 4] - origin.X) / TexelMeters, cz = (triangles[t + 5] - origin.Y) / TexelMeters;
            int i0 = Math.Max(0, (int)MathF.Floor(MathF.Min(ax, MathF.Min(bx, cx)))), i1 = Math.Min(Texels - 1, (int)MathF.Floor(MathF.Max(ax, MathF.Max(bx, cx))));
            int j0 = Math.Max(0, (int)MathF.Floor(MathF.Min(az, MathF.Min(bz, cz)))), j1 = Math.Min(Texels - 1, (int)MathF.Floor(MathF.Max(az, MathF.Max(bz, cz))));
            if (i0 > i1 || j0 > j1) continue;
            float area = (bx - ax) * (cz - az) - (bz - az) * (cx - ax);
            if (MathF.Abs(area) < 1e-9f) continue;
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float px = i + 0.5f, pz = j + 0.5f;
                float w0 = ((bx - px) * (cz - pz) - (bz - pz) * (cx - px)) / area;
                float w1 = ((cx - px) * (az - pz) - (cz - pz) * (ax - px)) / area;
                if (w0 >= 0f && w1 >= 0f && w0 + w1 <= 1f) distance[j * Texels + i] = 0f;
            }
        }
        for (int j = 0; j < Texels; j++)
        for (int i = 0; i < Texels; i++)
        {
            int k = j * Texels + i;
            float d = distance[k];
            if (i > 0) d = MathF.Min(d, distance[k - 1] + 1f);
            if (j > 0)
            {
                d = MathF.Min(d, distance[k - Texels] + 1f);
                if (i > 0) d = MathF.Min(d, distance[k - Texels - 1] + diagonal);
                if (i < Texels - 1) d = MathF.Min(d, distance[k - Texels + 1] + diagonal);
            }
            distance[k] = d;
        }
        for (int j = Texels - 1; j >= 0; j--)
        for (int i = Texels - 1; i >= 0; i--)
        {
            int k = j * Texels + i;
            float d = distance[k];
            if (i < Texels - 1) d = MathF.Min(d, distance[k + 1] + 1f);
            if (j < Texels - 1)
            {
                d = MathF.Min(d, distance[k + Texels] + 1f);
                if (i < Texels - 1) d = MathF.Min(d, distance[k + Texels + 1] + diagonal);
                if (i > 0) d = MathF.Min(d, distance[k + Texels - 1] + diagonal);
            }
            distance[k] = d;
            // Un texel recouvert est au centre du bitume : le bord est à un demi-texel.
            float meters = d <= 0f ? 0f : MathF.Max(0f, d - 0.5f) * TexelMeters;
            bytes[k] = (byte)Math.Clamp((int)MathF.Round(meters / MaxMeters * 255f), 0, 255);
        }
    }
}
