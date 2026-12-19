using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Accès de contrôle (pieds des touffes montrées).</summary>
internal sealed partial class GrassBlades
{
    /// <summary>
    /// Pour le contrôle : pieds des touffes que le shader montre dans la zone qui contient le point (x, z), repère de ce nœud, toute densité confondue.
    /// Même critère que GrassBlades.gdshader : motif tourné de la variante, sol interpolé entre quatre points, dans l'herbe, à plus de
    /// <see cref="CoverMarginMeters"/> d'un vibreur, matériau du point le plus proche présent dans la zone. Relit les atlas posés (lecture du processeur
    /// graphique, contrôle seulement).
    /// </summary>
    public Vector3[] TuftsForVerification(Vector2 at)
    {
        Vector2I cell = CellOf(at.X, at.Y);
        GrassPointView[] pattern = Pattern();
        if (pattern.Length == 0 || !_zones.TryGetValue(cell, out int tile) || _groundAtlas?.GetImage() is not { } ground
            || _edgesAtlas?.GetImage() is not { } edges) return [];
        GrassZoneInfo zone = _zoneList[tile];
        HashSet<int> materials = [.. _zoneMaterials.AsSpan(zone.FirstMaterial, zone.MaterialCount).ToArray()];
        int cells = _side - 1, tx = tile % _columns * _side, ty = tile / _columns * _side;
        GrassZoneVariant variant = ZoneVariant(cell);
        (float cos, float sin) = (variant.QuarterTurns & 3) switch { 0 => (1f, 0f), 1 => (0f, 1f), 2 => (-1f, 0f), _ => (0f, -1f) };
        float half = ChunkMeters * 0.5f, x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        List<Vector3> tufts = [];
        foreach (GrassPointView point in pattern)
        {
            float rx = point.OffsetXMeters - half, rz = point.OffsetZMeters - half;
            float x = half + cos * rx + sin * rz, z = half - sin * rx + cos * rz;
            float gx = Math.Clamp(x / ChunkMeters * cells, 0f, cells), gz = Math.Clamp(z / ChunkMeters * cells, 0f, cells);
            int i = Math.Min((int)gx, cells - 1), j = Math.Min((int)gz, cells - 1);
            float fx = gx - i, fz = gz - j;
            Color g00 = ground.GetPixel(tx + i, ty + j), g10 = ground.GetPixel(tx + i + 1, ty + j);
            Color g01 = ground.GetPixel(tx + i, ty + j + 1), g11 = ground.GetPixel(tx + i + 1, ty + j + 1);
            Color e00 = edges.GetPixel(tx + i, ty + j), e10 = edges.GetPixel(tx + i + 1, ty + j);
            Color e01 = edges.GetPixel(tx + i, ty + j + 1), e11 = edges.GetPixel(tx + i + 1, ty + j + 1);
            Color Lerp(Color c00, Color c10, Color c01, Color c11) => c00.Lerp(c10, fx).Lerp(c01.Lerp(c11, fx), fz);
            Color soil = Lerp(g00, g10, g01, g11), kerb = Lerp(e00, e10, e01, e11);
            Color nearest = fz < 0.5f ? (fx < 0.5f ? e00 : e10) : (fx < 0.5f ? e01 : e11);
            if (soil.A < 0f || kerb.R > -CoverMarginMeters || !materials.Contains((int)nearest.G)) continue;
            tufts.Add(new Vector3(x0 + x, soil.R, z0 + z));
        }
        return [.. tufts];
    }

    /// <summary>
    /// Pour le contrôle : parcourt les zones publiées comme le ferait la caméra (centre d'une zone sur <paramref name="stride"/>, pas de 4 m entre deux
    /// zones voisines, saut sinon) avec <see cref="Release"/>, <see cref="Show"/> et <see cref="Refresh"/>. Rend [nœuds et listes créés depuis le chargement, nœuds de la réserve au
    /// chargement, listes de la réserve, plus grand nombre de nœuds montrés, étapes].
    /// </summary>
    public int[] WalkForVerification(int stride)
    {
        if (_densityScale < 0f) _densityScale = 1f;
        int most = 0, steps = 0;
        Vector2 previous = new(float.MaxValue, float.MaxValue);
        void At(Vector2 at)
        {
            Release(at);
            Show(at);
            Refresh(at);
            int parts = 0;
            foreach (List<Part> list in _live.Values) parts += list.Count;
            most = Math.Max(most, parts);
            steps++;
        }
        for (int index = 0; index < _zoneList.Length; index += Math.Max(1, stride))
        {
            GrassZoneInfo zone = _zoneList[index];
            Vector2 target = new((zone.CellX + 0.5f) * ChunkMeters, (zone.CellZ + 0.5f) * ChunkMeters);
            if (previous.X != float.MaxValue && previous.DistanceTo(target) <= 30f)
                for (float t = 4f; t < previous.DistanceTo(target); t += 4f) At(previous.MoveToward(target, t));
            At(target);
            previous = target;
        }
        return [CreatedDuringPlay, PrefilledParts, PrefilledLists, most, steps];
    }
}
