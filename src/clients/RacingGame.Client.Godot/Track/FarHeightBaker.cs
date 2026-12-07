using System.Globalization;
using System.Text;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Résultat d'une cuisson : dimensions de la grille, volume traité et durée (journal <c>FARHEIGHT</c>).</summary>
internal sealed record FarHeightResult(int Width, int Height, float OriginX, float OriginZ, float Cell, float BaseY, float MaxY,
    int Triangles, int Excluded, double Seconds)
{
    public string Line(string stageId) => string.Create(CultureInfo.InvariantCulture,
        $"FARHEIGHT {stageId} W={Width} H={Height} cell={Cell:0.###} triangles={Triangles} exclues={Excluded} duree={Seconds:0.0}");
}

/// <summary>
/// Champ de hauteur du décor vu du dessus, écrit dans <c>far_height.bin</c>.
/// Rastérisation CPU des triangles des <c>MeshInstance3D</c> de la scène de jeu chargée (positions monde) ; le GLB n'est jamais modifié.
/// Nécessite un serveur de rendu réel : le serveur factice du mode headless ne garde pas les tableaux de maillage.
/// </summary>
internal static class FarHeightBaker
{
    public const string FileName = "far_height.bin";
    public const int Version = 1;
    public const int HeaderBytes = 32;
    public const float Empty = -30000f;

    private const float MarginMeters = 50f;
    private const int MaxCells = 4096;
    private const float MaxHeightMeters = 150f;
    private const float MaxSpanMeters = 2500f;

    private sealed record Surface(Vector3[] Vertices, int[]? Indices);

    /// <summary>Cuit la grille de <paramref name="root"/>, l'écrit dans <paramref name="outputPath"/> et, si donné, un contrôle visuel PNG ; <paramref name="skipSubtree"/> écarte des sous-arbres entiers (voitures).</summary>
    public static FarHeightResult Bake(Node root, string outputPath, string? pngPath, Func<Node, bool>? skipSubtree = null)
    {
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        List<Surface> surfaces = [];
        int excluded = 0;
        Vector3 min = new(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
        Stack<Node> pending = new();
        pending.Push(root);
        while (pending.Count > 0)
        {
            Node node = pending.Pop();
            if (skipSubtree?.Invoke(node) == true) continue;
            foreach (Node child in node.GetChildren()) pending.Push(child);
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            if (!IsRetained(instance)) { excluded++; continue; }
            Transform3D toWorld = instance.GlobalTransform;
            bool any = false;
            for (int index = 0; index < mesh.GetSurfaceCount(); index++)
            {
                if (instance.GetActiveMaterial(index) is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Alpha }) continue;
                if (mesh is ArrayMesh array && array.SurfaceGetPrimitiveType(index) != Mesh.PrimitiveType.Triangles) continue;
                global::Godot.Collections.Array arrays = mesh.SurfaceGetArrays(index);
                Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if (vertices.Length < 3) continue;
                for (int v = 0; v < vertices.Length; v++)
                {
                    Vector3 world = toWorld * vertices[v];
                    vertices[v] = world;
                    min = min.Min(world);
                    max = max.Max(world);
                }
                int[] indices = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? [] : arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                surfaces.Add(new Surface(vertices, indices.Length == 0 ? null : indices));
                any = true;
            }
            if (!any) excluded++;
        }
        if (surfaces.Count == 0) throw new InvalidOperationException("Aucun maillage retenu : champ de hauteur vide.");

        float originX = min.X - MarginMeters, originZ = min.Z - MarginMeters;
        float spanX = max.X - min.X + 2f * MarginMeters, spanZ = max.Z - min.Z + 2f * MarginMeters;
        float cell = MathF.Max(1f, MathF.Max(spanX, spanZ) / MaxCells);
        int width = (int)MathF.Ceiling(spanX / cell), height = (int)MathF.Ceiling(spanZ / cell);
        float[] grid = new float[width * height];
        Array.Fill(grid, Empty);

        int triangles = 0;
        foreach (Surface surface in surfaces)
        {
            Vector3[] v = surface.Vertices;
            int count = (surface.Indices?.Length ?? v.Length) / 3;
            for (int t = 0; t < count; t++)
            {
                int a = surface.Indices is { } ix ? ix[3 * t] : 3 * t;
                int b = surface.Indices is { } iy ? iy[3 * t + 1] : 3 * t + 1;
                int c = surface.Indices is { } iz ? iz[3 * t + 2] : 3 * t + 2;
                Triangle(grid, width, height, originX, originZ, cell, v[a], v[b], v[c]);
            }
            triangles += count;
        }
        surfaces.Clear();

        float baseY = float.MaxValue, maxY = float.MinValue;
        foreach (float value in grid)
        {
            if (value <= Empty) continue;
            baseY = MathF.Min(baseY, value);
            maxY = MathF.Max(maxY, value);
        }
        if (baseY == float.MaxValue) throw new InvalidOperationException("Aucune cellule remplie.");

        using (MemoryStream stream = new())
        using (BinaryWriter writer = new(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("RGFH"));
            writer.Write(Version);
            writer.Write(width);
            writer.Write(height);
            writer.Write(originX);
            writer.Write(originZ);
            writer.Write(cell);
            writer.Write(baseY);
            foreach (float value in grid)
                writer.Write(BitConverter.HalfToUInt16Bits(value <= Empty ? (Half)Empty : (Half)(value - baseY)));
            writer.Flush();
            using FileAccess? file = FileAccess.Open(outputPath, FileAccess.ModeFlags.Write);
            if (file is null || !file.StoreBuffer(stream.ToArray())) throw new IOException($"Impossible d'enregistrer {outputPath}");
        }
        if (pngPath is not null) WritePreview(grid, width, height, baseY, maxY, pngPath);
        clock.Stop();
        return new FarHeightResult(width, height, originX, originZ, cell, baseY, maxY, triangles, excluded, clock.Elapsed.TotalSeconds);
    }

