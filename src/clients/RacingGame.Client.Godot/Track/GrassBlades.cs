using RacingGame.Client.Godot.Assembly;
using System.Diagnostics;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Brins d'herbe en 3D autour de la caméra, générés par le shader à partir de zones : une zone est un pavé de 6 m couvert d'herbe, décrit
/// une fois au chargement par une grille de points de sol (<see cref="BuildSome"/>, GrassBlades.Zones.cs), sa variante (<see cref="GrassInfo.ZoneVariants"/>)
/// et ses matériaux de brins. Aucune touffe n'est stockée ni placée par le processeur : chaque zone à moins de 80 m de la caméra est un nœud qui
/// dessine le motif commun des touffes (pavé (0, 0) de l'hôte, GrassBlades.Meshes.cs) ; GrassBlades.gdshader pose chaque touffe sur le sol de la zone,
/// la cache hors de l'herbe et sous un vibreur. Au-delà de 9 m les touffes s'éclaircissent jusqu'à 40 m puis encore jusqu'à 70 m (rang de la touffe,
/// préfixe du motif choisi par zone) ; seules les zones à moins de 5 m portent ombre.
/// </summary>
internal sealed partial class GrassBlades : Node3D
{
    /// <summary>Calque de rendu des brins : exclu des rétroviseurs et du champ de hauteur des projections.</summary>
    internal const uint RenderLayer = 1u << 11;

    internal const string ShaderPath = "res://Track/GrassBlades.gdshader";
    // Constantes de placement : celles de SessionInfo.StageScene.Grass (une seule copie, dans la description du cœur), posées par le
    // constructeur avant tout champ d'instance.
    private static GrassInfo _grass = null!;
    private static float ChunkMeters => _grass.ChunkMeters;
    private static float RadiusMeters => _grass.RadiusMeters;
    private static float ReleaseMarginMeters => _grass.MarginMeters;
    private static float ShadowMeters => _grass.ShadowMeters;
    private static int PointsPerSide => _grass.PointsPerSide;
    private static int PointsPerChunk => _grass.PointsPerSide * _grass.PointsPerSide;
    private static int BladesPerTuft => _grass.BladesPerTuft;
    private static float MinUpNormal => _grass.MinUpNormal;
    private static float CoverBelowMeters => _grass.CoverBelowMeters;
    private static float CoverAboveMeters => _grass.CoverAboveMeters;
    private static float CoverMarginMeters => _grass.CoverMarginMeters;
    /// <summary>Courbe de densité publiée (<see cref="GrassInfo.DensityByDistance"/>), de 0 à <see cref="RadiusMeters"/> ; interpolée linéairement.</summary>
    private static float[] _densityTable = [];

    private static float Density(float distance)
    {
        if (_densityTable.Length == 0) return 1f;
        float at = Mathf.Clamp(distance / RadiusMeters, 0f, 1f) * (_densityTable.Length - 1);
        int low = Math.Min((int)at, _densityTable.Length - 1), high = Math.Min(low + 1, _densityTable.Length - 1);
        return Mathf.Lerp(_densityTable[low], _densityTable[high], at - low);
    }

    private static GrassInfo Use(GrassInfo grass)
    {
        _densityTable = [.. grass.DensityByDistance];
        return _grass = grass;
    }

    /// <summary>Nœud d'une zone et d'un matériau : palier du motif montré (-1 : rien) et ombre.</summary>
    private sealed class Part
    {
        public required MeshInstance3D Node;
        public int Bucket = -1;
        public bool Shadow;
    }

    private readonly ShaderMaterial[] _materials;
    /// <summary>Zones montrées (dans le rayon autour de la caméra), un nœud par matériau présent.</summary>
    private readonly Dictionary<Vector2I, List<Part>> _live = [];
    private readonly Stack<Part> _pool = [];
    private readonly Stack<List<Part>> _lists = [];
    private static readonly StringName EyeParameter = "eye", DensityScaleParameter = "density_scale", ZoneTileParameter = "zone_tile",
        ZoneVariantParameter = "zone_variant";
    private readonly List<Vector2I> _leaving = [];
    private Vector2I[]? _queue;
    private int _next;
    private bool _finished;
    private long _buildTicks;
    private float _densityScale = -1f;
    private readonly ArrayMesh _tuft;
    private readonly bool _verge;
    private VergeField? _field;
    private readonly IGameSession _session;
    /// <summary>Ordre mélangé des points d'un pavé, publié par la description : rang de chaque touffe du motif.</summary>
    private readonly int[] _order = [.. _grass.PointOrder];

    /// <summary>Un matériau de brins (GrassBlades.gdshader) par matériau de sol, dans l'ordre des indices de <see cref="AddSurface"/>.</summary>
    internal GrassBlades(IGameSession session, IReadOnlyList<ShaderMaterial> materials, GrassInfo grass, int style = 0) : this(Use(grass), session, materials, style)
    {
    }

