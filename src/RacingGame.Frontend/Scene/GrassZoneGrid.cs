using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Zones d'herbe calculées (<see cref="GrassZoneGrid"/>) : atlas de points de sol et de bords, une tuile par zone (contrat : <c>GrassZonesInfo</c>).</summary>
public sealed record GrassZoneSet(int Side, int Columns, int Rows, string[] Materials, GrassZone[] Zones, int[] ZoneMaterials, float[] Ground, float[] Edges)
{
    public static GrassZoneSet Empty { get; } = new(GrassZoneGrid.Side, 0, 0, [], [], [], [], []);
}

/// <summary>Zone d'herbe : cellule du pavé, plage de ses matériaux, hauteurs extrêmes de ses points d'herbe (m).</summary>
public readonly record struct GrassZone(int CellX, int CellZ, int FirstMaterial, int MaterialCount, float Low, float High);

/// <summary>
/// Zones d'herbe d'un circuit, calculées une fois au chargement : chaque pavé de <see cref="GrassLayout.ChunkMeters"/> qui porte un triangle d'herbe est
/// échantillonné sur une grille de <see cref="Side"/> points par côté. Chaque point porte la hauteur et les UV du triangle d'herbe le plus haut qui le
/// contient (hors de l'herbe : du plus proche, plan prolongé), son matériau de brins, la distance signée au bord de l'herbe et au vibreur posé sur
/// l'herbe (exactes jusqu'à la portée, plus d'une diagonale de maille). Un client interpole ces points : un bord droit est rendu exactement, sans
/// calcul par touffe. Repère du modèle visuel (glTF) : x et z horizontaux, y vers le haut.
/// </summary>
public sealed class GrassZoneGrid
{
    public const int Cells = 12, Side = Cells + 1, Samples = Side * Side;
    /// <summary>Tuiles par ligne de l'atlas (au moins), et côté maximal de l'atlas en texels (limite commune des textures).</summary>
    public const int AtlasColumns = 256, MaxAtlasTexels = 16384;
    /// <summary>Décalage de la sonde qui dit si une arête borde l'herbe (m) et écart de hauteur au-delà duquel un triangle voisin ne la referme pas.</summary>
    private const float ProbeMeters = 0.01f, ProbeHeightMeters = 0.5f;