    /// <summary>
    /// Relit le fichier : en-tête, taille (32 + 2·W·H octets) et hauteur de la cellule contenant (x, z), qui doit valoir <paramref name="expectedY"/> à ±0,3 m
    /// (plus haut est admis : un pont peut passer au-dessus). Retourne null si tout va bien, sinon le message d'échec.
    /// </summary>
    public static string? Verify(string path, float x, float z, float expectedY, out string detail)
    {
        detail = "";
        byte[] bytes = FileAccess.GetFileAsBytes(path);
        if (bytes.Length < HeaderBytes || Encoding.ASCII.GetString(bytes, 0, 4) != "RGFH") return "en-tête invalide (RGFH attendu)";
        if (BitConverter.ToInt32(bytes, 4) != Version) return $"version {BitConverter.ToInt32(bytes, 4)} au lieu de {Version}";
        int width = BitConverter.ToInt32(bytes, 8), height = BitConverter.ToInt32(bytes, 12);
        float originX = BitConverter.ToSingle(bytes, 16), originZ = BitConverter.ToSingle(bytes, 20);
        float cell = BitConverter.ToSingle(bytes, 24), baseY = BitConverter.ToSingle(bytes, 28);
        long expectedLength = HeaderBytes + 2L * width * height;
        if (bytes.Length != expectedLength) return $"taille {bytes.Length} octets au lieu de {expectedLength}";
        int i = (int)MathF.Floor((x - originX) / cell), j = (int)MathF.Floor((z - originZ) / cell);
        if (i < 0 || j < 0 || i >= width || j >= height) return $"station de départ hors de la grille ({i}, {j})";
        float stored = (float)BitConverter.UInt16BitsToHalf(BitConverter.ToUInt16(bytes, HeaderBytes + 2 * (j * width + i)));
        if (stored < -1000f) return $"cellule vide au centre de la route ({i}, {j})";
        float value = stored + baseY;
        detail = string.Create(CultureInfo.InvariantCulture, $"hauteur au départ {value:0.00} m, route {expectedY:0.00} m");
        if (value < expectedY - 0.3f) return $"hauteur au départ {value:0.00} m sous la route ({expectedY:0.00} m)";
        if (value > expectedY + 0.3f) detail += " (au-dessus : pont ou objet)";
        return null;
    }

    private static bool IsRetained(MeshInstance3D instance)
    {
        if (instance.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off) return false;
        if ((instance.Layers & 1u) == 0) return false;
        if (!instance.IsVisibleInTree()) return false;
        Aabb world = instance.GlobalTransform * instance.GetAabb();
        return world.Size.Y <= MaxHeightMeters && world.Size.X <= MaxSpanMeters && world.Size.Z <= MaxSpanMeters;
    }

