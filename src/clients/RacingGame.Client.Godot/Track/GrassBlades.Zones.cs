using System.Diagnostics;
using System.Runtime.InteropServices;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Zones d'herbe (voir <see cref="GrassBlades"/>) publiées par l'hôte (<see cref="StageInfo.GrassZones"/>, <see cref="GrassZonesInfo"/>) : grille de points de
/// sol de chaque pavé couvert d'herbe, calculée une fois au chargement, en tâche de fond. Le client ne calcule rien : il pose les deux atlas publiés en
/// textures (RGBA32F et RG32F, une tuile par zone), sans copie de son côté, puis rend la donnée à l'hôte.
/// </summary>
internal sealed partial class GrassBlades
{
    /// <summary>Zone de la cellule : rang dans <see cref="_zoneList"/> (et tuile de l'atlas).</summary>
    private readonly Dictionary<Vector2I, int> _zones = [];
    private GrassZoneInfo[] _zoneList = [];
    private int[] _zoneMaterials = [];
    private int _columns = 1, _side = 1;
    private Vector2I _atlasSize;
    private ImageTexture? _groundAtlas, _edgesAtlas;
    private long _waitTicks;

    /// <summary>
    /// Attend les zones publiées au plus <paramref name="budgetMs"/> ms ; prêtes, pose les atlas et le motif. Rend vrai tant qu'elles ne sont pas prêtes :
    /// l'écran de chargement rend la main entre deux appels.
    /// </summary>
    public bool BuildSome(double budgetMs)
    {
        if (_finished) return false;
        Task<GrassZonesInfo>? task = _session.Info.Stage.GrassZones;
        GrassZonesInfo? zones = null;
        if (task is not null)
        {
            long start = Stopwatch.GetTimestamp();
            try
            {
                bool ready = task.Wait(budgetMs >= int.MaxValue ? Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(Math.Max(0.0, budgetMs)));
                _waitTicks += Stopwatch.GetTimestamp() - start;
                if (!ready) return true;
                zones = task.Result;
            }
            catch (AggregateException exception)
            {
                GD.PushError($"Herbe : zones de l'hôte en échec, aucun brin ({exception.GetBaseException().Message}).");
            }
        }
        else GD.PushWarning("Herbe : l'hôte ne publie pas de zones, aucun brin.");
        long posed = Stopwatch.GetTimestamp();
        Finish(zones);
        // Textures posées : l'hôte ne garde plus les atlas.
        _session.Info.Stage.GrassZones = null;
        if (zones is { Zones.Length: > 0 })
            GD.Print($"Herbe : {_zoneList.Length} zones, atlas {_atlasSize.X} x {_atlasSize.Y} (~{(long)_atlasSize.X * _atlasSize.Y * 24 / 1048576} Mo), "
                + $"motif de {PointsPerChunk} touffes en {_buckets.Length} paliers, attendues {_waitTicks * 1000.0 / Stopwatch.Frequency:F0} ms, "
                + $"posées en {(Stopwatch.GetTimestamp() - posed) * 1000.0 / Stopwatch.Frequency:F0} ms.");
        return false;
    }

    /// <summary>Pose les atlas publiés sur les matériaux de brins (dans l'ordre de <see cref="GrassZonesInfo.Materials"/>), puis le motif.</summary>
    private void Finish(GrassZonesInfo? zones)
    {
        _finished = true;
        if (zones is not { Zones.Length: > 0 }) return;
        _side = zones.Side;
        _columns = zones.Columns;
        _atlasSize = new Vector2I(zones.Columns * zones.Side, zones.Rows * zones.Side);
        int texels = _atlasSize.X * _atlasSize.Y;
        _groundAtlas = Atlas(zones.Ground.AsSpan(0, texels * 4), Image.Format.Rgbaf);
        _edgesAtlas = Atlas(zones.Edges.AsSpan(0, texels * 2), Image.Format.Rgf);
        _materials = new ShaderMaterial?[zones.Materials.Count];
        for (int index = 0; index < _materials.Length; index++)
        {
            if (!_byName.TryGetValue(zones.Materials[index], out ShaderMaterial? material)) continue;
            _materials[index] = material;
            material.SetShaderParameter("material_index", (float)index);
            material.SetShaderParameter("zone_cells", (float)(zones.Side - 1));
            material.SetShaderParameter("zone_ground", _groundAtlas);
            material.SetShaderParameter("zone_edges", _edgesAtlas);
        }
        _zoneList = zones.Zones;
        _zoneMaterials = zones.ZoneMaterials;
        for (int tile = 0; tile < _zoneList.Length; tile++) _zones[new Vector2I(_zoneList[tile].CellX, _zoneList[tile].CellZ)] = tile;
        _buckets = CreatePatches();
        Prefill();
    }