    private GrassBlades(GrassInfo grass, IGameSession session, IReadOnlyList<ShaderMaterial> materials, int style)
    {
        Name = "GrassBlades";
        _session = session;
        _verge = style >= 2;
        _tuft = _verge ? CreateCurvedTuft() : CreateTuft();
        _materials = [.. materials];
        for (int index = 0; index < _materials.Length; index++)
        {
            ShaderMaterial material = _materials[index];
            RacingGame.Client.Godot.Look.GrassVariation.Apply(material);
            material.SetShaderParameter("radius", RadiusMeters);
            material.SetShaderParameter("wind_on", RenderQualitySettings.Has(RenderFeature.WindGrass));
            material.SetShaderParameter("wake_on", RenderQualitySettings.Has(RenderFeature.WindWake));
            material.SetShaderParameter("density_table", _densityTable);
            material.SetShaderParameter("density_boost", (float)PresentationConstants.GrassDensityBoost);
            material.SetShaderParameter("zone_meters", ChunkMeters);
            material.SetShaderParameter("zone_cells", (float)ZoneCells);
            material.SetShaderParameter("material_index", (float)index);
            material.SetShaderParameter("cover_margin", CoverMarginMeters);
        }
    }

    /// <summary>Ajoute les triangles proches de l'horizontale d'une surface, exprimés dans le repère de ce nœud.</summary>
    internal void AddSurface(Mesh mesh, int surface, Transform3D toLocal, int material) =>
        Index(mesh, surface, toLocal, material);

    /// <summary>Ajoute un revêtement (vibreur) qui recouvre l'herbe : aucune touffe n'est posée juste dessous.</summary>
    internal void AddCover(Mesh mesh, int surface, Transform3D toLocal) => Index(mesh, surface, toLocal, -1);

    public override void _EnterTree()
    {
        if (_verge) _field ??= new VergeField();
    }

    public override void _ExitTree() => _field?.Release();

    /// <summary>Toutes les zones du circuit sont décrites et l'atlas est posé.</summary>
    public bool Complete => _finished;

    /// <summary>Part des zones décrites, de 0 à 1.</summary>
    public double Progress => _queue is null ? 0.0 : _queue.Length == 0 ? 1.0 : (double)_next / _queue.Length;

    /// <summary>
    /// Décrit des zones (points de sol, une fois pour toutes) pendant au plus <paramref name="budgetMs"/> ms, au moins une ; la dernière tranche pose
    /// l'atlas et le motif. Rend vrai tant qu'il en reste : l'écran de chargement rend la main entre deux appels.
    /// </summary>
    public bool BuildSome(double budgetMs)
    {
        if (_finished) return false;
        _queue ??= [.. _cells.Keys];
        long start = Stopwatch.GetTimestamp(), budget = (long)(Math.Min(budgetMs, 1e6) * 1e-3 * Stopwatch.Frequency);
        while (_next < _queue.Length)
        {
            Vector2I cell = _queue[_next++];
            if (Sample(cell, out int[] materials, out float low, out float high)) AddZone(cell, materials, low, high);
            if (Stopwatch.GetTimestamp() - start >= budget) break;
        }
        if (_next >= _queue.Length) Finish();
        _buildTicks += Stopwatch.GetTimestamp() - start;
        if (!_finished) return true;
        GD.Print($"Herbe : {_zones.Count} zones, atlas {_atlasSize.X} x {_atlasSize.Y} (~{(long)_atlasSize.X * _atlasSize.Y * 24 / 1048576} Mo), "
            + $"motif de {PointsPerChunk} touffes en {_buckets.Length} paliers, décrites en {_buildTicks * 1000.0 / Stopwatch.Frequency:F0} ms.");
        return false;
    }

    public override void _Process(double delta)
    {
        // Filet pour un chargeur qui n'a pas décrit les zones (outils de vérification) : une fois, jamais en course.
        if (!_finished) while (BuildSome(double.MaxValue)) { }
        if (GetViewport()?.GetCamera3D() is not { } camera) return;
        Vector3 eye = camera.GlobalPosition;
        float scale = RenderSettingsApply.Percent(HostRenderSetting.GrassDensity) / 100f;
        foreach (ShaderMaterial material in _materials)
        {
            material.SetShaderParameter(EyeParameter, eye);
            if (scale != _densityScale) material.SetShaderParameter(DensityScaleParameter, scale);
        }
        _densityScale = scale;
        _field?.Present(_session.Buffers);
        if (_buckets.Length == 0) return;
        Vector3 local = ToLocal(eye);
        Vector2 at = new(local.X, local.Z);
        Release(at);
        Show(at);
        Refresh(at);
    }

    /// <summary>Rend à la réserve les nœuds des zones qui sortent du rayon (marge comprise).</summary>
    private void Release(Vector2 at)
    {
        _leaving.Clear();
        foreach (Vector2I cell in _live.Keys)
            if (Distance(cell, at) > RadiusMeters + ReleaseMarginMeters) _leaving.Add(cell);
        foreach (Vector2I cell in _leaving)
        {
            List<Part> parts = _live[cell];
            foreach (Part part in parts)
            {
                part.Node.Visible = false;
                _pool.Push(part);
            }
            parts.Clear();
            _lists.Push(parts);
            _live.Remove(cell);
        }
    }