    /// <summary>Test barycentrique au centre des cellules ; un triangle sans cellule couverte, ou plus petit qu'une cellule, écrit ses arêtes (donc ses sommets).</summary>
    private static void Triangle(float[] grid, int width, int height, float originX, float originZ, float cell, Vector3 a, Vector3 b, Vector3 c)
    {
        float ax = (a.X - originX) / cell, az = (a.Z - originZ) / cell;
        float bx = (b.X - originX) / cell, bz = (b.Z - originZ) / cell;
        float cx = (c.X - originX) / cell, cz = (c.Z - originZ) / cell;
        float determinant = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
        int hits = 0;
        if (MathF.Abs(determinant) > 1e-9f)
        {
            int i0 = Math.Max(0, (int)MathF.Floor(MathF.Min(ax, MathF.Min(bx, cx))));
            int i1 = Math.Min(width - 1, (int)MathF.Floor(MathF.Max(ax, MathF.Max(bx, cx))));
            int j0 = Math.Max(0, (int)MathF.Floor(MathF.Min(az, MathF.Min(bz, cz))));
            int j1 = Math.Min(height - 1, (int)MathF.Floor(MathF.Max(az, MathF.Max(bz, cz))));
            const float tolerance = -1e-5f;
            for (int j = j0; j <= j1; j++)
            {
                float pz = j + 0.5f;
                for (int i = i0; i <= i1; i++)
                {
                    float px = i + 0.5f;
                    float l1 = ((bz - cz) * (px - cx) + (cx - bx) * (pz - cz)) / determinant;
                    float l2 = ((cz - az) * (px - cx) + (ax - cx) * (pz - cz)) / determinant;
                    float l3 = 1f - l1 - l2;
                    if (l1 < tolerance || l2 < tolerance || l3 < tolerance) continue;
                    float y = l1 * a.Y + l2 * b.Y + l3 * c.Y;
                    int cellIndex = j * width + i;
                    if (y > grid[cellIndex]) grid[cellIndex] = y;
                    hits++;
                }
            }
        }
        if (hits == 0 || MathF.Abs(determinant) < 4f)
        {
            Line(grid, width, height, ax, az, a.Y, bx, bz, b.Y);
            Line(grid, width, height, bx, bz, b.Y, cx, cz, c.Y);
            Line(grid, width, height, cx, cz, c.Y, ax, az, a.Y);
        }
    }

    private static void Line(float[] grid, int width, int height, float x0, float z0, float y0, float x1, float z1, float y1)
    {
        int steps = (int)MathF.Ceiling(MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(z1 - z0)) * 2f) + 1;
        for (int k = 0; k <= steps; k++)
        {
            float t = (float)k / steps;
            int i = (int)MathF.Floor(x0 + (x1 - x0) * t), j = (int)MathF.Floor(z0 + (z1 - z0) * t);
            if (i < 0 || j < 0 || i >= width || j >= height) continue;
            float y = y0 + (y1 - y0) * t;
            int cellIndex = j * width + i;
            if (y > grid[cellIndex]) grid[cellIndex] = y;
        }
    }

    /// <summary>
    /// Contrôle visuel : gris entre le minimum et le 99,5e centile des cellules remplies (quelques objets très hauts, un ballon par exemple,
    /// écraseraient sinon tout le relief), cellules vides en noir (ligne = Z croissant vers le bas).
    /// </summary>
    private static void WritePreview(float[] grid, int width, int height, float baseY, float maxY, string pngPath)
    {
        const int bins = 4096;
        int[] histogram = new int[bins];
        float span = MathF.Max(maxY - baseY, 1e-3f);
        long filled = 0;
        foreach (float value in grid)
        {
            if (value <= Empty) continue;
            histogram[Math.Min(bins - 1, (int)((value - baseY) / span * (bins - 1)))]++;
            filled++;
        }
        long running = 0;
        int bin = 0;
        while (bin < bins - 1 && running + histogram[bin] < (long)(0.995 * filled)) running += histogram[bin++];
        float range = MathF.Max((bin + 1f) / bins * span, 1e-3f);
        byte[] pixels = new byte[grid.Length];
        for (int n = 0; n < grid.Length; n++)
            pixels[n] = grid[n] <= Empty ? (byte)0 : (byte)(20 + 235f * MathF.Min(1f, (grid[n] - baseY) / range));
        DirAccess.MakeDirRecursiveAbsolute(Path.GetDirectoryName(pngPath)!);
        using Image image = Image.CreateFromData(width, height, false, Image.Format.L8, pixels);
        if (image.SavePng(pngPath) != Error.Ok) throw new IOException($"Impossible d'enregistrer {pngPath}");
    }
}