    /// <summary>
    /// Remplit au chargement la réserve de nœuds et de listes au maximum simultané : aucune création en course. Les zones montrées sont celles
    /// à moins de <see cref="RadiusMeters"/> + <see cref="ReleaseMarginMeters"/> de la caméra (<see cref="Release"/> garde celles de la marge) ; le maximum
    /// est compté sur la grille des zones publiées (sommes par rangée), caméra au centre et aux angles de chaque pavé, plus une marge de sûreté.
    /// <see cref="Create"/> reste le filet si une position le dépasse (<see cref="CreatedDuringPlay"/>).
    /// </summary>
    private void Prefill()
    {
        if (_zoneList.Length == 0) return;
        int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue, maxMaterials = 1;
        foreach (GrassZoneInfo zone in _zoneList)
        {
            minX = Math.Min(minX, zone.CellX); maxX = Math.Max(maxX, zone.CellX);
            minZ = Math.Min(minZ, zone.CellZ); maxZ = Math.Max(maxZ, zone.CellZ);
            maxMaterials = Math.Max(maxMaterials, zone.MaterialCount);
        }
        int width = maxX - minX + 1, height = maxZ - minZ + 1, stride = width + 1;
        // Sommes cumulées par rangée : zones et nœuds (un par matériau présent).
        int[] zoneSums = new int[height * stride], partSums = new int[height * stride];
        foreach ((Vector2I cell, int tile) in _zones)
        {
            GrassZoneInfo zone = _zoneList[tile];
            int present = 0;
            for (int m = zone.FirstMaterial; m < zone.FirstMaterial + zone.MaterialCount; m++)
                if (_materials[_zoneMaterials[m]] is not null) present++;
            int at = (cell.Y - minZ) * stride + (cell.X - minX) + 1;
            zoneSums[at] = 1;
            partSums[at] = present;
        }
        for (int row = 0; row < height; row++)
            for (int x = 1; x <= width; x++)
            {
                zoneSums[row * stride + x] += zoneSums[row * stride + x - 1];
                partSums[row * stride + x] += partSums[row * stride + x - 1];
            }
        float window = RadiusMeters + ReleaseMarginMeters;
        int reach = (int)MathF.Ceiling(window / ChunkMeters);
        int mostZones = 0, mostParts = 0;
        ReadOnlySpan<float> offsets = [0.02f, 0.5f, 0.98f];
        foreach (Vector2I cell in _zones.Keys)
        foreach (float fx in offsets)
        foreach (float fz in offsets)
        {
            float atX = (cell.X + fx) * ChunkMeters, atZ = (cell.Y + fz) * ChunkMeters;
            int zones = 0, parts = 0;
            for (int z = Math.Max(minZ, cell.Y - reach); z <= Math.Min(maxZ, cell.Y + reach); z++)
            {
                float dz = MathF.Max(0f, MathF.Max(z * ChunkMeters - atZ, atZ - (z + 1) * ChunkMeters));
                if (dz > window) continue;
                float span = MathF.Sqrt(window * window - dz * dz);
                int from = Math.Max(minX, (int)MathF.Floor((atX - span) / ChunkMeters)), to = Math.Min(maxX, (int)MathF.Floor((atX + span) / ChunkMeters));
                if (to < from) continue;
                int row = (z - minZ) * stride;
                zones += zoneSums[row + to - minX + 1] - zoneSums[row + from - minX];
                parts += partSums[row + to - minX + 1] - partSums[row + from - minX];
            }
            mostZones = Math.Max(mostZones, zones);
            mostParts = Math.Max(mostParts, parts);
        }
        // Marge de sûreté : arrondis de la distance et zones qui entrent avant d'autres sorties.
        mostZones += mostZones / 20 + 4;
        mostParts += mostParts / 20 + 4;
        _listCapacity = maxMaterials;
        _live.EnsureCapacity(mostZones);
        _leaving.EnsureCapacity(mostZones);
        _pool.EnsureCapacity(mostParts);
        _lists.EnsureCapacity(mostZones);
        for (int i = 0; i < mostParts; i++) _pool.Push(Create());
        for (int i = 0; i < mostZones; i++) _lists.Push(new List<Part>(_listCapacity));
        PrefilledParts = mostParts;
        PrefilledLists = mostZones;
        _prefilled = true;
        GD.Print($"Herbe : réserve de {mostParts} nœuds et {mostZones} listes (au plus {maxMaterials} matériaux par zone), aucune création en course.");
    }

    /// <summary>Texture de l'atlas ; l'image intermédiaire (copie native du moteur) est rendue dès l'envoi, sans attendre le ramasse-miettes.</summary>
    private ImageTexture Atlas(ReadOnlySpan<float> texels, Image.Format format)
    {
        using Image image = Image.CreateFromData(_atlasSize.X, _atlasSize.Y, false, format, MemoryMarshal.AsBytes(texels));
        return ImageTexture.CreateFromImage(image);
    }
}
