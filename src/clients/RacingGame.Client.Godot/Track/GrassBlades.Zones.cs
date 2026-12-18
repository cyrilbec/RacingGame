using System.Runtime.InteropServices;
using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Zones d'herbe (voir <see cref="GrassBlades"/>) : chaque pavé couvert d'herbe est échantillonné une fois au chargement sur une grille de
/// <see cref="ZoneSide"/> points par côté (pas de <see cref="SampleMeters"/>). Chaque point porte la hauteur et les UV du triangle d'herbe le plus
/// haut qui le contient (hors de l'herbe : du plus proche, plan prolongé), son matériau de brins, la distance signée au bord de l'herbe et au
/// vibreur le plus proche (exactes jusqu'à <see cref="Reach"/>). Le shader interpole ces points : un bord droit est rendu exactement, sans
/// calcul par touffe. Les points de toutes les zones forment deux textures (atlas), une tuile par zone.
/// </summary>
internal sealed partial class GrassBlades
{
    internal const int ZoneCells = 12, ZoneSide = ZoneCells + 1, ZoneSamples = ZoneSide * ZoneSide;
    private const int AtlasColumns = 256, MaxAtlasTexels = 16384;
    private static float SampleMeters => ChunkMeters / ZoneCells;
    /// <summary>Portée des distances (m) : plus d'une diagonale de maille, si bien que les quatre points d'une maille qui montre une touffe sont renseignés.</summary>
    private static float Reach => 1.5f * SampleMeters;
    /// <summary>Décalage de la sonde qui dit si une arête borde l'herbe (m) et écart de hauteur au-delà duquel un triangle voisin ne la referme pas.</summary>
    private const float ProbeMeters = 0.01f, ProbeHeightMeters = 0.5f;

