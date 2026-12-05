using System.Diagnostics;
using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Brins d'herbe en 3D autour de la caméra : touffes posées sur les triangles des matériaux d'herbe du circuit, par
/// pavés de 6 m dans un rayon de 80 m. Les pavés qui sortent du rayon rendent leurs <see cref="MultiMeshInstance3D"/>,
/// réutilisés par ceux qui entrent. La disposition ne dépend que de la position : un pavé recréé est identique.
/// Au-delà de 9 m les touffes s'éclaircissent jusqu'à 40 m puis encore jusqu'à 70 m (instances triées par rang, voir GrassBlades.gdshader) ; seuls les pavés
/// à moins de 5 m portent ombre. Aucune touffe sous un vibreur (<see cref="AddCover"/>), que ses brins perceraient.
/// </summary>
internal sealed partial class GrassBlades : Node3D
{
    /// <summary>Calque de rendu des brins : exclu des rétroviseurs et du champ de hauteur des projections.</summary>
    internal const uint RenderLayer = 1u << 11;

    internal const string ShaderPath = "res://Track/GrassBlades.gdshader";
    private const float ChunkMeters = 6f, RadiusMeters = 80f, ReleaseMarginMeters = 3f, ShadowMeters = 5f;
    private const float FullDensityMeters = 9f, ThinDensityMeters = 40f, FarDensity = 0.25f;
    private const float EdgeStartMeters = 40f, EdgeEndMeters = 70f, EdgeDensity = 0.1f;
    // 48 touffes par côté de pavé (12,5 cm, 64 touffes/m²) × 8 brins : environ 510 brins/m² à pleine densité.
    private const int PointsPerSide = 48, PointsPerChunk = PointsPerSide * PointsPerSide, Stride = 16;
    private const float SpacingMeters = ChunkMeters / PointsPerSide;
    /// <summary>
    /// En roulant, pavés créés par image dans <see cref="BudgetMs"/> (au moins un, le plus proche d'abord) : un retard ne s'emballe
    /// jamais en figement. Tous d'un coup au départ et après un saut de caméra de plus de <see cref="RadiusMeters"/> (replacement, plan du rejeu).
    /// </summary>
    private const double BudgetMs = 1.0;
    private const float MinUpNormal = 0.5f, MaxRoadEdgeMeters = 30f;
    private const int BladesPerTuft = 8;
    // Revêtement posé sur l'herbe : entre le pied de la touffe (à 5 mm près) et le sommet des plus hauts brins ; marge
    // horizontale du rayon d'une touffe.
    private const float CoverBelowMeters = 0.005f, CoverAboveMeters = 0.12f, CoverMarginMeters = 0.1f;
    private static readonly Vector2[] CoverProbes =
        [Vector2.Zero, new(CoverMarginMeters, 0f), new(-CoverMarginMeters, 0f), new(0f, CoverMarginMeters), new(0f, -CoverMarginMeters)];

