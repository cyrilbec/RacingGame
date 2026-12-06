using System.Text.Json;
using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Rubans d'habillage de la chaussée (ribbons.json, contrat-rubans) : joints de dalles, réparations d'enrobé, taches d'huile, traces, plaques et grilles, marquages usés.
/// Un maillage par (kind, cellule de 100 m), 2 mm au-dessus du sol, sans ombre portée ; fondu entre 120 et 150 m (Ultra : 200 à 250 m).
/// Sans fichier : aucun nœud.
/// </summary>
internal sealed partial class RoadRibbons : Node3D
{
    internal const string FileName = "ribbons.json";
    private const string ShaderPath = "res://Track/RoadRibbons.gdshader";
    private const float CellMeters = 100f, Lift = 0.002f, MinJointMesh = 0.12f, MaxPoint = 1.0f;
    /// <summary>Un ruban dont deux points consécutifs sont plus loin que cela est coupé (trou de maillage) : le contrat limite le pas à 1 m.</summary>
    private static readonly string[] KindNames = ["joint", "patch", "stain", "skid", "manhole", "crosswalk"];

    private readonly Dictionary<string, int> _counts = [];
    private readonly Dictionary<string, ShaderMaterial> _materials = [];
    private int _meshCount;

    /// <summary>Nombre de rubans posés, tous types.</summary>
    internal int RibbonCount { get; private set; }

    internal RoadRibbons() => Name = "RoadRibbons";

