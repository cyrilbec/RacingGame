using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Maillages des touffes et du motif d'un pavé (voir <see cref="GrassBlades"/>).</summary>
internal sealed partial class GrassBlades
{
    /// <summary>Paliers du motif : le palier b garde les touffes de rang inférieur à 2^(-b/2), de toutes (b = 0) à 1/32.</summary>
    private const int Buckets = 11;
    private ArrayMesh[] _buckets = [];
    /// <summary>Tirages du motif : pavé (0, 0) de l'hôte (<see cref="IGameSession.GrassChunk"/>), lus une fois.</summary>
    private GrassPointView[] _pattern = [];

    private static float BucketFraction(int bucket) => MathF.Pow(2f, -0.5f * bucket);

    /// <summary>Plus petit palier qui montre toutes les touffes de rang inférieur à <paramref name="limit"/> ; -1 si rien n'est à montrer.</summary>
    private static int Bucket(float limit) =>
        limit <= 0f ? -1 : Math.Clamp((int)MathF.Floor(-2f * MathF.Log2(limit)), 0, Buckets - 1);

    /// <summary>Tirages du motif (pavé (0, 0) de l'hôte) ; vide sans description de spéciale ou si l'ordre publié ne couvre pas le pavé.</summary>
    private GrassPointView[] Pattern()
    {
        if (_pattern.Length > 0 || _order.Length != PointsPerChunk) return _pattern;
        GrassPointView[] draws = new GrassPointView[PointsPerChunk];
        return _pattern = _session.GrassChunk(0, 0, draws) == draws.Length ? draws : [];
    }

    /// <summary>
    /// Motif d'un pavé : la touffe du point k (tirage de l'hôte : pied, lacet, échelle) pour chaque rang r (k = <c>PointOrder[r]</c>), sommets rangés par rang,
    /// CUSTOM0 = (pied x, pied z, rang, tirage). Un maillage par palier, préfixe du motif : la densité ne garde que les premiers rangs.
    /// </summary>
    private ArrayMesh[] CreatePatches()
    {
        GrassPointView[] pattern = Pattern();
        if (pattern.Length == 0) return [];
        global::Godot.Collections.Array arrays = _tuft.SurfaceGetArrays(0);
        Vector3[] tuftVertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), tuftNormals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        Vector2[] tuftUvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array(), tuftWidths = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        Variant colorArray = arrays[(int)Mesh.ArrayType.Color];
        Color[] tuftColors = colorArray.VariantType == Variant.Type.Nil ? [] : colorArray.AsColorArray();
        int[] tuftIndices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        int count = PointsPerChunk, per = tuftVertices.Length, perIndex = tuftIndices.Length;
        Vector3[] vertices = new Vector3[count * per], normals = new Vector3[count * per];
        Vector2[] uvs = new Vector2[count * per], widths = new Vector2[count * per];
        Color[] colors = tuftColors.Length == per ? new Color[count * per] : [];
        float[] custom = new float[count * per * 4];
        int[] indices = new int[count * perIndex];
        for (int rank = 0; rank < count; rank++)
        {
            GrassPointView point = pattern[_order[rank]];
            float cos = MathF.Cos(point.YawRad), sin = MathF.Sin(point.YawRad), scale = point.Scale, order = (rank + 0.5f) / count;
            for (int i = 0; i < per; i++)
            {
                int o = rank * per + i;
                Vector3 v = tuftVertices[i], n = tuftNormals[i];
                Vector2 w = tuftWidths[i];
                vertices[o] = new Vector3(point.OffsetXMeters + (cos * v.X + sin * v.Z) * scale, v.Y * scale, point.OffsetZMeters + (-sin * v.X + cos * v.Z) * scale);
                normals[o] = new Vector3(cos * n.X + sin * n.Z, n.Y, -sin * n.X + cos * n.Z);
                uvs[o] = tuftUvs[i];
                widths[o] = new Vector2(cos * w.X + sin * w.Y, -sin * w.X + cos * w.Y) * scale;
                if (colors.Length > 0) colors[o] = tuftColors[i];
                custom[o * 4] = point.OffsetXMeters;
                custom[o * 4 + 1] = point.OffsetZMeters;
                custom[o * 4 + 2] = order;
                custom[o * 4 + 3] = point.Draw;
            }
            for (int i = 0; i < perIndex; i++) indices[rank * perIndex + i] = rank * per + tuftIndices[i];
        }
        Mesh.ArrayFormat flags = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        ArrayMesh[] meshes = new ArrayMesh[Buckets];
        for (int bucket = 0; bucket < Buckets; bucket++)
        {
            int tufts = Math.Clamp((int)MathF.Ceiling(BucketFraction(bucket) * count), 1, count), shown = tufts * per;
            global::Godot.Collections.Array surface = [];
            surface.Resize((int)Mesh.ArrayType.Max);
            surface[(int)Mesh.ArrayType.Vertex] = vertices[..shown];
            surface[(int)Mesh.ArrayType.Normal] = normals[..shown];
            surface[(int)Mesh.ArrayType.TexUV] = uvs[..shown];
            surface[(int)Mesh.ArrayType.TexUV2] = widths[..shown];
            if (colors.Length > 0) surface[(int)Mesh.ArrayType.Color] = colors[..shown];
            surface[(int)Mesh.ArrayType.Custom0] = custom[..(shown * 4)];
            surface[(int)Mesh.ArrayType.Index] = indices[..(tufts * perIndex)];
            ArrayMesh mesh = new();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, surface, flags: flags);
            meshes[bucket] = mesh;
        }
        return meshes;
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
}
