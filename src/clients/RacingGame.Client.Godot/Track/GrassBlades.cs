using RacingGame.Client.Godot.Assembly;
using System.Diagnostics;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Brins d'herbe en 3D autour de la caméra : touffes posées sur les triangles des matériaux d'herbe du circuit, par
/// pavés de 6 m. Tous les pavés du circuit sont construits au chargement (<see cref="BuildSome"/>, derrière l'écran de chargement) ;
/// en course, rien n'est plus créé ni rempli : les pavés à moins de 80 m de la caméra sont montrés, les autres cachés, et seuls
/// <c>VisibleInstanceCount</c> et <c>CastShadow</c> changent. La disposition ne dépend que de la position.
/// Au-delà de 9 m les touffes s'éclaircissent jusqu'à 40 m puis encore jusqu'à 70 m (instances triées par rang, voir GrassBlades.gdshader) ; seuls les pavés
/// à moins de 5 m portent ombre. Aucune touffe sous un vibreur (<see cref="AddCover"/>), que ses brins perceraient.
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
    private static int Stride => _grass.Step;
    private static int BladesPerTuft => _grass.BladesPerTuft;
    private static float SpacingMeters => ChunkMeters / PointsPerSide;
    private static float MinUpNormal => _grass.MinUpNormal;
    private static float CoverBelowMeters => _grass.CoverBelowMeters;
    private static float CoverAboveMeters => _grass.CoverAboveMeters;
    private static float CoverMarginMeters => _grass.CoverMarginMeters;
    private static Vector2[] _coverProbes = [];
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
        _coverProbes = [.. grass.CoverProbes.Select(p => new Vector2(p.X, p.Y))];
        return _grass = grass;
    }

    private readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, Vector2 UvA, Vector2 UvB, Vector2 UvC, int Material);

    private readonly record struct CoverSpan(int TriangleId, float Denominator, (int I0, int I1, int J0, int J1) Points);

    private sealed class Slot
    {
        public required MultiMeshInstance3D Node;
        /// <summary>Rang de chaque instance, croissant : la densité en montre un préfixe.</summary>
        public required float[] Ranks;
        public int Count;
        public int Shown;
        public bool Shadow;
    }

    private readonly ShaderMaterial[] _materials;
    private readonly List<Triangle> _triangles = [];
    private readonly Dictionary<Vector2I, List<int>> _cells = [];
    private readonly List<Triangle> _covers = [];
    private readonly Dictionary<Vector2I, List<CoverSpan>> _coverCells = [];
    /// <summary>Tous les pavés construits au chargement ; un pavé sans touffe n'y figure pas.</summary>
    private readonly Dictionary<Vector2I, List<Slot>> _built = [];
    /// <summary>Pavés montrés (dans le rayon autour de la caméra) : mêmes listes que <see cref="_built"/>.</summary>
    private readonly Dictionary<Vector2I, List<Slot>> _live = [];
    private static readonly StringName EyeParameter = "eye";
    private readonly List<Vector2I> _leaving = [];
    private Vector2I[]? _queue;
    private int _next;
    private int _tufts;
    private long _buildTicks;
    private readonly ArrayMesh _tuft;
    private readonly bool _verge;
    private VergeField? _field;
    private readonly IGameSession _session;
    /// <summary>Ordre mélangé des points d'un pavé, publié par la description.</summary>
    private readonly int[] _order = [.. _grass.PointOrder];
    /// <summary>Tirages du dernier pavé demandé à l'hôte (<see cref="IGameSession.GrassChunk"/>).</summary>
    private readonly GrassPointView[] _draws = new GrassPointView[PointsPerChunk];
    private readonly Vector3[] _points = new Vector3[PointsPerChunk];
    private readonly Vector2[] _uvs = new Vector2[PointsPerChunk];
    private readonly int[] _materialAt = new int[PointsPerChunk];
    private readonly float[] _buffer = new float[PointsPerChunk * Stride];
    private readonly float[] _ranks = new float[PointsPerChunk];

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
        foreach (ShaderMaterial material in _materials)
        {
            RacingGame.Client.Godot.Look.GrassVariation.Apply(material);
            material.SetShaderParameter("radius", RadiusMeters);
            material.SetShaderParameter("wind_on", RenderQualitySettings.Has(RenderFeature.WindGrass));
            material.SetShaderParameter("wake_on", RenderQualitySettings.Has(RenderFeature.WindWake));
            material.SetShaderParameter("density_table", _densityTable);
            material.SetShaderParameter("density_boost", (float)PresentationConstants.GrassDensityBoost);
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

    private void Index(Mesh mesh, int surface, Transform3D toLocal, int material)
    {
        global::Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Variant uvArray = arrays[(int)Mesh.ArrayType.TexUV], indexArray = arrays[(int)Mesh.ArrayType.Index];
        Vector2[] uvs = uvArray.VariantType == Variant.Type.Nil ? [] : uvArray.AsVector2Array();
        int[] indices = indexArray.VariantType == Variant.Type.Nil ? [] : indexArray.AsInt32Array();
        int corners = indices.Length > 0 ? indices.Length : vertices.Length;
        for (int t = 0; t + 2 < corners; t += 3)
        {
            int ia = indices.Length > 0 ? indices[t] : t, ib = indices.Length > 0 ? indices[t + 1] : t + 1,
                ic = indices.Length > 0 ? indices[t + 2] : t + 2;
            Vector3 a = toLocal * vertices[ia], b = toLocal * vertices[ib], c = toLocal * vertices[ic];
            Vector3 normal = (b - a).Cross(c - a);
            float length = normal.Length();
            if (length < 1e-6f || MathF.Abs(normal.Y) < MinUpNormal * length) continue;
            bool mapped = uvs.Length == vertices.Length;
            Triangle triangle = new(a, b, c, mapped ? uvs[ia] : Vector2.Zero, mapped ? uvs[ib] : Vector2.Zero,
                mapped ? uvs[ic] : Vector2.Zero, material);
            Vector2I low = CellOf(MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Min(a.Z, MathF.Min(b.Z, c.Z)));
            Vector2I high = CellOf(MathF.Max(a.X, MathF.Max(b.X, c.X)), MathF.Max(a.Z, MathF.Max(b.Z, c.Z)));
            if (material < 0)
            {
                IndexCover(triangle, low, high);
                continue;
            }

            int id = _triangles.Count;
            _triangles.Add(triangle);
            for (int z = low.Y; z <= high.Y; z++)
            for (int x = low.X; x <= high.X; x++)
            {
                Vector2I cell = new(x, z);
                if (!_cells.TryGetValue(cell, out List<int>? list)) _cells[cell] = list = [];
                list.Add(id);
            }
        }
    }

    private void IndexCover(Triangle triangle, Vector2I low, Vector2I high)
    {
        float denominator = Denominator(triangle);
        if (MathF.Abs(denominator) < 1e-6f) return;
        int id = _covers.Count;
        _covers.Add(triangle);

        // Le pavé voisin peut être recouvert. Le rang de marge conserve les mêmes candidats malgré les arrondis.
        for (int z = low.Y - 1; z <= high.Y + 1; z++)
        for (int x = low.X - 1; x <= high.X + 1; x++)
        {
            var points = Range(triangle, x * ChunkMeters, z * ChunkMeters, CoverMarginMeters, 1);
            if (points.I0 > points.I1 || points.J0 > points.J1) continue;
            Vector2I cell = new(x, z);
            if (!_coverCells.TryGetValue(cell, out List<CoverSpan>? list)) _coverCells[cell] = list = [];
            list.Add(new CoverSpan(id, denominator, points));
        }
    }

    /// <summary>Tous les pavés du circuit sont construits.</summary>
    public bool Complete => _queue is not null && _next >= _queue.Length;

    /// <summary>Part des pavés construits, de 0 à 1.</summary>
    public double Progress => _queue is null ? 0.0 : _queue.Length == 0 ? 1.0 : (double)_next / _queue.Length;

    /// <summary>
    /// Construit des pavés (créés cachés, remplis une fois pour toutes) pendant au plus <paramref name="budgetMs"/> ms, au moins un.
    /// Rend vrai tant qu'il en reste : l'écran de chargement rend la main entre deux appels.
    /// </summary>
    public bool BuildSome(double budgetMs)
    {
        if (Complete) return false;
        _queue ??= [.. _cells.Keys];
        long start = Stopwatch.GetTimestamp(), budget = (long)(Math.Min(budgetMs, 1e6) * 1e-3 * Stopwatch.Frequency);
        do
        {
            if (_next >= _queue.Length) break;
            Vector2I cell = _queue[_next++];
            List<Slot> slots = Fill(cell);
            if (slots.Count > 0) _built[cell] = slots;
        }
        while (Stopwatch.GetTimestamp() - start < budget);
        _buildTicks += Stopwatch.GetTimestamp() - start;
        if (!Complete) return true;
        GD.Print($"Herbe : {_built.Count} pavés, {_tufts} touffes, ~{_tufts * Stride * sizeof(float) / 1048576} Mo, construits en {_buildTicks * 1000.0 / Stopwatch.Frequency:F0} ms.");
        return false;
    }

    public override void _Process(double delta)
    {
        // Filet pour un chargeur qui n'a pas construit les pavés (outils de vérification) : une fois, jamais en course.
        if (!Complete) while (BuildSome(double.MaxValue)) { }
        if (GetViewport()?.GetCamera3D() is not { } camera) return;
        Vector3 eye = camera.GlobalPosition;
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter(EyeParameter, eye);
        _field?.Present(_session.Buffers);
        Vector3 local = ToLocal(eye);
        Vector2 at = new(local.X, local.Z);
        Release(at);
        Show(at);
        Refresh(at);
    }

    /// <summary>Cache les pavés qui sortent du rayon (marge comprise).</summary>
    private void Release(Vector2 at)
    {
        _leaving.Clear();
        foreach (Vector2I cell in _live.Keys)
            if (Distance(cell, at) > RadiusMeters + ReleaseMarginMeters) _leaving.Add(cell);
        foreach (Vector2I cell in _leaving)
        {
            List<Slot> slots = _live[cell];
            for (int i = 0; i < slots.Count; i++) slots[i].Node.Visible = false;
            _live.Remove(cell);
        }
    }

    /// <summary>Montre les pavés construits qui entrent dans le rayon : aucune création ni remplissage.</summary>
    private void Show(Vector2 at)
    {
        Vector2I centre = CellOf(at.X, at.Y);
        int reach = (int)MathF.Ceiling(RadiusMeters / ChunkMeters);
        for (int z = centre.Y - reach; z <= centre.Y + reach; z++)
        for (int x = centre.X - reach; x <= centre.X + reach; x++)
        {
            Vector2I cell = new(x, z);
            if (_live.ContainsKey(cell) || !_built.TryGetValue(cell, out List<Slot>? slots) || Distance(cell, at) > RadiusMeters) continue;
            for (int i = 0; i < slots.Count; i++) slots[i].Node.Visible = true;
            _live[cell] = slots;
        }
    }

    private void Refresh(Vector2 at)
    {
        foreach ((Vector2I cell, List<Slot> slots) in _live)
        {
            float distance = Distance(cell, at);
            float limit = MathF.Min(1f, Density(distance) * (float)PresentationConstants.GrassDensityBoost *RenderSettingsApply.Percent(HostRenderSetting.GrassDensity) / 100f);
            bool shadow = distance < ShadowMeters;
            for (int s = 0; s < slots.Count; s++)
            {
                Slot slot = slots[s];
                int found = Array.BinarySearch(slot.Ranks, 0, slot.Count, limit);
                int shown = found >= 0 ? found : ~found;
                if (slot.Shown != shown) slot.Node.Multimesh.VisibleInstanceCount = slot.Shown = shown;
                if (slot.Shadow == shadow) continue;
                slot.Shadow = shadow;
                slot.Node.CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            }
        }
    }

    /// <summary>Tire les points d'un pavé : <see cref="_points"/>, <see cref="_uvs"/> et <see cref="_materialAt"/> (-1 : pas de touffe).</summary>
    private void Place(Vector2I cell)
    {
        Array.Fill(_materialAt, -1);
        if (!_cells.TryGetValue(cell, out List<int>? ids)) return;
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        _session.GrassChunk(cell.X, cell.Y, _draws);
        foreach (int id in ids)
        {
            Triangle t = _triangles[id];
            float denominator = Denominator(t);
            if (MathF.Abs(denominator) < 1e-6f) continue;
            (int i0, int i1, int j0, int j1) = Range(t, x0, z0, 0f, 0);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                int k = j * PointsPerSide + i;
                float x = x0 + _draws[k].OffsetXMeters, z = z0 + _draws[k].OffsetZMeters;
                float a = ((t.B.Z - t.C.Z) * (x - t.C.X) + (t.C.X - t.B.X) * (z - t.C.Z)) / denominator;
                float b = ((t.C.Z - t.A.Z) * (x - t.C.X) + (t.A.X - t.C.X) * (z - t.C.Z)) / denominator;
                float c = 1f - a - b;
                if (a < 0f || b < 0f || c < 0f) continue;
                float y = a * t.A.Y + b * t.B.Y + c * t.C.Y;
                if (_materialAt[k] >= 0 && y <= _points[k].Y) continue;
                _points[k] = new Vector3(x, y, z);
                _uvs[k] = t.UvA * a + t.UvB * b + t.UvC * c;
                _materialAt[k] = t.Material;
            }
        }
        Uncover(cell);
    }

    /// <summary>
    /// Retire les points du pavé qu'un revêtement recouvre, au centre de la touffe ou sur son pourtour. Chaque triangle de
    /// revêtement ne teste que les points de sa boîte élargie de la marge : près des vibreurs, un pavé en voit des milliers
    /// (jusqu'à 1 s par pavé en testant chaque point contre chacun, figement en roulant).
    /// </summary>
    private void Uncover(Vector2I cell)
    {
        if (!_coverCells.TryGetValue(cell, out List<CoverSpan>? spans)) return;
        foreach (CoverSpan span in spans)
        {
            Triangle t = _covers[span.TriangleId];
            (int i0, int i1, int j0, int j1) = span.Points;
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                int k = j * PointsPerSide + i;
                if (_materialAt[k] >= 0 && Covers(t, span.Denominator, _points[k])) _materialAt[k] = -1;
            }
        }
    }

    private static float Denominator(Triangle t) =>
        (t.B.Z - t.C.Z) * (t.A.X - t.C.X) + (t.C.X - t.B.X) * (t.A.Z - t.C.Z);

    /// <summary>Indices des points du pavé (origine x0, z0) sous la boîte du triangle élargie de <paramref name="margin"/> m et de <paramref name="slack"/> rangs.</summary>
    private static (int I0, int I1, int J0, int J1) Range(Triangle t, float x0, float z0, float margin, int slack) => (
        Math.Max(0, Point(MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)) - margin - x0) - slack),
        Math.Min(PointsPerSide - 1, Point(MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X)) + margin - x0) + slack),
        Math.Max(0, Point(MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z)) - margin - z0) - slack),
        Math.Min(PointsPerSide - 1, Point(MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)) + margin - z0) + slack));

    private static bool Covers(Triangle t, float denominator, Vector3 point)
    {
        foreach (Vector2 probe in _coverProbes)
        {
            float x = point.X + probe.X, z = point.Z + probe.Y;
            float a = ((t.B.Z - t.C.Z) * (x - t.C.X) + (t.C.X - t.B.X) * (z - t.C.Z)) / denominator;
            float b = ((t.C.Z - t.A.Z) * (x - t.C.X) + (t.A.X - t.C.X) * (z - t.C.Z)) / denominator;
            float c = 1f - a - b;
            if (a < 0f || b < 0f || c < 0f) continue;
            float above = a * t.A.Y + b * t.B.Y + c * t.C.Y - point.Y;
            if (above > -CoverBelowMeters && above < CoverAboveMeters) return true;
        }
        return false;
    }

    /// <summary>Pose les touffes d'un pavé : grille tirée au hasard, chaque point sur le triangle le plus haut qui le contient. Nœuds créés cachés.</summary>
    private List<Slot> Fill(Vector2I cell)
    {
        Place(cell);
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        List<Slot> slots = [];
        for (int material = 0; material < _materials.Length; material++)
        {
            int count = 0;
            float low = float.MaxValue, high = float.MinValue;
            for (int rank = 0; rank < PointsPerChunk; rank++)
            {
                int k = _order[rank];
                if (_materialAt[k] != material) continue;
                float yaw = _draws[k].YawRad, scale = _draws[k].Scale;
                float cos = MathF.Cos(yaw) * scale, sin = MathF.Sin(yaw) * scale;
                Vector3 p = _points[k];
                float order = (rank + 0.5f) / PointsPerChunk;
                // Tampon MultiMesh : transformation par lignes (3 × 4), puis données d'instance (UV du sol, rang, tirage).
                ReadOnlySpan<float> instance = [cos, 0f, sin, p.X, 0f, scale, 0f, p.Y, -sin, 0f, cos, p.Z,
                    _uvs[k].X, _uvs[k].Y, order, _draws[k].Draw];
                instance.CopyTo(_buffer.AsSpan(count * Stride, Stride));
                _ranks[count++] = order;
                low = MathF.Min(low, p.Y);
                high = MathF.Max(high, p.Y);
            }
            if (count == 0) continue;
            slots.Add(Create(material, count, new Aabb(new Vector3(x0 - 0.3f, low - 0.1f, z0 - 0.3f),
                new Vector3(ChunkMeters + 0.6f, high - low + 0.5f, ChunkMeters + 0.6f))));
            _tufts += count;
        }
        return slots;
    }

    /// <summary>Nœud d'un pavé et d'un matériau, dimensionné au nombre exact d'instances de <see cref="_buffer"/>, caché et sans ombre.</summary>
    private Slot Create(int material, int count, Aabb bounds)
    {
        MultiMesh multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = _tuft };
        multimesh.InstanceCount = count;
        multimesh.Buffer = _buffer[..(count * Stride)];
        multimesh.VisibleInstanceCount = 0;
        MultiMeshInstance3D node = new()
        {
            Multimesh = multimesh,
            Layers = RenderLayer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = _materials[material],
            CustomAabb = bounds,
            Visible = false
        };
        AddChild(node);
        return new Slot { Node = node, Ranks = _ranks[..count], Count = count };
    }

    private static Vector2I CellOf(float x, float z) => new((int)MathF.Floor(x / ChunkMeters), (int)MathF.Floor(z / ChunkMeters));

    private static int Point(float offsetMeters) => (int)MathF.Floor(offsetMeters / SpacingMeters);

    /// <summary>Distance horizontale d'un point au pavé (m), 0 à l'intérieur.</summary>
    private static float Distance(Vector2I cell, Vector2 at)
    {
        float dx = MathF.Max(0f, MathF.Max(cell.X * ChunkMeters - at.X, at.X - (cell.X + 1) * ChunkMeters));
        float dz = MathF.Max(0f, MathF.Max(cell.Y * ChunkMeters - at.Y, at.Y - (cell.Y + 1) * ChunkMeters));
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}
