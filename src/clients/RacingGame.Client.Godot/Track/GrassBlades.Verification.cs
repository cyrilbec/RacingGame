using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>Accès de contrôle (comptage du travail des pavés, pieds des touffes).</summary>
internal sealed partial class GrassBlades
{
    private static long Count((int I0, int I1, int J0, int J1) r) => (long)Math.Max(0, r.I1 - r.I0 + 1) * Math.Max(0, r.J1 - r.J0 + 1);

    /// <summary>Paires point × triangle que <see cref="Place"/> examine pour ce pavé (herbe, puis revêtements), comptées sans les tester.</summary>
    private long Work(Vector2I cell)
    {
        if (!_cells.TryGetValue(cell, out List<int>? ids)) return 0;
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        long work = 0;
        foreach (int id in ids)
            if (!(MathF.Abs(Denominator(_triangles[id])) < 1e-6f)) work += Count(Range(_triangles[id], x0, z0, 0f, 0));
        if (_coverCells.TryGetValue(cell, out List<CoverSpan>? spans))
            foreach (CoverSpan span in spans)
                work += Count(span.Points);
        return work;
    }

    /// <summary>
    /// Pour le contrôle : compte le travail de chaque pavé d'herbe du circuit (<see cref="Work"/>) et rend <c>paves</c>, <c>pire</c> (paires point × triangle examinées par le
    /// pavé le plus coûteux, triangles d'herbe et de vibreur) et <c>x</c>, <c>z</c> (son centre, repère de ce nœud). Compte, pas chrono : déterministe.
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

    /// <summary>Pour le contrôle : pieds des touffes du pavé qui contient le point (x, z), dans le repère de ce nœud.</summary>
    public Vector3[] TuftsForVerification(Vector2 at)
    {
        Place(CellOf(at.X, at.Y));
        return [.. Enumerable.Range(0, PointsPerChunk).Where(k => _materialAt[k] >= 0).Select(k => _points[k])];
    }
}
