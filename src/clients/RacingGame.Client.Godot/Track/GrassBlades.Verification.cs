using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Accès de contrôle (comptage du travail des zones, pieds des touffes montrées).</summary>
internal sealed partial class GrassBlades
{
    private static long Count((int I0, int I1, int J0, int J1) r) => (long)Math.Max(0, r.I1 - r.I0 + 1) * Math.Max(0, r.J1 - r.J0 + 1);

    /// <summary>Paires point × triangle que <see cref="Sample"/> examine pour cette zone (herbe, puis revêtements), sondes des arêtes comprises, comptées sans les tester.</summary>
    private long Work(Vector2I cell)
    {
        if (!_cells.TryGetValue(cell, out List<int>? ids)) return 0;
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        long work = 3L * ids.Count * ids.Count;
        foreach (int id in ids)
        {
            Triangle t = _triangles[id];
            work += 4 * Count(Samples(t.A, t.B, t.C, x0, z0, Reach));
        }
        if (_coverCells.TryGetValue(cell, out List<int>? covers))
        {
            work += 3L * covers.Count * covers.Count;
            foreach (int id in covers)
            {
                Triangle t = _covers[id];
                work += 4 * Count(Samples(t.A, t.B, t.C, x0, z0, Reach));
            }
        }
        return work;
    }

    /// <summary>
    /// Pour le contrôle : compte le travail de chaque zone candidate du circuit (<see cref="Work"/>) et rend <c>paves</c>, <c>pire</c> (paires examinées par la
    /// zone la plus coûteuse, triangles d'herbe et de vibreur, arêtes comprises) et <c>x</c>, <c>z</c> (son centre, repère de ce nœud). Compte, pas chrono : déterministe.
    /// </summary>
    public global::Godot.Collections.Dictionary ChunkWorkForVerification()
    {
        long worst = -1;
        Vector2I at = default;
        foreach (Vector2I cell in _cells.Keys)
        {
            long work = Work(cell);
            if (work > worst) (worst, at) = (work, cell);
        }
        return new global::Godot.Collections.Dictionary
        {
            ["paves"] = _cells.Count, ["pire"] = Math.Max(0, worst),
            ["x"] = (at.X + 0.5f) * ChunkMeters, ["z"] = (at.Y + 0.5f) * ChunkMeters
        };
    }

    /// <summary>
    /// Pour le contrôle : pieds des touffes que le shader montre dans la zone qui contient le point (x, z), repère de ce nœud, toute densité confondue.
    /// Même critère que GrassBlades.gdshader : motif tourné de la variante, sol interpolé entre quatre points, dans l'herbe, à plus de
    /// <see cref="CoverMarginMeters"/> d'un vibreur, matériau du point le plus proche présent dans la zone.
    /// </summary>
    public Vector3[] TuftsForVerification(Vector2 at)
    {
        Vector2I cell = CellOf(at.X, at.Y);
        GrassPointView[] pattern = Pattern();
        if (pattern.Length == 0 || !Sample(cell, out int[] materials, out _, out _)) return [];
        GrassZoneVariant variant = ZoneVariant(cell);
        (float cos, float sin) = (variant.QuarterTurns & 3) switch { 0 => (1f, 0f), 1 => (0f, 1f), 2 => (-1f, 0f), _ => (0f, -1f) };
        float half = ChunkMeters * 0.5f, x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        List<Vector3> tufts = [];
        foreach (GrassPointView point in pattern)
        {
            float rx = point.OffsetXMeters - half, rz = point.OffsetZMeters - half;
            float x = half + cos * rx + sin * rz, z = half - sin * rx + cos * rz;
            float gx = Math.Clamp(x / ChunkMeters * ZoneCells, 0f, ZoneCells), gz = Math.Clamp(z / ChunkMeters * ZoneCells, 0f, ZoneCells);
            int i = Math.Min((int)gx, ZoneCells - 1), j = Math.Min((int)gz, ZoneCells - 1);
            float fx = gx - i, fz = gz - j;
            int k00 = j * ZoneSide + i, k10 = k00 + 1, k01 = k00 + ZoneSide, k11 = k01 + 1;
            float Lerp(float[] values, int channels, int channel) =>
                Mathf.Lerp(Mathf.Lerp(values[k00 * channels + channel], values[k10 * channels + channel], fx),
                    Mathf.Lerp(values[k01 * channels + channel], values[k11 * channels + channel], fx), fz);
            int nearest = fz < 0.5f ? (fx < 0.5f ? k00 : k10) : (fx < 0.5f ? k01 : k11);
            if (Lerp(_ground, 4, 3) < 0f || Lerp(_edges, 2, 0) > -CoverMarginMeters || !materials.Contains((int)_edges[nearest * 2 + 1])) continue;
            tufts.Add(new Vector3(x0 + x, Lerp(_ground, 4, 0), z0 + z));
        }
        return [.. tufts];
    }
}
