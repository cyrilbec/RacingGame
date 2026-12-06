using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>Ancrage du vent sur les cartes AC : hauteur au-dessus du pied et hauteur de la composante connexe.</summary>
internal static partial class StageMaterials
{
    /// <summary>Couche écrite par maillage reconstruit et par surface : 0 = UV2, 1 = CUSTOM0 (UV2 déjà utilisée).</summary>
    private static readonly Dictionary<ArrayMesh, Dictionary<int, int>> FoliageSlots = [];

    /// <summary>
    /// Copie <paramref name="source"/> en écrivant, pour les surfaces choisies, (y - pied, hauteur) de leur composante connexe
    /// (sommets partagés ou confondus au millimètre). Fait une fois au chargement, aucun coût par image.
    /// </summary>
    private static ArrayMesh AnchoredMesh(Mesh source, IEnumerable<int> chosen)
    {
        HashSet<int> wanted = [.. chosen];
        ArrayMesh result = new() { ResourceName = source.ResourceName };
        Dictionary<int, int> slots = [];
        for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
        {
            global::Godot.Collections.Array arrays = source.SurfaceGetArrays(surface);
            Mesh.ArrayFormat flags = 0;
            if (wanted.Contains(surface))
            {
                Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Variant indexVariant = arrays[(int)Mesh.ArrayType.Index];
                int[]? indices = indexVariant.VariantType == Variant.Type.Nil ? null : indexVariant.AsInt32Array();
                Vector2[] anchor = ComponentHeights(vertices, indices);
                Variant uv2 = arrays[(int)Mesh.ArrayType.TexUV2];
                if (uv2.VariantType == Variant.Type.Nil || uv2.AsVector2Array().Length == 0)
                {
                    arrays[(int)Mesh.ArrayType.TexUV2] = anchor;
                    slots[surface] = 0;
                }
                else
                {
                    float[] custom = new float[anchor.Length * 2];
                    for (int i = 0; i < anchor.Length; i++) { custom[2 * i] = anchor[i].X; custom[2 * i + 1] = anchor[i].Y; }
                    arrays[(int)Mesh.ArrayType.Custom0] = custom;
                    flags = (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
                    slots[surface] = 1;
                }
            }
            result.AddSurfaceFromArrays((source as ArrayMesh)?.SurfaceGetPrimitiveType(surface) ?? Mesh.PrimitiveType.Triangles, arrays, null, null, flags);
            result.SurfaceSetMaterial(surface, source.SurfaceGetMaterial(surface));
        }
        FoliageSlots[result] = slots;
        return result;
    }

    /// <summary>Par sommet : (hauteur au-dessus du pied de sa composante, hauteur de la composante).</summary>
    private static Vector2[] ComponentHeights(Vector3[] vertices, int[]? indices)
    {
        int[] parent = new int[vertices.Length];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[b] = a; }

        Dictionary<(int, int, int), int> seen = [];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = vertices[i];
            (int, int, int) cell = ((int)MathF.Round(v.X * 1000f), (int)MathF.Round(v.Y * 1000f), (int)MathF.Round(v.Z * 1000f));
            if (seen.TryGetValue(cell, out int first)) Union(first, i); else seen[cell] = i;
        }
        int count = indices?.Length ?? vertices.Length;
        for (int t = 0; t + 2 < count; t += 3)
        {
            int a = indices?[t] ?? t, b = indices?[t + 1] ?? t + 1, c = indices?[t + 2] ?? t + 2;
            Union(a, b); Union(a, c);
        }
        float[] low = new float[vertices.Length], high = new float[vertices.Length];
        Array.Fill(low, float.MaxValue);
        Array.Fill(high, float.MinValue);
        for (int i = 0; i < vertices.Length; i++)
        {
            int root = Find(i);
            low[root] = MathF.Min(low[root], vertices[i].Y);
            high[root] = MathF.Max(high[root], vertices[i].Y);
        }
        Vector2[] result = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            int root = Find(i);
            result[i] = new Vector2(vertices[i].Y - low[root], high[root] - low[root]);
        }
        return result;
    }
}
