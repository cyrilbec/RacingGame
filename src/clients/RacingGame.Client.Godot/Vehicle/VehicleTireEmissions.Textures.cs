using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Textures procédurales des particules.</summary>
internal sealed partial class VehicleTireEmissions
{
    internal static ImageTexture CreatePuffTexture()
    {
        const int size = 128;
        using Image image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        using FastNoiseLite noise = new() { Seed = 1847, Frequency = 0.038f };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 uv = new Vector2(x, y) * (2f / (size - 1)) - Vector2.One;
                float radius = uv.Length();
                float swirls = noise.GetNoise2D(x, y);
                float detail = noise.GetNoise2D(x * 2.8f + 41f, y * 2.8f);
                float silhouette = 1f - Mathf.SmoothStep(0.22f, 0.89f, radius - swirls * 0.44f);
                float edges = 1f - Mathf.SmoothStep(0.78f, 1f, radius);
                float density = Mathf.Clamp(0.67f + swirls * 0.62f + detail * 0.23f, 0f, 1f);
                float tone = 0.90f + swirls * 0.12f;
                image.SetPixel(x, y, new Color(tone, tone, tone, silhouette * edges * density));
            }
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Clump of grains for the sheets: blurred dots in an elliptic envelope, denser at the centre.</summary>
    private static ImageTexture CreateSpeckleTexture()
    {
        const int size = 128;
        float[] density = new float[size * size];
        Random random = new(77);
        for (int n = 0; n < 2600; n++)
        {
            double u1 = 1.0 - random.NextDouble(), u2 = random.NextDouble(), r = Math.Sqrt(-2.0 * Math.Log(u1));
            float ux = (float)(r * Math.Cos(2.0 * Math.PI * u2)) * 0.33f, uy = (float)(r * Math.Sin(2.0 * Math.PI * u2)) * 0.36f;
            if (MathF.Abs(ux) > 0.95f || MathF.Abs(uy) > 0.95f) continue;
            int cx = (int)((ux * 0.5f + 0.5f) * (size - 1)), cy = (int)((uy * 0.5f + 0.5f) * (size - 1));
            float a = 0.25f + (float)random.NextDouble() * 0.45f;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = Math.Clamp(cx + dx, 0, size - 1), y = Math.Clamp(cy + dy, 0, size - 1);
                density[y * size + x] += a * (dx == 0 && dy == 0 ? 1f : 0.35f);
            }
        }
        using Image image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 uv = new Vector2(x, y) * (2f / (size - 1)) - Vector2.One;
            float envelope = 1f - Mathf.SmoothStep(0.55f, 1f, uv.Length());
            float v = Math.Clamp(density[y * size + x], 0f, 1f) * envelope;
            image.SetPixel(x, y, new Color(1f, 1f, 1f, v * 0.8f + 0.12f * envelope * envelope));
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