    /// <summary>Sans ribbons.json : null et aucun effet. Appelé après les objets de bord de piste.</summary>
    public static RoadRibbons? TryAttach(Node3D visual, string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!global::Godot.FileAccess.FileExists(path)) return null;
        JsonElement root;
        try
        {
            using global::Godot.FileAccess file = global::Godot.FileAccess.Open(path, global::Godot.FileAccess.ModeFlags.Read);
            root = JsonDocument.Parse(file.GetAsText()).RootElement.Clone();
        }
        catch (JsonException ex)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
            return null;
        }
        RoadRibbons ribbons = new();
        ribbons.Build(root.GetProperty("ribbons"));
        visual.AddChild(ribbons);
        GD.Print($"RUBANS {packageDirectory.TrimEnd('/').GetFile()} total={ribbons.RibbonCount} {string.Join(' ', ribbons._counts.OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}"))} noeuds={ribbons._meshCount}");
        return ribbons;
    }

    private sealed class CellBuffers
    {
        public readonly List<Vector3> Vertices = [];
        public readonly List<Vector3> Normals = [];
        public readonly List<float> Tangents = [];
        public readonly List<Color> Colors = [];
        public readonly List<Vector2> Uvs = [];
        public readonly List<Vector2> Uvs2 = [];
        public readonly List<float> Custom = [];
        public readonly List<int> Indices = [];
    }

    private void Build(JsonElement ribbons)
    {
        Dictionary<(string Kind, int Cx, int Cz), CellBuffers> cells = [];
        float roadLength = 0f;
        foreach (JsonElement item in ribbons.EnumerateArray())
        {
            string kind = item.GetProperty("kind").GetString() ?? "";
            int kindId = Array.IndexOf(KindNames, kind);
            JsonElement pointsJson = item.GetProperty("points");
            int count = pointsJson.GetArrayLength();
            if (kindId < 0 || count < 2) continue;
            Vector3[] points = new Vector3[count];
            int index = 0;
            foreach (JsonElement p in pointsJson.EnumerateArray()) points[index++] = new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle());
            float width = item.GetProperty("widthMeters").GetSingle();
            float opacity = item.TryGetProperty("opacity", out JsonElement o) ? o.GetSingle() : 1f;
            Vector2[]? road = null;
            if (item.TryGetProperty("road", out JsonElement roadJson) && roadJson.GetArrayLength() == count)
            {
                road = new Vector2[count];
                index = 0;
                foreach (JsonElement r in roadJson.EnumerateArray()) road[index++] = new Vector2(r[0].GetSingle(), r[1].GetSingle());
                roadLength = Math.Max(roadLength, road.Max(r => r.X));
            }
            var key = (kind, (int)MathF.Floor(points[0].X / CellMeters), (int)MathF.Floor(points[0].Z / CellMeters));
            if (!cells.TryGetValue(key, out CellBuffers? buffers)) cells[key] = buffers = new CellBuffers();
            float seed = (RibbonCount * 0.6180339f % 1f) * 97f;
            AddRibbon(buffers, kindId, points, road, width, opacity, seed, roadLength);
            RibbonCount++;
            _counts[kind] = _counts.GetValueOrDefault(kind) + 1;
        }

        bool ultra = RenderQualitySettings.Current == RenderQuality.Ultra;
        Vector2 fade = ultra ? new Vector2(200f, 250f) : new Vector2(120f, 150f);
        foreach (((string kind, int cx, int cz), CellBuffers b) in cells)
        {
            Vector3 origin = new((cx + 0.5f) * CellMeters, 0f, (cz + 0.5f) * CellMeters);
            Vector3[] vertices = b.Vertices.Select(v => v - origin).ToArray();
            global::Godot.Collections.Array arrays = [];
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = b.Normals.ToArray();
            arrays[(int)Mesh.ArrayType.Tangent] = b.Tangents.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = b.Colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = b.Uvs.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = b.Uvs2.ToArray();
            arrays[(int)Mesh.ArrayType.Custom0] = b.Custom.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = b.Indices.ToArray();
            ArrayMesh mesh = new();
            const Mesh.ArrayFormat custom0 = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, custom0);
            mesh.CustomAabb = new Aabb(new Vector3(-CellMeters, -50f, -CellMeters), new Vector3(2 * CellMeters, 100f, 2 * CellMeters));
            mesh.SurfaceSetMaterial(0, Material(kind, fade));
            AddChild(new MeshInstance3D
            {
                Name = $"{kind}_{cx}_{cz}", Mesh = mesh, Position = origin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = fade.Y, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled
            });
            _meshCount++;
        }
    }

    private ShaderMaterial Material(string kind, Vector2 fade)
    {
        if (_materials.TryGetValue(kind, out ShaderMaterial? material)) return material;
        material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath), ResourceName = $"ribbon_{kind}", RenderPriority = 1 };
        material.SetShaderParameter("ribbon_kind", Array.IndexOf(KindNames, kind));
        material.SetShaderParameter("fade_range", fade);
        return _materials[kind] = material;
    }

    private static void AddRibbon(CellBuffers b, int kindId, Vector3[] points, Vector2[]? road, float width, float opacity, float seed, float roadLength)
    {
        // Les joints sont dessinés sur un maillage plus large que leur creux : l'arête écaillée déborde du mastic.
        float meshWidth = kindId == 0 ? Math.Max(width, MinJointMesh) : width;
        float half = meshWidth * 0.5f;
        float[] along = new float[points.Length];
        for (int i = 1; i < points.Length; i++) along[i] = along[i - 1] + points[i].DistanceTo(points[i - 1]);
        float total = Math.Max(along[^1], 1e-3f);
        int first = b.Vertices.Count;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 t = (points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(i - 1, 0)]);
            Vector3 across = new Vector3(t.Z, 0f, -t.X);
            across = across.LengthSquared() < 1e-10f ? Vector3.Right : across.Normalized();
            Vector2 uv2 = road is null ? new Vector2(0f, 1000f) : road[i];
            if (road is not null && roadLength > 0f && Math.Abs(road[i].X - road[0].X) > roadLength * 0.5f) uv2 = new Vector2(0f, 1000f);
            for (int side = 0; side < 2; side++)
            {
                Vector3 p = points[i] + across * (side == 0 ? -half : half) + Vector3.Up * Lift;
                b.Vertices.Add(p);
                b.Normals.Add(Vector3.Up);
                b.Tangents.AddRange([across.X, across.Y, across.Z, 1f]);
                b.Colors.Add(new Color(opacity, 0f, 0f, 1f));
                b.Uvs.Add(new Vector2(side, along[i] / total));
                b.Uvs2.Add(uv2);
                b.Custom.AddRange([total, meshWidth, seed, width]);
            }
        }
        for (int i = 0; i < points.Length - 1; i++)
        {
            int a = first + i * 2;
            b.Indices.AddRange([a, a + 1, a + 2, a + 1, a + 3, a + 2]);
        }
    }

    /// <summary>Comptes par type et nombre de maillages, pour <c>verify_ribbons.gd</c>.</summary>
    public global::Godot.Collections.Dictionary Stats()
    {
        global::Godot.Collections.Dictionary stats = new() { ["rubans"] = RibbonCount, ["noeuds"] = _meshCount };
        foreach ((string kind, int n) in _counts) stats[kind] = n;
        return stats;
    }
}
