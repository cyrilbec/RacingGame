using System.Numerics;
using RacingGame.Frontend.Scene;

namespace RacingGame.Host;

// Commandes hors image du plan 79 (contrat-champs.md).
public sealed partial class GameHost
{
    public SoftPartsView SettleSoftParts(Vector3 force, float seconds) =>
        DriverPublisher.Settle(force, seconds, _coordinates, _userSettings?.ViewMotionPercent ?? 100f);

    /// <summary>
    /// Mesure le pneu d'une roue sur les sommets bruts envoyés par le client et la donne à la déformation ; pneu non mesurable : géométrie
    /// remise à zéro, la roue reste au repos. La mesure est rendue même si le véhicule ne déclare pas de déformation.
    /// </summary>
    public void SetTirePoints(int wheel, ReadOnlySpan<Vector3> pointsAfd, out TireGeometryView geometry)
    {
        if ((uint)wheel > 3u) throw new ArgumentOutOfRangeException(nameof(wheel));
        geometry = HostTireGeometry.TryMeasure(pointsAfd, out float outer, out float rim, out float half)
            ? new TireGeometryView { OuterRadiusMeters = outer, RimRadiusMeters = rim, HalfWidthMeters = half, Measured = 1 }
            : default;
        _tires?.SetGeometry(wheel, geometry.OuterRadiusMeters, geometry.RimRadiusMeters, geometry.HalfWidthMeters);
    }

    /// <summary>
    /// Points d'un pavé d'herbe, indice <c>j * côté + i</c>, tirage stable attaché à la grille ; rend leur nombre (0 sans description de
    /// spéciale). L'échelle suit le style d'herbe de la spéciale. Aucune allocation.
    /// </summary>
    /// <summary>Apparences des genres de particules (plan 81) ; 0 tant que le catalogue n'est pas branché (prompt 03).</summary>
    public int ParticleLooks(Span<ParticleLookView> looks)
    {
        int count = Math.Min(looks.Length, ParticleKinds.Count);
        global::RacingGame.Host.ParticleLooks.All[..count].CopyTo(looks);
        return count;
    }

    public int GrassChunk(int cellX, int cellZ, Span<GrassPointView> points)
    {
        if (_info?.StageScene is not { } scene) return 0;
        int side = scene.Grass.PointsPerSide;
        if (points.Length < side * side) throw new ArgumentException($"pavé d'herbe : {side * side} points, capacité {points.Length}.", nameof(points));
        float spacing = scene.Grass.ChunkMeters / side;
        // Style 2 : touffes de tailles très variées (petites nombreuses, quelques grandes).
        bool varied = scene.Look.Ground?.Style == GroundStyle.Varied;
        for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                int x = unchecked(cellX * side + i), z = unchecked(cellZ * side + j);
                float size = ScatterHash.Unit(x, z, 3);
                points[j * side + i] = new GrassPointView
                {
                    OffsetXMeters = (i + ScatterHash.Unit(x, z, 0)) * spacing,
                    OffsetZMeters = (j + ScatterHash.Unit(x, z, 1)) * spacing,
                    YawRad = ScatterHash.Unit(x, z, 2) * MathF.Tau,
                    Scale = varied ? 0.5f + 1.05f * MathF.Pow(size, 1.7f) : 0.8f + 0.45f * size,
                    Draw = ScatterHash.Unit(x, z, 4),
                };
            }
        return side * side;
    }
}