    private readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, Vector2 UvA, Vector2 UvB, Vector2 UvC, int Material);

    private sealed class Slot
    {
        public required MultiMeshInstance3D Node;
        public readonly float[] Ranks = new float[PointsPerChunk];
        public int Count;
        public int Shown;
        public bool Shadow;
    }

    private readonly ShaderMaterial[] _materials;
    private readonly List<Triangle> _triangles = [];
    private readonly Dictionary<Vector2I, List<int>> _cells = [];
    private readonly List<Triangle> _covers = [];
    private readonly Dictionary<Vector2I, List<int>> _coverCells = [];
    private readonly Dictionary<Vector2I, List<Slot>> _live = [];
    private readonly Stack<Slot> _pool = new();
    private readonly List<(Vector2I Cell, float Distance)> _missing = [];
    private readonly List<Vector2I> _leaving = [];
    private readonly HashSet<int> _near = [];
    private readonly long _budgetTicks = (long)(BudgetMs * 1e-3 * Stopwatch.Frequency);
    private Vector2? _lastAt;
    private readonly ArrayMesh _tuft;
    private readonly bool _verge;
    private readonly List<Vector3> _roads = [];
    private VergeField? _field;
    private readonly int[] _order = CreateOrder();
    private readonly Vector3[] _points = new Vector3[PointsPerChunk];
    private readonly Vector2[] _uvs = new Vector2[PointsPerChunk];
    private readonly int[] _materialAt = new int[PointsPerChunk];
    private readonly float[] _buffer = new float[PointsPerChunk * Stride];

    /// <summary>Un matériau de brins (GrassBlades.gdshader) par matériau de sol, dans l'ordre des indices de <see cref="AddSurface"/>.</summary>
    internal GrassBlades(IReadOnlyList<ShaderMaterial> materials, int style = 0)
    {
        Name = "GrassBlades";
        _verge = style >= 2;
        _tuft = _verge ? CreateCurvedTuft() : CreateTuft();
        _materials = [.. materials];
        foreach (ShaderMaterial material in _materials)
        {
            material.SetShaderParameter("radius", RadiusMeters);
            material.SetShaderParameter("thinning", new Vector3(FullDensityMeters, ThinDensityMeters, FarDensity));
            material.SetShaderParameter("edge_thinning", new Vector3(EdgeStartMeters, EdgeEndMeters, EdgeDensity / FarDensity));
        }
    }

    /// <summary>Ajoute les triangles proches de l'horizontale d'une surface, exprimés dans le repère de ce nœud.</summary>
    internal void AddSurface(Mesh mesh, int surface, Transform3D toLocal, int material) =>
        Index(mesh, surface, toLocal, material, _triangles, _cells);

    /// <summary>Ajoute un revêtement (vibreur) qui recouvre l'herbe : aucune touffe n'est posée juste dessous.</summary>
    internal void AddCover(Mesh mesh, int surface, Transform3D toLocal) => Index(mesh, surface, toLocal, -1, _covers, _coverCells);

    /// <summary>Style 2 : ajoute un triangle de bitume ou de vibreur à la distance de bord de piste (<see cref="VergeField"/>), sans toucher aux brins.</summary>
    internal void AddRoad(Mesh mesh, int surface, Transform3D toLocal)
    {
        if (!_verge) return;
        global::Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Variant indexArray = arrays[(int)Mesh.ArrayType.Index];
        int[] indices = indexArray.VariantType == Variant.Type.Nil ? [] : indexArray.AsInt32Array();
        int corners = indices.Length > 0 ? indices.Length : vertices.Length;
        for (int t = 0; t + 2 < corners; t += 3)
        {
            Vector3 a = toLocal * vertices[indices.Length > 0 ? indices[t] : t], b = toLocal * vertices[indices.Length > 0 ? indices[t + 1] : t + 1],
                c = toLocal * vertices[indices.Length > 0 ? indices[t + 2] : t + 2];
            Vector3 normal = (b - a).Cross(c - a);
            if (normal.Length() < 1e-6f || MathF.Abs(normal.Y) < MinUpNormal * normal.Length()) continue;
            // Les bords de piste sont de petits triangles : un éventail qui couvre le circuit (remplissage d'un contour) n'est pas du bord.
            if ((a - b).LengthSquared() > MaxRoadEdgeMeters * MaxRoadEdgeMeters || (b - c).LengthSquared() > MaxRoadEdgeMeters * MaxRoadEdgeMeters
                || (c - a).LengthSquared() > MaxRoadEdgeMeters * MaxRoadEdgeMeters) continue;
            _roads.AddRange([a, b, c]);
        }
    }

    public override void _EnterTree()
    {
        if (!_verge || _roads.Count == 0 || _field is not null) return;
        _field = new VergeField();
        Transform3D toWorld = GlobalTransform;
        for (int i = 0; i + 2 < _roads.Count; i += 3)
        {
            Vector3 a = toWorld * _roads[i], b = toWorld * _roads[i + 1], c = toWorld * _roads[i + 2];
            _field.Add(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z), new Vector2(c.X, c.Z));
        }
        _roads.Clear();
        _roads.TrimExcess();
    }

    public override void _ExitTree() => _field?.Release();

    private static void Index(Mesh mesh, int surface, Transform3D toLocal, int material, List<Triangle> triangles,
        Dictionary<Vector2I, List<int>> cells)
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
            int id = triangles.Count;
            triangles.Add(new Triangle(a, b, c, mapped ? uvs[ia] : Vector2.Zero, mapped ? uvs[ib] : Vector2.Zero,
                mapped ? uvs[ic] : Vector2.Zero, material));
            Vector2I low = CellOf(MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Min(a.Z, MathF.Min(b.Z, c.Z)));
            Vector2I high = CellOf(MathF.Max(a.X, MathF.Max(b.X, c.X)), MathF.Max(a.Z, MathF.Max(b.Z, c.Z)));
            for (int z = low.Y; z <= high.Y; z++)
            for (int x = low.X; x <= high.X; x++)
            {
                Vector2I cell = new(x, z);
                if (!cells.TryGetValue(cell, out List<int>? list)) cells[cell] = list = [];
                list.Add(id);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (GetViewport()?.GetCamera3D() is not { } camera) return;
        Vector3 eye = camera.GlobalPosition;
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter("eye", eye);
        _field?.Update(new Vector2(eye.X, eye.Z));
        Vector3 local = ToLocal(eye);
        Vector2 at = new(local.X, local.Z);
        Release(at);
        Build(at);
        Refresh(at);
    }

    private void Release(Vector2 at)
    {
        _leaving.Clear();
        foreach (Vector2I cell in _live.Keys)
            if (Distance(cell, at) > RadiusMeters + ReleaseMarginMeters) _leaving.Add(cell);
        foreach (Vector2I cell in _leaving)
        {
            foreach (Slot slot in _live[cell])
            {
                slot.Node.Visible = false;
                _pool.Push(slot);
            }
            _live.Remove(cell);
        }
    }

    private void Build(Vector2 at)
    {
        bool jump = _lastAt is not { } last || last.DistanceTo(at) > RadiusMeters;
        _lastAt = at;
        _missing.Clear();
        Vector2I centre = CellOf(at.X, at.Y);
        int reach = (int)MathF.Ceiling(RadiusMeters / ChunkMeters);
        for (int z = centre.Y - reach; z <= centre.Y + reach; z++)
        for (int x = centre.X - reach; x <= centre.X + reach; x++)
        {
            Vector2I cell = new(x, z);
            if (!_cells.ContainsKey(cell) || _live.ContainsKey(cell)) continue;
            float distance = Distance(cell, at);
            if (distance <= RadiusMeters) _missing.Add((cell, distance));
        }
        if (_missing.Count == 0) return;
        _missing.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < _missing.Count && (i == 0 || jump || Stopwatch.GetTimestamp() - start < _budgetTicks); i++)
            _live[_missing[i].Cell] = Fill(_missing[i].Cell);
    }

    private void Refresh(Vector2 at)
    {
        foreach ((Vector2I cell, List<Slot> slots) in _live)
        {
            float distance = Distance(cell, at);
            float density = 1f - (1f - FarDensity) * Mathf.SmoothStep(FullDensityMeters, ThinDensityMeters, distance);
            density *= 1f - (1f - EdgeDensity / FarDensity) * Mathf.SmoothStep(EdgeStartMeters, EdgeEndMeters, distance);
            float limit = MathF.Min(1f, density * 1.08f);
            bool shadow = distance < ShadowMeters;
            foreach (Slot slot in slots)
            {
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
        foreach (int id in ids)
        {
            Triangle t = _triangles[id];
            float denominator = (t.B.Z - t.C.Z) * (t.A.X - t.C.X) + (t.C.X - t.B.X) * (t.A.Z - t.C.Z);
            if (MathF.Abs(denominator) < 1e-6f) continue;
            (int i0, int i1, int j0, int j1) = Range(t, x0, z0, 0f, 0);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                int gi = cell.X * PointsPerSide + i, gj = cell.Y * PointsPerSide + j;
                float x = x0 + (i + Hash(gi, gj, 0)) * SpacingMeters, z = z0 + (j + Hash(gi, gj, 1)) * SpacingMeters;
                float a = ((t.B.Z - t.C.Z) * (x - t.C.X) + (t.C.X - t.B.X) * (z - t.C.Z)) / denominator;
                float b = ((t.C.Z - t.A.Z) * (x - t.C.X) + (t.A.X - t.C.X) * (z - t.C.Z)) / denominator;
                float c = 1f - a - b;
                if (a < 0f || b < 0f || c < 0f) continue;
                float y = a * t.A.Y + b * t.B.Y + c * t.C.Y;
                int k = j * PointsPerSide + i;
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
        GatherCovers(cell);
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        foreach (int id in _near)
        {
            Triangle t = _covers[id];
            float denominator = (t.B.Z - t.C.Z) * (t.A.X - t.C.X) + (t.C.X - t.B.X) * (t.A.Z - t.C.Z);
            if (MathF.Abs(denominator) < 1e-6f) continue;
            // Un point d'indice i est tiré dans [i, i + 1) × espacement ; un rang de plus de chaque côté couvre les arrondis.
            (int i0, int i1, int j0, int j1) = Range(t, x0, z0, CoverMarginMeters, 1);
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                int k = j * PointsPerSide + i;
                if (_materialAt[k] >= 0 && Covers(t, denominator, _points[k])) _materialAt[k] = -1;
            }
        }
    }

    /// <summary>Revêtements du pavé et de ses voisins dans <see cref="_near"/> : la marge déborde du pavé.</summary>
    private void GatherCovers(Vector2I cell)
    {
        _near.Clear();
        for (int z = cell.Y - 1; z <= cell.Y + 1; z++)
        for (int x = cell.X - 1; x <= cell.X + 1; x++)
            if (_coverCells.TryGetValue(new Vector2I(x, z), out List<int>? list)) _near.UnionWith(list);
    }

    private static bool Degenerate(Triangle t) =>
        MathF.Abs((t.B.Z - t.C.Z) * (t.A.X - t.C.X) + (t.C.X - t.B.X) * (t.A.Z - t.C.Z)) < 1e-6f;

    /// <summary>Indices des points du pavé (origine x0, z0) sous la boîte du triangle élargie de <paramref name="margin"/> m et de <paramref name="slack"/> rangs.</summary>
    private static (int I0, int I1, int J0, int J1) Range(Triangle t, float x0, float z0, float margin, int slack) => (
        Math.Max(0, Point(MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)) - margin - x0) - slack),
        Math.Min(PointsPerSide - 1, Point(MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X)) + margin - x0) + slack),
        Math.Max(0, Point(MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z)) - margin - z0) - slack),
        Math.Min(PointsPerSide - 1, Point(MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)) + margin - z0) + slack));

    private static long Count((int I0, int I1, int J0, int J1) r) => (long)Math.Max(0, r.I1 - r.I0 + 1) * Math.Max(0, r.J1 - r.J0 + 1);

    /// <summary>Paires point × triangle que <see cref="Place"/> examine pour ce pavé (herbe, puis revêtements), comptées sans les tester.</summary>
    private long Work(Vector2I cell)
    {
        if (!_cells.TryGetValue(cell, out List<int>? ids)) return 0;
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        long work = 0;
        foreach (int id in ids)
            if (!Degenerate(_triangles[id])) work += Count(Range(_triangles[id], x0, z0, 0f, 0));
        GatherCovers(cell);
        foreach (int id in _near)
            if (!Degenerate(_covers[id])) work += Count(Range(_covers[id], x0, z0, CoverMarginMeters, 1));
        return work;
    }

    private static bool Covers(Triangle t, float denominator, Vector3 point)
    {
        foreach (Vector2 probe in CoverProbes)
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

    /// <summary>Pose les touffes d'un pavé : grille tirée au hasard, chaque point sur le triangle le plus haut qui le contient.</summary>
    private List<Slot> Fill(Vector2I cell)
    {
        Place(cell);
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters;
        List<Slot> slots = [];
        for (int material = 0; material < _materials.Length; material++)
        {
            Slot? slot = null;
            float low = float.MaxValue, high = float.MinValue;
            for (int rank = 0; rank < PointsPerChunk; rank++)
            {
                int k = _order[rank];
                if (_materialAt[k] != material) continue;
                slot ??= Take();
                int gi = cell.X * PointsPerSide + k % PointsPerSide, gj = cell.Y * PointsPerSide + k / PointsPerSide;
                float yaw = Hash(gi, gj, 2) * Mathf.Tau, scale = 0.8f + 0.45f * Hash(gi, gj, 3);
                // Style 2 : touffes de tailles très variées (petites nombreuses, quelques grandes).
                if (_verge) scale = 0.5f + 1.05f * MathF.Pow(Hash(gi, gj, 3), 1.7f);
                float cos = MathF.Cos(yaw) * scale, sin = MathF.Sin(yaw) * scale;
                Vector3 p = _points[k];
                float order = (rank + 0.5f) / PointsPerChunk;
                // Tampon MultiMesh : transformation par lignes (3 × 4), puis données d'instance (UV du sol, rang, tirage).
                ReadOnlySpan<float> instance = [cos, 0f, sin, p.X, 0f, scale, 0f, p.Y, -sin, 0f, cos, p.Z,
                    _uvs[k].X, _uvs[k].Y, order, Hash(gi, gj, 4)];
                instance.CopyTo(_buffer.AsSpan(slot.Count * Stride, Stride));
                slot.Ranks[slot.Count++] = order;
                low = MathF.Min(low, p.Y);
                high = MathF.Max(high, p.Y);
            }
            if (slot is null) continue;
            slot.Node.MaterialOverride = _materials[material];
            slot.Node.Multimesh.Buffer = _buffer;
            slot.Node.Multimesh.VisibleInstanceCount = slot.Shown = 0;
            slot.Node.CustomAabb = new Aabb(new Vector3(x0 - 0.3f, low - 0.1f, z0 - 0.3f),
                new Vector3(ChunkMeters + 0.6f, high - low + 0.5f, ChunkMeters + 0.6f));
            slot.Node.Visible = true;
            slots.Add(slot);
        }
        return slots;
    }

    private Slot Take()
    {
        if (_pool.TryPop(out Slot? slot))
        {
            slot.Count = 0;
            return slot;
        }
        MultiMesh multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = _tuft };
        multimesh.InstanceCount = PointsPerChunk;
        MultiMeshInstance3D node = new()
        {
            Multimesh = multimesh,
            Layers = RenderLayer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(node);
        return new Slot { Node = node };
    }

    /// <summary>Une touffe : <see cref="BladesPerTuft"/> brins courbes de 4,5 à 9 cm, trois triangles chacun.</summary>
    private static ArrayMesh CreateTuft()
    {
        Random random = new(31);
        float Between(float min, float max) => min + (float)random.NextDouble() * (max - min);
        List<Vector3> vertices = [], normals = [];
        List<Vector2> uvs = [], widths = [];
        List<int> indices = [];
        for (int blade = 0; blade < BladesPerTuft; blade++)
        {
            float around = Between(0f, Mathf.Tau), spread = 0.095f * MathF.Sqrt(Between(0f, 1f));
            Vector3 root = new(MathF.Cos(around) * spread, -0.005f, MathF.Sin(around) * spread);
            float yaw = Between(0f, Mathf.Tau), height = Between(0.045f, 0.09f), halfWidth = Between(0.004f, 0.0062f);
            Vector3 side = new(MathF.Cos(yaw), 0f, MathF.Sin(yaw)), bend = new(-side.Z, 0f, side.X);
            float lean = height * Between(0.25f, 0.95f), tone = Between(0f, 1f);
            int first = vertices.Count;
            void Add(Vector3 centre, float width, float along)
            {
                vertices.Add(centre + side * width);
                normals.Add(bend);
                uvs.Add(new Vector2(tone, along));
                widths.Add(new Vector2(side.X, side.Z) * width);
            }
            Vector3 middle = root + bend * (lean * 0.35f) + Vector3.Up * (height * 0.65f);
            Add(root, -halfWidth, 0f);
            Add(root, halfWidth, 0f);
            Add(middle, -halfWidth * 0.75f, 0.6f);
            Add(middle, halfWidth * 0.75f, 0.6f);
            Add(root + bend * lean + Vector3.Up * height, 0f, 1f);
            indices.AddRange([first, first + 1, first + 2, first + 1, first + 3, first + 2, first + 2, first + 3, first + 4]);
        }
        global::Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = widths.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>
    /// Style 2 : touffe de 5 brins courbés (pied, milieu, haut, pointe : 5 triangles chacun), largeur effilée, couleur de sommet
    /// COLOR.r = position en travers (0 à 1) pour la nervure du brin.
    /// </summary>
    private static ArrayMesh CreateCurvedTuft()
    {
        const int blades = 5;
        Random random = new(47);
        float Between(float min, float max) => min + (float)random.NextDouble() * (max - min);
        List<Vector3> vertices = [], normals = [];
        List<Vector2> uvs = [], widths = [];
        List<Color> across = [];
        List<int> indices = [];
        float[] steps = [0f, 0.48f, 0.82f];
        for (int blade = 0; blade < blades; blade++)
        {
            float around = Between(0f, Mathf.Tau), spread = 0.11f * MathF.Sqrt(Between(0f, 1f));
            Vector3 root = new(MathF.Cos(around) * spread, -0.005f, MathF.Sin(around) * spread);
            float yaw = Between(0f, Mathf.Tau), height = Between(0.06f, 0.15f), halfWidth = Between(0.0045f, 0.0075f);
            Vector3 side = new(MathF.Cos(yaw), 0f, MathF.Sin(yaw)), bend = new(-side.Z, 0f, side.X);
            float lean = height * Between(0.3f, 1.1f), tone = Between(0f, 1f);
            int first = vertices.Count;
            void Add(float t, float sign)
            {
                float width = halfWidth * (1f - 0.6f * MathF.Pow(t, 1.5f)) * sign;
                Vector3 centre = root + bend * (lean * t * t) + Vector3.Up * (height * (1f - 0.25f * t * t) * t);
                vertices.Add(centre + side * width);
                normals.Add(bend);
                uvs.Add(new Vector2(tone, t));
                widths.Add(new Vector2(side.X, side.Z) * width);
                across.Add(new Color(sign < 0f ? 0f : 1f, 0f, 0f));
            }
            foreach (float t in steps)
            {
                Add(t, -1f);
                Add(t, 1f);
            }
            vertices.Add(root + bend * lean + Vector3.Up * (height * 0.75f));
            normals.Add(bend);
            uvs.Add(new Vector2(tone, 1f));
            widths.Add(Vector2.Zero);
            across.Add(new Color(0.5f, 0f, 0f));
            for (int row = 0; row < 2; row++)
            {
                int a = first + row * 2;
                indices.AddRange([a, a + 1, a + 2, a + 1, a + 3, a + 2]);
            }
            indices.AddRange([first + 4, first + 5, first + 6]);
        }
        global::Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = across.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = widths.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>Ordre fixe et mélangé des points d'un pavé : tout préfixe couvre le pavé uniformément.</summary>
    private static int[] CreateOrder()
    {
        int[] order = [.. Enumerable.Range(0, PointsPerChunk)];
        new Random(5).Shuffle(order);
        return order;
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

    /// <summary>Tirage stable dans [0, 1[ attaché à un point de la grille.</summary>
    private static float Hash(int x, int z, int salt)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + z * 668265263 + salt * 1274126177);
            h = (h ^ (h >> 13)) * 1103515245u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
