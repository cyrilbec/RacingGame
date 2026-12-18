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
    }

    /// <summary>Texture de l'atlas ; l'image intermédiaire (copie native du moteur) est rendue dès l'envoi, sans attendre le ramasse-miettes.</summary>
    private ImageTexture Atlas(ReadOnlySpan<float> texels, Image.Format format)
    {
        using Image image = Image.CreateFromData(_atlasSize.X, _atlasSize.Y, false, format, MemoryMarshal.AsBytes(texels));
        return ImageTexture.CreateFromImage(image);
    }
}
