using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace CarWorkshop;

public enum TerrainKind { Kerb, Bumps, Pad }

/// <summary>Terrain sec et sans fin des mesures hors ligne.</summary>
public sealed class Terrain : ITrackQuery, ITrackKerbTeeth
{
    private const float KerbWidth = 1, KerbLength = 20_000;
    /// <summary>Pas et hauteur des dents des circuits du jeu.</summary>
    private const float ToothM = .3f, ToothHeightM = .006f;
    /// <summary>Densité du relief à 0,1 cycle/m, en 1e-6 m³ (ISO 8608 : 16 = route de classe A, 64 = classe B).</summary>
    private const float Roughness = 48;
    /// <summary>Milieu du vibreur : sous les roues droites d'une voiture qui va droit.</summary>
    private const float KerbY = -.85f;

    private readonly TerrainKind _kind;
    private readonly Vector4[] _waves = [];

    public Terrain(TerrainKind kind)
    {
        _kind = kind;
        if (kind == TerrainKind.Bumps) _waves = Waves(Roughness);
        // Le champ de dents veut un point par mètre au plus.
        if (kind == TerrainKind.Kerb)
            KerbTeeth = new([new KerbStripDefinition("essai", KerbWidth / 2, ToothM, ToothHeightM, 0, [.. Enumerable.Range(0, (int)KerbLength).Select(x => new float[] { x, KerbY })])]);
    }

    public KerbTeethField? KerbTeeth { get; }
    public VehicleSpawn Spawn(in VehicleSpecs specs) => new(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity, 1);

    public bool TryQuery(in Vector3 p, out TrackSurfaceSample sample)
    {
        sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt };
        if (_waves.Length > 0)
        {
            float slopeX = 0, slopeY = 0;
            foreach (Vector4 w in _waves)
            {
                (float sin, float cos) = MathF.SinCos(w.X * p.X + w.Y * p.Y + w.Z);
                sample.HeightMeters += w.W * sin;
                (slopeX, slopeY) = (slopeX + w.W * w.X * cos, slopeY + w.W * w.Y * cos);
            }
            sample.Normal = Vector3.Normalize(new Vector3(-slopeX, -slopeY, 1));
        }
        if (_kind == TerrainKind.Kerb && MathF.Abs(p.Y - KerbY) < KerbWidth / 2) (sample.Surface, sample.MaterialId) = (SurfaceType.Curb, SurfaceMaterialId.Curb);
        return true;
    }

    /// <summary>
    /// Relief de route tiré une fois pour toutes : ondes planes de 0,6 à 40 m, de toutes directions, dont la densité suit l'ISO 8608 (en 1/n²).
    /// </summary>
    private static Vector4[] Waves(float level)
    {
        const int Count = 28;
        Random random = new(8608);
        double low = 1 / 40d, ratio = Math.Pow(40 / .6, 1d / Count);
        Vector4[] waves = new Vector4[Count];
        for (int i = 0; i < Count; i++)
        {
            double from = low * Math.Pow(ratio, i), band = from * (ratio - 1), n = from + band / 2;
            double amplitude = Math.Sqrt(2 * level * 1e-6 * Math.Pow(n / .1, -2) * band), angle = (random.NextDouble() - .5) * Math.PI, k = 2 * Math.PI * n;
            waves[i] = new Vector4((float)(k * Math.Cos(angle)), (float)(k * Math.Sin(angle)), (float)(random.NextDouble() * 2 * Math.PI), (float)amplitude);
        }
        return waves;
    }
}