    private readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, Vector2 UvA, Vector2 UvB, Vector2 UvC, int Material);

    /// <summary>Zone décrite : rang de sa tuile dans l'atlas, matériaux de brins présents, hauteurs extrêmes de ses points (repère de ce nœud).</summary>
    private readonly record struct Zone(int Tile, int[] Materials, float Low, float High);

    private readonly List<Triangle> _triangles = [];
    private readonly Dictionary<Vector2I, List<int>> _cells = [];
    private readonly List<Triangle> _covers = [];
    private readonly Dictionary<Vector2I, List<int>> _coverCells = [];
    private readonly Dictionary<Vector2I, Zone> _zones = [];
    /// <summary>Points des zones décrites, tuile après tuile, jusqu'à la pose de l'atlas.</summary>
    private readonly List<float> _groundTiles = [], _edgeTiles = [];
    private int _columns = 1;
    private Vector2I _atlasSize;

    // Points de la zone en cours (Sample), indice j * ZoneSide + i.
    private readonly bool[] _inside = new bool[ZoneSamples], _kerbInside = new bool[ZoneSamples];
    private readonly float[] _height = new float[ZoneSamples], _u = new float[ZoneSamples], _v = new float[ZoneSamples];
    private readonly float[] _outside = new float[ZoneSamples], _border = new float[ZoneSamples];
    private readonly float[] _kerbOutside = new float[ZoneSamples], _kerbBorder = new float[ZoneSamples];
    private readonly int[] _material = new int[ZoneSamples];
    private readonly float[] _ground = new float[ZoneSamples * 4], _edges = new float[ZoneSamples * 2];

    private void Index(Mesh mesh, int surface, Transform3D toLocal, int material)
    {
        global::Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Variant uvArray = arrays[(int)Mesh.ArrayType.TexUV], indexArray = arrays[(int)Mesh.ArrayType.Index];
        Vector2[] uvs = uvArray.VariantType == Variant.Type.Nil ? [] : uvArray.AsVector2Array();
        int[] indices = indexArray.VariantType == Variant.Type.Nil ? [] : indexArray.AsInt32Array();
        int corners = indices.Length > 0 ? indices.Length : vertices.Length;
        bool cover = material < 0;
        List<Triangle> list = cover ? _covers : _triangles;
        Dictionary<Vector2I, List<int>> cells = cover ? _coverCells : _cells;
        // Une arête est indexée avec la portée et la sonde : tout triangle qui contient une sonde de la zone y figure.
        float margin = Reach + 2f * ProbeMeters;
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
            if (MathF.Abs(Denominator(triangle)) < 1e-6f) continue;
            int id = list.Count;
            list.Add(triangle);
            Vector2I low = CellOf(MathF.Min(a.X, MathF.Min(b.X, c.X)) - margin, MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) - margin);
            Vector2I high = CellOf(MathF.Max(a.X, MathF.Max(b.X, c.X)) + margin, MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) + margin);
            for (int z = low.Y; z <= high.Y; z++)
            for (int x = low.X; x <= high.X; x++)
            {
                Vector2I cell = new(x, z);
                if (!cells.TryGetValue(cell, out List<int>? ids)) cells[cell] = ids = [];
                ids.Add(id);
            }
        }
    }

    /// <summary>
    /// Échantillonne la zone dans <see cref="_ground"/> (hauteur, U, V, distance signée au bord de l'herbe) et <see cref="_edges"/> (distance signée
    /// au vibreur, matériau). Faux si aucun point n'est dans l'herbe : la zone n'existe pas.
    /// </summary>
    private bool Sample(Vector2I cell, out int[] materials, out float low, out float high)
    {
        materials = [];
        low = float.MaxValue;
        high = float.MinValue;
        if (!_cells.TryGetValue(cell, out List<int>? ids)) return false;
        float x0 = cell.X * ChunkMeters, z0 = cell.Y * ChunkMeters, reach = Reach;
        Array.Fill(_inside, false);
        Array.Fill(_kerbInside, false);
        Array.Fill(_outside, float.MaxValue);
        Array.Fill(_border, reach);
        Array.Fill(_kerbOutside, reach);
        Array.Fill(_kerbBorder, reach);
        Array.Fill(_material, -1);
        foreach (int id in ids) SampleGrass(_triangles[id], x0, z0);
        foreach (int id in ids)
            for (int e = 0; e < 3; e++)
                if (Edge(_triangles, ids, id, e, x0, z0, out Vector3 p, out Vector3 q)) Border(p, q, x0, z0, _border, kerb: false);
        if (_coverCells.TryGetValue(cell, out List<int>? covers))
        {
            foreach (int id in covers) SampleKerb(_covers[id], x0, z0);
            foreach (int id in covers)
                for (int e = 0; e < 3; e++)
                    if (Edge(_covers, covers, id, e, x0, z0, out Vector3 p, out Vector3 q)) Border(p, q, x0, z0, _kerbBorder, kerb: true);
        }
        bool any = false;
        List<int> found = [];
        for (int k = 0; k < ZoneSamples; k++)
        {
            float grass = _inside[k] ? MathF.Min(_border[k], reach) : -MathF.Min(_outside[k], reach);
            float kerb = _kerbInside[k] ? MathF.Min(_kerbBorder[k], reach) : -MathF.Min(_kerbOutside[k], reach);
            _ground[k * 4] = _height[k];
            _ground[k * 4 + 1] = _u[k];
            _ground[k * 4 + 2] = _v[k];
            _ground[k * 4 + 3] = _material[k] >= 0 ? grass : -reach;
            _edges[k * 2] = kerb;
            _edges[k * 2 + 1] = _material[k];
            if (_material[k] < 0) continue;
            any |= _inside[k];
            low = MathF.Min(low, _height[k]);
            high = MathF.Max(high, _height[k]);
            if (grass > -SampleMeters && !found.Contains(_material[k])) found.Add(_material[k]);
        }
        materials = [.. found];
        return any && materials.Length > 0;
    }

    /// <summary>Points d'herbe : le triangle le plus haut qui contient le point ; hors de tout triangle, le plus proche (son plan prolongé).</summary>
    private void SampleGrass(Triangle t, float x0, float z0)
    {
        float denominator = Denominator(t), step = SampleMeters;
        (int i0, int i1, int j0, int j1) = Samples(t.A, t.B, t.C, x0, z0, Reach);
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            int k = j * ZoneSide + i;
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

    /// <summary>Vibreurs : seuls comptent ceux posés sur l'herbe du point (de <see cref="CoverBelowMeters"/> dessous à <see cref="CoverAboveMeters"/> dessus).</summary>
    private void SampleKerb(Triangle t, float x0, float z0)
    {
        float denominator = Denominator(t), step = SampleMeters;
        (int i0, int i1, int j0, int j1) = Samples(t.A, t.B, t.C, x0, z0, Reach);
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            int k = j * ZoneSide + i;
            if (_material[k] < 0 || _kerbInside[k]) continue;
            float x = x0 + i * step, z = z0 + j * step;
            (float a, float b, float c) = Barycentric(t, denominator, x, z);
            if (!OnGrass(a * t.A.Y + b * t.B.Y + c * t.C.Y, k)) continue;
            if (a >= 0f && b >= 0f && c >= 0f) _kerbInside[k] = true;
            else _kerbOutside[k] = MathF.Min(_kerbOutside[k], OutsideDistance(t, x, z));
        }
    }

    private bool OnGrass(float y, int k) => y - _height[k] > -CoverBelowMeters && y - _height[k] < CoverAboveMeters;

    /// <summary>
    /// Arête <paramref name="e"/> du triangle, si elle borde l'ensemble (aucun autre triangle de la liste, à la même hauteur, ne contient la sonde posée
    /// juste au-delà, au milieu de sa partie dans la zone élargie de la portée). Gère les sommets dédoublés et les jonctions en T.
    /// </summary>
    private bool Edge(List<Triangle> triangles, List<int> ids, int id, int e, float x0, float z0, out Vector3 p, out Vector3 q)
    {
        Triangle t = triangles[id];
        (p, q, Vector3 r) = e switch { 0 => (t.A, t.B, t.C), 1 => (t.B, t.C, t.A), _ => (t.C, t.A, t.B) };
        float reach = Reach, dx = q.X - p.X, dz = q.Z - p.Z, length = MathF.Sqrt(dx * dx + dz * dz);
        if (length < 1e-6f || !Clip(p, q, x0 - reach, z0 - reach, x0 + ChunkMeters + reach, z0 + ChunkMeters + reach, out float s0, out float s1)) return false;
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

    /// <summary>Distance horizontale des points à l'arête de bord, retenue si plus courte ; un bord de vibreur ne compte que posé sur l'herbe du point.</summary>
    private void Border(Vector3 p, Vector3 q, float x0, float z0, float[] distances, bool kerb)
    {
        (int i0, int i1, int j0, int j1) = Samples(p, q, p, x0, z0, Reach);
        float step = SampleMeters;
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            int k = j * ZoneSide + i;
            if (_material[k] < 0) continue;
            float x = x0 + i * step, z = z0 + j * step;
            float s = Closest(p, q, x, z);
            if (kerb && !OnGrass(p.Y + (q.Y - p.Y) * s, k)) continue;
            float ex = p.X + (q.X - p.X) * s - x, ez = p.Z + (q.Z - p.Z) * s - z;
            distances[k] = MathF.Min(distances[k], MathF.Sqrt(ex * ex + ez * ez));
        }
    }

    /// <summary>Range la zone échantillonnée : sa tuile suit celles déjà décrites.</summary>
    private void AddZone(Vector2I cell, int[] materials, float low, float high)
    {
        _zones[cell] = new Zone(_zones.Count, materials, low, high);
        _groundTiles.AddRange(_ground);
        _edgeTiles.AddRange(_edges);
    }

    /// <summary>Pose l'atlas (RGBA32F et RG32F, une tuile par zone) sur les matériaux de brins, puis le motif.</summary>
    private void Finish()
    {
        _finished = true;
        int count = _zones.Count;
        if (count > 0)
        {
            _columns = Math.Min(count, Math.Max(AtlasColumns, (int)Math.Ceiling(Math.Sqrt(count))));
            int rows = (count + _columns - 1) / _columns;
            _atlasSize = new Vector2I(_columns * ZoneSide, rows * ZoneSide);
            if (_atlasSize.X > MaxAtlasTexels || _atlasSize.Y > MaxAtlasTexels)
            {
                GD.PushError($"Herbe : {count} zones, atlas {_atlasSize.X} x {_atlasSize.Y} au-delà de {MaxAtlasTexels} : aucun brin.");
                _zones.Clear();
            }
            else
            {
                ImageTexture ground = Atlas(_groundTiles, 4, Image.Format.Rgbaf), edges = Atlas(_edgeTiles, 2, Image.Format.Rgf);
                foreach (ShaderMaterial material in _materials)
                {
                    material.SetShaderParameter("zone_ground", ground);
                    material.SetShaderParameter("zone_edges", edges);
                }
            }
        }
        _groundTiles.Clear();
        _groundTiles.TrimExcess();
        _edgeTiles.Clear();
        _edgeTiles.TrimExcess();
        if (_zones.Count > 0) _buckets = CreatePatches();
    }

    private ImageTexture Atlas(List<float> tiles, int channels, Image.Format format)
    {
        int width = _atlasSize.X;
        float[] texels = new float[width * _atlasSize.Y * channels];
        ReadOnlySpan<float> source = CollectionsMarshal.AsSpan(tiles);
        for (int tile = 0; tile < _zones.Count; tile++)
        {
            int tx = tile % _columns * ZoneSide, ty = tile / _columns * ZoneSide;
            for (int j = 0; j < ZoneSide; j++)
                source.Slice((tile * ZoneSamples + j * ZoneSide) * channels, ZoneSide * channels)
                    .CopyTo(texels.AsSpan(((ty + j) * width + tx) * channels, ZoneSide * channels));
        }
        Image image = Image.CreateFromData(width, _atlasSize.Y, false, format, MemoryMarshal.AsBytes(texels.AsSpan()));
        return ImageTexture.CreateFromImage(image);
    }

    private static float Denominator(Triangle t) =>
        (t.B.Z - t.C.Z) * (t.A.X - t.C.X) + (t.C.X - t.B.X) * (t.A.Z - t.C.Z);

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

    /// <summary>Indices (0 à <see cref="ZoneCells"/>) des points de la zone (origine x0, z0) sous la boîte des trois points élargie de <paramref name="margin"/> m.</summary>
    private static (int I0, int I1, int J0, int J1) Samples(Vector3 a, Vector3 b, Vector3 c, float x0, float z0, float margin)
    {
        float step = SampleMeters;
        return (Math.Max(0, (int)MathF.Ceiling((MathF.Min(a.X, MathF.Min(b.X, c.X)) - margin - x0) / step)),
            Math.Min(ZoneCells, (int)MathF.Floor((MathF.Max(a.X, MathF.Max(b.X, c.X)) + margin - x0) / step)),
            Math.Max(0, (int)MathF.Ceiling((MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) - margin - z0) / step)),
            Math.Min(ZoneCells, (int)MathF.Floor((MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) + margin - z0) / step)));
    }
}
