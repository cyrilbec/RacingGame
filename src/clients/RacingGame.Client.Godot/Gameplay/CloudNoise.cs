using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Bruits 3D périodiques des nuages, générés une fois au chargement et lus par SkyShader.gdshader : la forme (Perlin-Worley, masses en
/// boules) et le détail (Worley, érosion des bords). Chaque texture est égalisée (valeurs uniformes sur 0..1), si bien que la part du volume
/// au-dessus d'un seuil est connue.
/// </summary>
internal static class CloudNoise
{
    internal const string ShapeParameter = "rg_cloud_shape";
    internal const string DetailParameter = "rg_cloud_detail";

    private const int ShapeSize = 96;
    private const int DetailSize = 32;

    internal static ImageTexture3D CreateShape()
    {
        Worley low = new(4, 11), mid = new(8, 23), high = new(16, 37);
        Perlin perlinLow = new(4, 41), perlinMid = new(8, 53), perlinHigh = new(16, 67);
        return Create(ShapeSize, (x, y, z) =>
        {
            float worley = 0.625f * low.Sample(x, y, z) + 0.25f * mid.Sample(x, y, z) + 0.125f * high.Sample(x, y, z);
            float perlin = 0.5f + 0.6f * (perlinLow.Sample(x, y, z) + 0.5f * perlinMid.Sample(x, y, z) + 0.25f * perlinHigh.Sample(x, y, z));
            // Perlin-Worley : les cellules de Worley gonflent le bruit de Perlin en boules.
            return worley + Mathf.Clamp(perlin, 0f, 1f) * (1f - worley);
        });
    }

    internal static ImageTexture3D CreateDetail()
    {
        Worley low = new(3, 71), mid = new(6, 83), high = new(12, 97);
        return Create(DetailSize, (x, y, z) => 0.625f * low.Sample(x, y, z) + 0.25f * mid.Sample(x, y, z) + 0.125f * high.Sample(x, y, z));
    }

    /// <summary><paramref name="value"/> reçoit des coordonnées dans [0, 1[ (une période).</summary>
    private static ImageTexture3D Create(int size, Func<float, float, float, float> value)
    {
        float[] values = new float[size * size * size];
        Parallel.For(0, size, z =>
        {
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    values[(z * size + y) * size + x] = value((float)x / size, (float)y / size, (float)z / size);
        });
        float minimum = values.Min(), range = Mathf.Max(values.Max() - minimum, 1e-6f);
        const int Levels = 1024;
        int[] histogram = new int[Levels];
        int[] level = new int[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            level[i] = Math.Min((int)((values[i] - minimum) / range * Levels), Levels - 1);
            histogram[level[i]]++;
        }
        byte[] equalized = new byte[Levels];
        long below = 0;
        for (int i = 0; i < Levels; i++)
        {
            equalized[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * (below + histogram[i] * 0.5f) / values.Length), 0, 255);
            below += histogram[i];
        }
        global::Godot.Collections.Array<Image> slices = [];
        for (int z = 0; z < size; z++)
        {
            byte[] pixels = new byte[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = equalized[level[z * size * size + i]];
            slices.Add(Image.CreateFromData(size, size, false, Image.Format.R8, pixels));
        }
        ImageTexture3D texture = new();
        texture.Create(Image.Format.R8, size, size, size, false, slices);
        return texture;
    }

    private static uint Hash(int x, int y, int z, int seed)
    {
        uint h = (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)z * 0xcb1ab31fu ^ (uint)seed * 0x9e3779b9u;
        h = (h ^ (h >> 15)) * 0x2c1b3c6du;
        h = (h ^ (h >> 12)) * 0x297a2d39u;
        return h ^ (h >> 15);
    }

    private static int Wrap(int value, int period) => value < 0 ? value + period : value >= period ? value - period : value;

    /// <summary>Worley inversé (1 au point caractéristique, 0 à une cellule de distance), périodique.</summary>
    private sealed class Worley
    {
        private readonly int _cells;
        private readonly System.Numerics.Vector3[] _points;

        internal Worley(int cells, int seed)
        {
            _cells = cells;
            _points = new System.Numerics.Vector3[cells * cells * cells];
            for (int z = 0; z < cells; z++)
                for (int y = 0; y < cells; y++)
                    for (int x = 0; x < cells; x++)
                    {
                        uint h = Hash(x, y, z, seed);
                        _points[(z * cells + y) * cells + x] = new((h & 1023) / 1024f, ((h >> 10) & 1023) / 1024f, ((h >> 20) & 1023) / 1024f);
                    }
        }

        internal float Sample(float x, float y, float z)
        {
            System.Numerics.Vector3 p = new System.Numerics.Vector3(x, y, z) * _cells;
            int cx = (int)p.X, cy = (int)p.Y, cz = (int)p.Z;
            float nearest = 1f;
            for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        System.Numerics.Vector3 point = _points[(Wrap(cz + dz, _cells) * _cells + Wrap(cy + dy, _cells)) * _cells + Wrap(cx + dx, _cells)]
                            + new System.Numerics.Vector3(cx + dx, cy + dy, cz + dz);
                        nearest = Math.Min(nearest, System.Numerics.Vector3.DistanceSquared(point, p));
                    }
            return 1f - MathF.Sqrt(nearest);
        }
    }

    /// <summary>Bruit de gradient périodique, à peu près dans [-1, 1].</summary>
    private sealed class Perlin(int cells, int seed)
    {
        internal float Sample(float x, float y, float z)
        {
            float px = x * cells, py = y * cells, pz = z * cells;
            int ix = (int)px, iy = (int)py, iz = (int)pz;
            float fx = px - ix, fy = py - iy, fz = pz - iz;
            float u = Fade(fx), v = Fade(fy), w = Fade(fz);
            float Corner(int dx, int dy, int dz)
            {
                uint h = Hash(Wrap(ix + dx, cells), Wrap(iy + dy, cells), Wrap(iz + dz, cells), seed) % 12;
                float a = fx - dx, b = fy - dy, c = fz - dz;
                (float first, float second) = h < 4 ? (a, b) : h < 8 ? (a, c) : (b, c);
                return ((h & 1) == 0 ? first : -first) + ((h & 2) == 0 ? second : -second);
            }
            return Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(Corner(0, 0, 0), Corner(1, 0, 0), u), Mathf.Lerp(Corner(0, 1, 0), Corner(1, 1, 0), u), v),
                Mathf.Lerp(Mathf.Lerp(Corner(0, 0, 1), Corner(1, 0, 1), u), Mathf.Lerp(Corner(0, 1, 1), Corner(1, 1, 1), u), v), w);
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}
