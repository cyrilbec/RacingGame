using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Nœud de <c>model.tscn</c>, transformation locale en repère Godot (colonnes X, Y, Z puis origine).</summary>
public readonly record struct TscnNode(string Name, string Path, string? Parent, Matrix4x4 Local, bool Placed, IReadOnlyList<string> Groups);

public sealed record TscnScene(string RootName, IReadOnlyDictionary<string, string> RootAttributes, IReadOnlyList<TscnNode> Nodes);

/// <summary>Lecteur de <c>model.tscn</c> (Unreal <c>RacingTscn::Read</c>) : sections <c>[node]</c>, <c>position</c> et <c>transform</c>.</summary>
public sealed class TscnReader
{
    public static TscnScene Read(string text)
    {
        string rootName = "";
        Dictionary<string, string> rootAttributes = [];
        List<TscnNode> nodes = [];
        Dictionary<string, int> index = [];
        string current = "";
        bool root = false;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith('['))
            {
                bool isNode = line.StartsWith("[node ", StringComparison.Ordinal) && Attribute(line, " name=\"") is not null;
                string? name = isNode ? Attribute(line, " name=\"") : null;
                string? parent = isNode ? Attribute(line, " parent=\"") : null;
                root = isNode && parent is null;
                if (root) rootName = name!;
                current = parent is null ? "" : parent == "." ? name! : parent + "/" + name;
                if (current.Length > 0)
                {
                    index[current] = nodes.Count;
                    nodes.Add(new TscnNode(name!, current, parent == "." ? "" : parent, Matrix4x4.Identity, false, Groups(line)));
                }
                continue;
            }
            if (root)
            {
                int equals = line.IndexOf('=');
                if (equals > 0) rootAttributes[line[..equals].Trim()] = line[(equals + 1)..].Trim();
            }
            if (current.Length == 0) continue;
            double[] v = Numbers(line);
            int i = index[current];
            if (line.StartsWith("position = Vector3(", StringComparison.Ordinal) && v.Length == 3)
                nodes[i] = nodes[i] with { Local = new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, (float)v[0], (float)v[1], (float)v[2], 1), Placed = true };
            else if (line.StartsWith("transform = Transform3D(", StringComparison.Ordinal) && v.Length == 12)
                // Godot écrit la base ligne par ligne : les images des axes sont les colonnes.
                nodes[i] = nodes[i] with
                {
                    Local = new Matrix4x4((float)v[0], (float)v[3], (float)v[6], 0, (float)v[1], (float)v[4], (float)v[7], 0,
                        (float)v[2], (float)v[5], (float)v[8], 0, (float)v[9], (float)v[10], (float)v[11], 1),
                    Placed = true
                };
        }
        return new TscnScene(rootName, rootAttributes, nodes);
    }

    private static string? Attribute(string line, string key)
    {
        int at = line.IndexOf(key, StringComparison.Ordinal);
        if (at < 0) return null;
        int start = at + key.Length;
        int end = line.IndexOf('"', start);
        return end < 0 ? null : line[start..end];
    }

    private static string[] Groups(string line)
    {
        int at = line.IndexOf("groups=[", StringComparison.Ordinal);
        if (at < 0) return [];
        int start = at + "groups=[".Length;
        int end = line.IndexOf(']', start);
        if (end < 0) return [];
        return [.. line[start..end].Split(',').Select(g => g.Trim().Trim('"')).Where(g => g.Length > 0)];
    }

    private static double[] Numbers(string line)
    {
        int open = line.IndexOf('(');
        int close = line.LastIndexOf(')');
        if (open < 0 || close <= open) return [];
        return [.. line[(open + 1)..close].Split(',').Select(part =>
            double.TryParse(part.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : 0.0)];
    }
}

/// <summary>Réglages de la peinture (<c>visual.paint</c>).</summary>
public readonly record struct VehiclePaintLook(float FlakeAmount, Vector3 FlipColor, float FlipAmount, float Clearcoat);

/// <summary>Description statique d'un véhicule : nœuds de <c>model.tscn</c> (repère ISO, mètres) et réglages visuels du manifeste.</summary>
public sealed class VehicleSceneDescription
{
    private static readonly string[] WheelNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];

    public required Vector3 DriverEyeMeters { get; init; }
    public required Vector3 SteeringPivotMeters { get; init; }
    /// <summary>Noms des quatre nœuds de roue : avant gauche, avant droite, arrière gauche, arrière droite.</summary>
    public required IReadOnlyList<string> WheelNodes { get; init; }
    public required IReadOnlyList<string> Groups { get; init; }
    public required IReadOnlyDictionary<string, string[]> PaintRoles { get; init; }
    public required VehiclePaintLook SurfaceSettings { get; init; }

    public static VehicleSceneDescription Describe(IContentStore store, string vehicleId)
    {
        string manifestPath = $"{VehicleCatalog.Root}/{vehicleId}/vehicle.json";
        var (_, modelPath) = VehicleCatalog.ReadManifest(store, manifestPath);
        TscnScene scene;
        using (Stream stream = store.OpenRead(modelPath))
        using (StreamReader reader = new(stream)) scene = TscnReader.Read(reader.ReadToEnd());

        Vector3 Position(string name) => scene.Nodes.FirstOrDefault(n => n.Path == name && n.Placed) is { Placed: true } node
            ? SceneJson.ToIso(node.Local.Translation) : Vector3.Zero;

        Dictionary<string, string[]> roles = [];
        VehiclePaintLook paint = new(0.6f, Vector3.One, 0f, 1f);
        using (Stream stream = store.OpenRead(manifestPath))
        using (JsonDocument document = JsonDocument.Parse(stream))
            if (document.RootElement.TryGetProperty("visual", out JsonElement visual))
            {
                if (visual.TryGetProperty("materials", out JsonElement materials))
                    foreach (JsonProperty role in materials.EnumerateObject())
                        roles[role.Name] = [.. role.Value.EnumerateArray().Select(item => item.GetString() ?? "")];
                if (visual.TryGetProperty("paint", out JsonElement block))
                {
                    Vector3 flip = Vector3.One;
                    if (block.TryGetProperty("flipColor", out JsonElement color) && color.GetArrayLength() == 3)
                        flip = new Vector3(color[0].GetSingle(), color[1].GetSingle(), color[2].GetSingle());
                    paint = new VehiclePaintLook(
                        block.TryGetProperty("flakeAmount", out JsonElement flake) ? flake.GetSingle() : paint.FlakeAmount, flip,
                        block.TryGetProperty("flipAmount", out JsonElement amount) ? amount.GetSingle() : 0f,
                        block.TryGetProperty("clearcoat", out JsonElement coat) ? coat.GetSingle() : 1f);
                }
            }

        return new VehicleSceneDescription
        {
            DriverEyeMeters = Position("DriverEye"),
            SteeringPivotMeters = Position("SteeringWheel"),
            WheelNodes = WheelNames,
            Groups = [.. scene.Nodes.SelectMany(n => n.Groups).Distinct(StringComparer.Ordinal)],
            PaintRoles = roles,
            SurfaceSettings = paint,
        };
    }
}