    /// <summary>Donne un nœud par matériau aux zones qui entrent dans le rayon : transformation, matériau et uniformes d'instance, aucun remplissage.</summary>
    private void Show(Vector2 at)
    {
        Vector2I centre = CellOf(at.X, at.Y);
        int reach = (int)MathF.Ceiling(RadiusMeters / ChunkMeters);
        for (int z = centre.Y - reach; z <= centre.Y + reach; z++)
        for (int x = centre.X - reach; x <= centre.X + reach; x++)
        {
            Vector2I cell = new(x, z);
            if (_live.ContainsKey(cell) || !_zones.TryGetValue(cell, out Zone zone) || Distance(cell, at) > RadiusMeters) continue;
            List<Part> parts = _lists.Count > 0 ? _lists.Pop() : [];
            foreach (int material in zone.Materials) parts.Add(Place(cell, zone, material));
            _live[cell] = parts;
        }
    }

    private void Refresh(Vector2 at)
    {
        foreach ((Vector2I cell, List<Part> parts) in _live)
        {
            float distance = Distance(cell, at);
            int bucket = Bucket(MathF.Min(1f, Density(distance) * (float)PresentationConstants.GrassDensityBoost * _densityScale));
            bool shadow = distance < ShadowMeters;
            foreach (Part part in parts)
            {
                if (part.Bucket != bucket)
                {
                    part.Bucket = bucket;
                    part.Node.Visible = bucket >= 0;
                    if (bucket >= 0) part.Node.Mesh = _buckets[bucket];
                }
                if (part.Shadow == shadow) continue;
                part.Shadow = shadow;
                part.Node.CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            }
        }
    }

    /// <summary>Nœud de la réserve (ou neuf) posé sur la zone : quart de tour du motif autour du centre, matériau, atlas et variante.</summary>
    private Part Place(Vector2I cell, Zone zone, int material)
    {
        Part part = _pool.Count > 0 ? _pool.Pop() : Create();
        GrassZoneVariant variant = ZoneVariant(cell);
        (float cos, float sin) = (variant.QuarterTurns & 3) switch { 0 => (1f, 0f), 1 => (0f, 1f), 2 => (-1f, 0f), _ => (0f, -1f) };
        Basis basis = new(new Vector3(cos, 0f, -sin), Vector3.Up, new Vector3(sin, 0f, cos));
        Vector3 middle = new(ChunkMeters * 0.5f, 0f, ChunkMeters * 0.5f);
        MeshInstance3D node = part.Node;
        node.Transform = new Transform3D(basis, new Vector3(cell.X * ChunkMeters, 0f, cell.Y * ChunkMeters) + middle - basis * middle);
        node.MaterialOverride = _materials[material];
        node.CustomAabb = new Aabb(new Vector3(-0.3f, zone.Low - 0.1f, -0.3f), new Vector3(ChunkMeters + 0.6f, zone.High - zone.Low + 0.5f, ChunkMeters + 0.6f));
        node.SetInstanceShaderParameter(ZoneTileParameter, new Vector4(zone.Tile % _columns * ZoneSide, zone.Tile / _columns * ZoneSide, cos, sin));
        node.SetInstanceShaderParameter(ZoneVariantParameter, new Vector4(MathF.Cos(variant.YawRad), MathF.Sin(variant.YawRad), variant.DrawOffset, 0f));
        part.Bucket = -1;
        node.Visible = false;
        return part;
    }

    private Part Create()
    {
        MeshInstance3D node = new() { Layers = RenderLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        AddChild(node);
        return new Part { Node = node };
    }

    /// <summary>Variante publiée de la zone (<see cref="GrassInfo.ZoneVariants"/>, modulo positif) ; table absente : motif tel quel.</summary>
    private static GrassZoneVariant ZoneVariant(Vector2I cell)
    {
        int side = SceneConstants.GrassZoneVariantSide;
        if (_grass.ZoneVariants.Count != side * side) return default;
        return _grass.ZoneVariants[(((cell.Y % side) + side) % side) * side + ((cell.X % side) + side) % side];
    }

    private static Vector2I CellOf(float x, float z) => new((int)MathF.Floor(x / ChunkMeters), (int)MathF.Floor(z / ChunkMeters));

    /// <summary>Distance horizontale d'un point au pavé (m), 0 à l'intérieur.</summary>
    private static float Distance(Vector2I cell, Vector2 at)
    {
        float dx = MathF.Max(0f, MathF.Max(cell.X * ChunkMeters - at.X, at.X - (cell.X + 1) * ChunkMeters));
        float dz = MathF.Max(0f, MathF.Max(cell.Y * ChunkMeters - at.Y, at.Y - (cell.Y + 1) * ChunkMeters));
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}
