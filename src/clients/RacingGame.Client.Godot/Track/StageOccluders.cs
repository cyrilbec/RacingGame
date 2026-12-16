using System.Text.RegularExpressions;
using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Occulteurs du décor : Godot ne dessine pas les objets entièrement cachés derrière eux. Seuls servent les maillages fixes,
/// opaques et assez grands (relief, bâtiments, tribunes), avec leurs triangles exacts : rien de visible ne peut être écarté à
/// tort. Les surfaces découpées (feuillages, grillages), transparentes ou déplacées par leur shader sont ignorées.
/// Chaque occulteur est enfant de son maillage : il en suit la position et la visibilité.
/// </summary>
internal static partial class StageOccluders
{
    private const float MinHeightM = 2.5f, MinWidthM = 8f;
    internal const string NodeName = "Occulteur";

    private static readonly Dictionary<Shader, bool> OpaqueShaders = [];

    /// <summary>Pose les occulteurs et retourne leur nombre.</summary>
    public static int Attach(Node3D visual)
    {
        int count = 0, triangles = 0;
        foreach (MeshInstance3D instance in Candidates(visual).ToList())
        {
            if (instance.Mesh is not ArrayMesh mesh) continue;
            Vector3 size = (instance.Transform.Basis * mesh.GetAabb().Size).Abs();
            if (size.Y < MinHeightM || MathF.Max(size.X, size.Z) < MinWidthM) continue;

            List<Vector3> vertices = [];
            List<int> indices = [];
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                if (mesh.SurfaceGetPrimitiveType(s) != Mesh.PrimitiveType.Triangles) continue;
                if (!IsOpaque(instance.MaterialOverride ?? instance.GetSurfaceOverrideMaterial(s) ?? mesh.SurfaceGetMaterial(s))) continue;
                global::Godot.Collections.Array arrays = mesh.SurfaceGetArrays(s);
                Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                int first = vertices.Count;
                vertices.AddRange(points);
                if (order.Length > 0)
                    foreach (int i in order) indices.Add(first + i);
                else
                    for (int i = 0; i < points.Length; i++) indices.Add(first + i);
            }
            if (indices.Count < 3) continue;

            ArrayOccluder3D occluder = new();
            occluder.SetArrays([.. vertices], [.. indices]);
            instance.AddChild(new OccluderInstance3D { Name = NodeName, Occluder = occluder });
            count++;
            triangles += indices.Count / 3;
        }
        GD.Print($"OCCULTEURS nombre={count} triangles={triangles}");
        return count;
    }

    /// <summary>Maillages visibles et affichés à toute distance ; les arbres et les objets de bord de piste sont à part.</summary>
    private static IEnumerable<MeshInstance3D> Candidates(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is VegetationField or TracksideField || child is Node3D { Visible: false }) continue;
            if (child is MeshInstance3D { VisibilityRangeBegin: 0f, VisibilityRangeEnd: 0f, Transparency: 0f, Skin: null } mesh) yield return mesh;
            foreach (MeshInstance3D nested in Candidates(child)) yield return nested;
        }
    }

    private static bool IsOpaque(Material? material) => material switch
    {
        BaseMaterial3D b => b.Transparency == BaseMaterial3D.TransparencyEnum.Disabled && !b.Grow
            && b.BillboardMode == BaseMaterial3D.BillboardModeEnum.Disabled,
        ShaderMaterial { Shader: { } shader } => IsOpaque(shader),
        _ => false
    };

    private static bool IsOpaque(Shader shader)
    {
        if (!OpaqueShaders.TryGetValue(shader, out bool opaque))
            OpaqueShaders[shader] = opaque = !CutsOrMoves().IsMatch(Expand(shader.Code, []));
        return opaque;
    }

    /// <summary>Code du shader suivi de celui de ses inclusions.</summary>
    private static string Expand(string code, HashSet<string> seen)
    {
        string all = Comments().Replace(code, static m => m.Value[0] == '"' ? m.Value : "");
        foreach (Match include in Includes().Matches(all))
        {
            string path = include.Groups[1].Value;
            if (seen.Add(path) && GD.Load<ShaderInclude>(path) is { } file) all += "\n" + Expand(file.Code, seen);
        }
        return all;
    }

    // Écriture de la transparence, abandon de pixel ou déplacement de sommet.
    [GeneratedRegex(@"\bdiscard\b|\bALPHA(_SCISSOR_THRESHOLD|_HASH_SCALE)?\s*[-+*/]?=[^=]|\b(VERTEX|POSITION)(\.[xyz]+)?\s*[-+*/]?=[^=]")]
    private static partial Regex CutsOrMoves();

    // Les chaînes sont reconnues pour être conservées : « res://… » ne doit pas être pris pour un début de commentaire.
    [GeneratedRegex("\"[^\"\\n]*\"|//[^\\n]*|/\\*.*?\\*/", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex("#include\\s+\"([^\"]+)\"")]
    private static partial Regex Includes();
}