    internal readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, Vector2 UvA, Vector2 UvB, Vector2 UvC, int Material);

    private readonly float _chunk, _step, _reach, _minUp, _coverBelow, _coverAbove;
    private readonly string[] _materials;
    private readonly List<Triangle> _grass = [], _covers = [];
    private readonly Dictionary<(int X, int Z), List<int>> _grassCells = [], _coverCells = [];

    /// <summary>Grille vide ; <paramref name="materials"/> : noms des matériaux de brins, dans l'ordre des indices de <see cref="AddGrass"/>.</summary>
    public GrassZoneGrid(GrassLayout layout, IReadOnlyList<string> materials)
    {
        _chunk = layout.ChunkMeters;
        _step = _chunk / Cells;
        // Plus d'une diagonale de maille : les quatre points d'une maille qui montre une touffe sont renseignés.
        _reach = 1.5f * _step;
        _minUp = layout.MinUpNormal;
        _coverBelow = layout.CoverBelowMeters;
        _coverAbove = layout.CoverAboveMeters;
        _materials = [.. materials];
    }

    /// <summary>Triangle d'herbe (repère du modèle) ; écarté s'il est trop pentu ou dégénéré.</summary>
    public void AddGrass(Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC, int material) =>
        Index(new Triangle(a, b, c, uvA, uvB, uvC, material), _grass, _grassCells);

    /// <summary>Revêtement (vibreur) qui recouvre l'herbe : aucune touffe n'est montrée juste dessous.</summary>
    public void AddCover(Vector3 a, Vector3 b, Vector3 c) => Index(new Triangle(a, b, c, default, default, default, -1), _covers, _coverCells);

    /// <summary>Pavés qui portent au moins un triangle d'herbe (candidats).</summary>
    public int Candidates => _grassCells.Count;

    private void Index(Triangle t, List<Triangle> list, Dictionary<(int X, int Z), List<int>> cells)
    {
        Vector3 normal = Vector3.Cross(t.B - t.A, t.C - t.A);
        float length = normal.Length();
        if (length < 1e-6f || MathF.Abs(normal.Y) < _minUp * length || MathF.Abs(Denominator(t)) < 1e-6f) return;
        int id = list.Count;
        list.Add(t);
        // Une arête est indexée avec la portée et la sonde : tout triangle qui contient une sonde de la zone y figure.
        float margin = _reach + 2f * ProbeMeters;
        (int lx, int lz) = CellOf(MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)) - margin, MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z)) - margin);
        (int hx, int hz) = CellOf(MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X)) + margin, MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)) + margin);
        for (int z = lz; z <= hz; z++)
            for (int x = lx; x <= hx; x++)
            {
                if (!cells.TryGetValue((x, z), out List<int>? ids)) cells[(x, z)] = ids = [];
                ids.Add(id);
            }
    }

    private (int X, int Z) CellOf(float x, float z) => ((int)MathF.Floor(x / _chunk), (int)MathF.Floor(z / _chunk));

    /// <summary>
    /// Échantillonne tous les pavés candidats (au plus <paramref name="parallelism"/> à la fois, ordre (z, x) fixe : résultat déterministe) et range les
    /// zones en atlas. <see cref="InvalidDataException"/> si l'atlas dépasse <see cref="MaxAtlasTexels"/> ; <see cref="OperationCanceledException"/> si <paramref name="cancel"/> l'arrête.
    /// </summary>
    public GrassZoneSet Build(int parallelism = 1, CancellationToken cancel = default)
    {
        (int X, int Z)[] cells = [.. _grassCells.Keys.OrderBy(c => c.Z).ThenBy(c => c.X)];
        if (cells.Length == 0) return GrassZoneSet.Empty with { Materials = _materials };
        // Disposition fixée par les candidats : chacun s'écrit dans sa tuile de l'atlas, puis les zones retenues sont tassées sur place, dans l'ordre
        // (la tuile d'arrivée précède celle de départ et ne porte plus rien d'utile) : aucune tuile intermédiaire.
        int columns = Math.Min(cells.Length, Math.Max(AtlasColumns, (int)Math.Ceiling(Math.Sqrt(cells.Length))));
        int width = columns * Side, candidateRows = (cells.Length + columns - 1) / columns;
        float[] ground = new float[(long)candidateRows * Side * width * 4], edges = new float[(long)candidateRows * Side * width * 2];
        Tile?[] tiles = new Tile?[cells.Length];
        Parallel.For(0, cells.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, parallelism), CancellationToken = cancel }, () => new Sampler(this),
            (n, _, sampler) =>
            {
                tiles[n] = sampler.Sample(cells[n], ground, edges, width, n % columns * Side, n / columns * Side);
                return sampler;
            }, _ => { });
        List<GrassZone> zones = [];
        List<int> zoneMaterials = [];
        for (int n = 0; n < cells.Length; n++)
        {
            if (tiles[n] is not { } t) continue;
            int tile = zones.Count;
            if (tile != n) Move(ground, 4, n, tile, columns, width);
            if (tile != n) Move(edges, 2, n, tile, columns, width);
            zones.Add(new GrassZone(cells[n].X, cells[n].Z, zoneMaterials.Count, t.Materials.Length, t.Low, t.High));
            zoneMaterials.AddRange(t.Materials);
        }
        if (zones.Count == 0) return GrassZoneSet.Empty with { Materials = _materials };
        int rows = (zones.Count + columns - 1) / columns;
        if (width > MaxAtlasTexels || rows * Side > MaxAtlasTexels)
            throw new InvalidDataException($"herbe : {zones.Count} zones, atlas {width} x {rows * Side} au-delà de {MaxAtlasTexels}.");
        // Les lignes de tuiles au-delà de Rows (candidats écartés, environ 7 % à Sebring) restent dans les tableaux : les rendre coûterait une copie entière.
        return new GrassZoneSet(Side, columns, rows, _materials, [.. zones], [.. zoneMaterials], ground, edges);
    }

    private static void Move(float[] atlas, int channels, int from, int to, int columns, int width)
    {
        int fx = from % columns * Side, fy = from / columns * Side, tx = to % columns * Side, ty = to / columns * Side;
        for (int j = 0; j < Side; j++)
            Array.Copy(atlas, ((long)(fy + j) * width + fx) * channels, atlas, ((long)(ty + j) * width + tx) * channels, Side * channels);
    }

    /// <summary>Lit le modèle visuel de la spéciale et indexe ses triangles d'herbe et de vibreur (<see cref="Describe"/>) ; modèle absent : null.</summary>
    public static GrassZoneGrid? Read(IContentStore store, StageSceneDescription description, CancellationToken cancel = default)
    {
        using GlbMeshes? glb = GlbMeshes.Open(store, description.VisualModel);
        return glb is null ? null : Index(glb, description, cancel);
    }

    /// <summary>
    /// Pour le contrôle du coût : paires point × triangle que l'échantillonnage du pavé le plus coûteux examine (herbe puis revêtements, sondes des
    /// arêtes comprises), comptées sans les tester, et ce pavé.
    /// </summary>
    public (long Work, int CellX, int CellZ) WorstWork()
    {
        (long Work, int CellX, int CellZ) worst = (0, 0, 0);
        foreach (((int X, int Z) cell, List<int> ids) in _grassCells)
        {
            float x0 = cell.X * _chunk, z0 = cell.Z * _chunk;
            long work = 3L * ids.Count * ids.Count;
            foreach (int id in ids) work += 4 * Count(Range(_grass[id].A, _grass[id].B, _grass[id].C, x0, z0));
            if (_coverCells.TryGetValue(cell, out List<int>? covers))
            {
                work += 3L * covers.Count * covers.Count;
                foreach (int id in covers) work += 4 * Count(Range(_covers[id].A, _covers[id].B, _covers[id].C, x0, z0));
            }
            if (work > worst.Work) worst = (work, cell.X, cell.Z);
        }
        return worst;
    }

    private static long Count((int I0, int I1, int J0, int J1) r) => (long)Math.Max(0, r.I1 - r.I0 + 1) * Math.Max(0, r.J1 - r.J0 + 1);

    /// <summary>
    /// Zones d'herbe du modèle visuel de la spéciale (<see cref="StageSceneDescription.VisualModel"/>). Herbe : matériau classé herbe par la description,
    /// multicouche dont une couche est active, sinon opaque et hors sol. Vibreur : matériau de route <c>kerb</c> hors herbe, sauf multicouche qui remplace
    /// sa base, sur un nœud non masqué (<see cref="StageRoles.HiddenNodes"/>). Modèle absent : aucune zone.
    /// </summary>
    public static GrassZoneSet Describe(IContentStore store, StageSceneDescription description, int parallelism = 1, CancellationToken cancel = default) =>
        Read(store, description, cancel)?.Build(parallelism, cancel) ?? GrassZoneSet.Empty;

    private static GrassZoneGrid Index(GlbMeshes glb, StageSceneDescription description, CancellationToken cancel)
    {
        MaterialClasses classes = description.MaterialClasses;
        HashSet<string> grass = [.. classes.Grass], soil = [.. classes.Soil], hidden = [.. description.Roles.HiddenNodes];
        HashSet<string> kerbs = [.. classes.Road.Where(r => r.Kind == "kerb").Select(r => r.Name)];
        Dictionary<string, string> multilayer = [];
        foreach (MultilayerMaterial m in classes.Multilayer) multilayer.TryAdd(m.Name, m.EntryJson);
        Dictionary<string, float> replaceBase = [];
        foreach (MaterialTuning t in description.Values.Multilayer)
            if (t.Values.TryGetValue("replaceBase", out float[]? v) && v.Length > 0) replaceBase.TryAdd(t.Material, v[0]);

        (string Name, string AlphaMode)[] materials = glb.Materials();
        int[] blades = new int[materials.Length];
        bool[] cover = new bool[materials.Length];
        List<string> names = [];
        for (int i = 0; i < materials.Length; i++)
        {
            (string name, string alpha) = materials[i];
            Multilayer? entry = multilayer.TryGetValue(name, out string? json) ? Multilayer.Read(json) : null;
            bool isGrass = grass.Contains(name) && (entry is { } e ? e.HasActiveLayer : alpha == "OPAQUE" && !soil.Contains(name));
            blades[i] = -1;
            if (isGrass)
            {
                blades[i] = names.IndexOf(name);
                if (blades[i] < 0)
                {
                    blades[i] = names.Count;
                    names.Add(name);
                }
            }
            else cover[i] = kerbs.Contains(name) && !grass.Contains(name)
                && !(entry is { } k && (replaceBase.TryGetValue(name, out float r) ? r != 0f : k.ReplacesBase));
        }
        GrassZoneGrid grid = new(description.Grass, names);
        foreach (GlbMeshes.Primitive p in glb.Primitives((m, node) => (uint)m < (uint)materials.Length && (blades[m] >= 0 || cover[m] && !hidden.Contains(node))))
        {
            cancel.ThrowIfCancellationRequested();
            int corners = p.Indices?.Length ?? p.Positions.Length / 3;
            int vertices = p.Positions.Length / 3;
            bool mapped = p.Uvs is { } uvs && uvs.Length / 2 == vertices;
            for (int t = 0; t + 2 < corners; t += 3)
            {
                int ia = p.Indices?[t] ?? t, ib = p.Indices?[t + 1] ?? t + 1, ic = p.Indices?[t + 2] ?? t + 2;
                if ((uint)ia >= (uint)vertices || (uint)ib >= (uint)vertices || (uint)ic >= (uint)vertices) continue;
                Vector3 a = Point(p, ia), b = Point(p, ib), c = Point(p, ic);
                if (blades[p.Material] < 0) grid.AddCover(a, b, c);
                else grid.AddGrass(a, b, c, mapped ? Uv(p, ia) : default, mapped ? Uv(p, ib) : default, mapped ? Uv(p, ic) : default, blades[p.Material]);
            }
        }
        return grid;
    }

    private static Vector3 Point(in GlbMeshes.Primitive p, int i) =>
        Vector3.Transform(new Vector3(p.Positions[i * 3], p.Positions[i * 3 + 1], p.Positions[i * 3 + 2]), p.World);

    private static Vector2 Uv(in GlbMeshes.Primitive p, int i) => new(p.Uvs![i * 2], p.Uvs[i * 2 + 1]);

    /// <summary>Entrée multicouche de <c>materials.json</c> : retenue (masque et quatre couches), une couche active, base remplacée.</summary>
    private readonly record struct Multilayer(bool HasActiveLayer, bool ReplacesBase)
    {
        public static Multilayer? Read(string json)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                JsonElement root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("mask", out JsonElement mask) || mask.ValueKind != JsonValueKind.String
                    || !root.TryGetProperty("layers", out JsonElement layers) || layers.ValueKind != JsonValueKind.Array || layers.GetArrayLength() != 4) return null;
                bool active = false;
                for (int i = 0; i < 4 && !active; i++)
                {
                    float on = root.TryGetProperty("layerEnabled", out JsonElement enabled) && enabled.ValueKind == JsonValueKind.Array && enabled.GetArrayLength() > i
                        && enabled[i].ValueKind == JsonValueKind.Number ? enabled[i].GetSingle() : 1f;
                    active = on > 0.5f && layers[i].ValueKind == JsonValueKind.String;
                }
                bool hasBase = root.TryGetProperty("base", out JsonElement b) && b.ValueKind == JsonValueKind.String;
                bool replace = !root.TryGetProperty("replaceBase", out JsonElement r) || r.ValueKind switch
                {
                    JsonValueKind.False => false,
                    JsonValueKind.Number => r.GetSingle() != 0f,
                    _ => true,
                };
                return new Multilayer(active, !hasBase || replace);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    /// <summary>Zone décrite : ses matériaux et les hauteurs extrêmes de ses points d'herbe (ses points sont dans sa tuile de l'atlas).</summary>
    private sealed record Tile(int[] Materials, float Low, float High);

    /// <summary>État d'échantillonnage d'une zone, un par fil : indice <c>j * Side + i</c>.</summary>
    private sealed class Sampler(GrassZoneGrid grid)
    {
        private readonly bool[] _inside = new bool[Samples], _kerbInside = new bool[Samples];
        private readonly float[] _height = new float[Samples], _u = new float[Samples], _v = new float[Samples];
        private readonly float[] _outside = new float[Samples], _border = new float[Samples];
        private readonly float[] _kerbOutside = new float[Samples], _kerbBorder = new float[Samples];
        private readonly int[] _material = new int[Samples];
        private readonly List<int> _found = [];

        /// <summary>
        /// Points de la zone, écrits dans sa tuile de l'atlas (texel (tx, ty), largeur <paramref name="width"/>) ; null si aucun n'est dans l'herbe :
        /// la zone n'existe pas. Un point sans matériau reçoit hauteur et UV nulles (rien ne dépend de la zone échantillonnée avant).
        /// </summary>
        public Tile? Sample((int X, int Z) cell, float[] ground, float[] edges, int width, int tx, int ty)
        {
            if (!grid._grassCells.TryGetValue(cell, out List<int>? ids)) return null;
            float x0 = cell.X * grid._chunk, z0 = cell.Z * grid._chunk, reach = grid._reach;
            Array.Clear(_height);
            Array.Clear(_u);
            Array.Clear(_v);
            Array.Fill(_inside, false);
            Array.Fill(_kerbInside, false);
            Array.Fill(_outside, float.MaxValue);
            Array.Fill(_border, reach);
            Array.Fill(_kerbOutside, reach);
            Array.Fill(_kerbBorder, reach);
            Array.Fill(_material, -1);
            foreach (int id in ids) SampleGrass(grid._grass[id], x0, z0);
            foreach (int id in ids)
                for (int e = 0; e < 3; e++)
                    if (grid.Edge(grid._grass, ids, id, e, x0, z0, out Vector3 p, out Vector3 q)) Border(p, q, x0, z0, _border, kerb: false);
            if (grid._coverCells.TryGetValue(cell, out List<int>? covers))
            {
                foreach (int id in covers) SampleKerb(grid._covers[id], x0, z0);
                foreach (int id in covers)
                    for (int e = 0; e < 3; e++)
                        if (grid.Edge(grid._covers, covers, id, e, x0, z0, out Vector3 p, out Vector3 q)) Border(p, q, x0, z0, _kerbBorder, kerb: true);
            }
            bool any = false;
            float low = float.MaxValue, high = float.MinValue;
            _found.Clear();
            for (int k = 0; k < Samples; k++)
            {
                float grass = _inside[k] ? MathF.Min(_border[k], reach) : -MathF.Min(_outside[k], reach);
                float kerb = _kerbInside[k] ? MathF.Min(_kerbBorder[k], reach) : -MathF.Min(_kerbOutside[k], reach);
                long texel = (long)(ty + k / Side) * width + tx + k % Side;
                ground[texel * 4] = _height[k];
                ground[texel * 4 + 1] = _u[k];
                ground[texel * 4 + 2] = _v[k];
                ground[texel * 4 + 3] = _material[k] >= 0 ? grass : -reach;
                edges[texel * 2] = kerb;
                edges[texel * 2 + 1] = _material[k];
                if (_material[k] < 0) continue;
                any |= _inside[k];
                low = MathF.Min(low, _height[k]);
                high = MathF.Max(high, _height[k]);
                if (grass > -grid._step && !_found.Contains(_material[k])) _found.Add(_material[k]);
            }
            return any && _found.Count > 0 ? new Tile([.. _found], low, high) : null;
        }

        /// <summary>Points d'herbe : le triangle le plus haut qui contient le point ; hors de tout triangle, le plus proche (son plan prolongé).</summary>
        private void SampleGrass(Triangle t, float x0, float z0)
        {
            float denominator = Denominator(t), step = grid._step;
            (int i0, int i1, int j0, int j1) = grid.Range(t.A, t.B, t.C, x0, z0);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int k = j * Side + i;
                    float x = x0 + i * step, z = z0 + j * step;
                    (float a, float b, float c) = Barycentric(t, denominator, x, z);
                    float y = a * t.A.Y + b * t.B.Y + c * t.C.Y;
                    if (a >= 0f && b >= 0f && c >= 0f)
                    {
                        if (_inside[k] && y <= _height[k]) continue;
                        _inside[k] = true;
                    }
                    else
                    {
                        if (_inside[k]) continue;
                        float d = OutsideDistance(t, x, z);
                        if (d >= _outside[k]) continue;
                        _outside[k] = d;
                        // Plan prolongé d'un triangle effilé : borné près de ses sommets.
                        y = Math.Clamp(y, MathF.Min(t.A.Y, MathF.Min(t.B.Y, t.C.Y)) - ProbeHeightMeters, MathF.Max(t.A.Y, MathF.Max(t.B.Y, t.C.Y)) + ProbeHeightMeters);
                    }
                    _height[k] = y;
                    Vector2 uv = t.UvA * a + t.UvB * b + t.UvC * c;
                    _u[k] = uv.X;
                    _v[k] = uv.Y;
                    _material[k] = t.Material;
                }
        }

        /// <summary>Vibreurs : seuls comptent ceux posés sur l'herbe du point (de <see cref="GrassLayout.CoverBelowMeters"/> dessous à <see cref="GrassLayout.CoverAboveMeters"/> dessus).</summary>
        private void SampleKerb(Triangle t, float x0, float z0)
        {
            float denominator = Denominator(t), step = grid._step;
            (int i0, int i1, int j0, int j1) = grid.Range(t.A, t.B, t.C, x0, z0);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int k = j * Side + i;
                    if (_material[k] < 0 || _kerbInside[k]) continue;
                    float x = x0 + i * step, z = z0 + j * step;
                    (float a, float b, float c) = Barycentric(t, denominator, x, z);
                    if (!OnGrass(a * t.A.Y + b * t.B.Y + c * t.C.Y, k)) continue;
                    if (a >= 0f && b >= 0f && c >= 0f) _kerbInside[k] = true;
                    else _kerbOutside[k] = MathF.Min(_kerbOutside[k], OutsideDistance(t, x, z));
                }
        }

        private bool OnGrass(float y, int k) => y - _height[k] > -grid._coverBelow && y - _height[k] < grid._coverAbove;

        /// <summary>Distance horizontale des points à l'arête de bord, retenue si plus courte ; un bord de vibreur ne compte que posé sur l'herbe du point.</summary>
        private void Border(Vector3 p, Vector3 q, float x0, float z0, float[] distances, bool kerb)
        {
            (int i0, int i1, int j0, int j1) = grid.Range(p, q, p, x0, z0);
            float step = grid._step;
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    int k = j * Side + i;
                    if (_material[k] < 0) continue;
                    float x = x0 + i * step, z = z0 + j * step;
                    float s = Closest(p, q, x, z);
                    if (kerb && !OnGrass(p.Y + (q.Y - p.Y) * s, k)) continue;
                    float ex = p.X + (q.X - p.X) * s - x, ez = p.Z + (q.Z - p.Z) * s - z;
                    distances[k] = MathF.Min(distances[k], MathF.Sqrt(ex * ex + ez * ez));
                }
        }
    }

    /// <summary>
    /// Arête <paramref name="e"/> du triangle, si elle borde l'ensemble (aucun autre triangle de la liste, à la même hauteur, ne contient la sonde posée
    /// juste au-delà, au milieu de sa partie dans la zone élargie de la portée). Gère les sommets dédoublés et les jonctions en T.
    /// </summary>
    private bool Edge(List<Triangle> triangles, List<int> ids, int id, int e, float x0, float z0, out Vector3 p, out Vector3 q)
    {
        Triangle t = triangles[id];
        (p, q, Vector3 r) = e switch { 0 => (t.A, t.B, t.C), 1 => (t.B, t.C, t.A), _ => (t.C, t.A, t.B) };
        float reach = _reach, dx = q.X - p.X, dz = q.Z - p.Z, length = MathF.Sqrt(dx * dx + dz * dz);
        if (length < 1e-6f || !Clip(p, q, x0 - reach, z0 - reach, x0 + _chunk + reach, z0 + _chunk + reach, out float s0, out float s1)) return false;
        Vector2 outward = new(-dz / length, dx / length);
        if (outward.X * (r.X - p.X) + outward.Y * (r.Z - p.Z) > 0f) outward = -outward;
        float s = 0.5f * (s0 + s1), y = p.Y + (q.Y - p.Y) * s;
        float px = p.X + dx * s + outward.X * ProbeMeters, pz = p.Z + dz * s + outward.Y * ProbeMeters;
        foreach (int other in ids)
        {
            if (other == id) continue;
            Triangle o = triangles[other];
            if (px < MathF.Min(o.A.X, MathF.Min(o.B.X, o.C.X)) || px > MathF.Max(o.A.X, MathF.Max(o.B.X, o.C.X))
                || pz < MathF.Min(o.A.Z, MathF.Min(o.B.Z, o.C.Z)) || pz > MathF.Max(o.A.Z, MathF.Max(o.B.Z, o.C.Z))) continue;
            (float a, float b, float c) = Barycentric(o, Denominator(o), px, pz);
            if (a >= 0f && b >= 0f && c >= 0f && MathF.Abs(a * o.A.Y + b * o.B.Y + c * o.C.Y - y) < ProbeHeightMeters) return false;
        }
        return true;
    }

    private static float Denominator(Triangle t) => (t.B.Z - t.C.Z) * (t.A.X - t.C.X) + (t.C.X - t.B.X) * (t.A.Z - t.C.Z);

    /// <summary>Coordonnées barycentriques horizontales du point (x, z), prolongées hors du triangle.</summary>
    private static (float A, float B, float C) Barycentric(Triangle t, float denominator, float x, float z)
    {
        float a = ((t.B.Z - t.C.Z) * (x - t.C.X) + (t.C.X - t.B.X) * (z - t.C.Z)) / denominator;
        float b = ((t.C.Z - t.A.Z) * (x - t.C.X) + (t.A.X - t.C.X) * (z - t.C.Z)) / denominator;
        return (a, b, 1f - a - b);
    }

    /// <summary>Distance horizontale d'un point extérieur au triangle (m) : la plus courte à ses trois arêtes.</summary>
    private static float OutsideDistance(Triangle t, float x, float z) =>
        MathF.Min(SegmentDistance(t.A, t.B, x, z), MathF.Min(SegmentDistance(t.B, t.C, x, z), SegmentDistance(t.C, t.A, x, z)));

    private static float SegmentDistance(Vector3 p, Vector3 q, float x, float z)
    {
        float s = Closest(p, q, x, z), ex = p.X + (q.X - p.X) * s - x, ez = p.Z + (q.Z - p.Z) * s - z;
        return MathF.Sqrt(ex * ex + ez * ez);
    }

    /// <summary>Paramètre (0 à 1) du point du segment le plus proche de (x, z), dans le plan horizontal.</summary>
    private static float Closest(Vector3 p, Vector3 q, float x, float z)
    {
        float dx = q.X - p.X, dz = q.Z - p.Z, squared = dx * dx + dz * dz;
        return squared < 1e-12f ? 0f : Math.Clamp(((x - p.X) * dx + (z - p.Z) * dz) / squared, 0f, 1f);
    }

    /// <summary>Partie [s0, s1] du segment dans le rectangle (Liang-Barsky) ; faux s'il n'y entre pas.</summary>
    private static bool Clip(Vector3 p, Vector3 q, float xMin, float zMin, float xMax, float zMax, out float s0, out float s1)
    {
        s0 = 0f;
        s1 = 1f;
        float dx = q.X - p.X, dz = q.Z - p.Z;
        ReadOnlySpan<float> ps = [-dx, dx, -dz, dz];
        ReadOnlySpan<float> qs = [p.X - xMin, xMax - p.X, p.Z - zMin, zMax - p.Z];
        for (int n = 0; n < 4; n++)
        {
            if (MathF.Abs(ps[n]) < 1e-12f)
            {
                if (qs[n] < 0f) return false;
                continue;
            }
            float r = qs[n] / ps[n];
            if (ps[n] < 0f) s0 = MathF.Max(s0, r);
            else s1 = MathF.Min(s1, r);
            if (s0 > s1) return false;
        }
        return true;
    }

    /// <summary>Indices (0 à <see cref="Cells"/>) des points de la zone (origine x0, z0) sous la boîte des trois points élargie de la portée.</summary>
    private (int I0, int I1, int J0, int J1) Range(Vector3 a, Vector3 b, Vector3 c, float x0, float z0)
    {
        float step = _step, margin = _reach;
        return (Math.Max(0, (int)MathF.Ceiling((MathF.Min(a.X, MathF.Min(b.X, c.X)) - margin - x0) / step)),
            Math.Min(Cells, (int)MathF.Floor((MathF.Max(a.X, MathF.Max(b.X, c.X)) + margin - x0) / step)),
            Math.Max(0, (int)MathF.Ceiling((MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) - margin - z0) / step)),
            Math.Min(Cells, (int)MathF.Floor((MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) + margin - z0) / step)));
    }
}
