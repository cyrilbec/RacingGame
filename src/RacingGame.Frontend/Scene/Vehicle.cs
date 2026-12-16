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

/// <summary>
/// Nœud de <c>model.tscn</c> sous la racine, par chemin (« DriverEye », « Asset/Body/WiperPivot »). Transformation locale <b>telle qu'écrite
/// dans le fichier</b> : repère Godot du parent, donc repère glTF du GLB sous « Asset », mètres, sans changement de repère. Les trois axes sont
/// les images de X, Y, Z (colonnes de <c>Transform3D</c>) ; un nœud à <c>position</c> seule a les axes identité. <c>Placed</c> : une ligne
/// <c>position</c> ou <c>transform</c> a été lue.
/// </summary>
public readonly record struct VehicleNode(string Path, bool Placed, Vector3 AxisX, Vector3 AxisY, Vector3 AxisZ, Vector3 Origin);

/// <summary>Réglages de la peinture (<c>visual.paint</c>).</summary>
public readonly record struct VehiclePaintLook(float FlakeAmount, Vector3 FlipColor, float FlipAmount, float Clearcoat);

/// <summary>Peluche du rétroviseur (<c>visual.keychain</c>) : activée si la clé ne la désactive pas et nomme un modèle (chemin relatif au dossier de la voiture).</summary>
public readonly record struct VehicleKeychainLook(bool Enabled, string? Model);

/// <summary>Déformation des pneus (<c>visual.tireDeformation</c>) : activée si la clé ne la désactive pas et nomme les quatre pneus (avant gauche, avant droit, arrière gauche, arrière droit ; chemins relatifs au groupe de roue).</summary>
public readonly record struct VehicleTireDeformationLook(bool Enabled, IReadOnlyList<string?>? TireMeshes);

/// <summary>Description statique d'un véhicule : nœuds de <c>model.tscn</c> (repère ISO, mètres) et réglages visuels du manifeste.</summary>
/// <summary>Ancre de feu : nom du nœud de <c>model.tscn</c> et position ISO (zéro si le nœud manque).</summary>
public readonly record struct LampAnchor(string Name, Vector3 PositionMeters);

public sealed record HeadlightsLook(IReadOnlyList<LampAnchor> Anchors, float Candela, float InnerConeDeg, float OuterConeDeg, float PitchDownDeg, float ColorK, IReadOnlyList<string> Lens)
{
    /// <summary>Couleur RVB linéaire (0 à 1) de <see cref="ColorK"/>.</summary>
    public System.Numerics.Vector3 Color => ColorTemperature.ToLinear(ColorK);
}

public sealed record TailLampsLook(IReadOnlyList<LampAnchor> Anchors, IReadOnlyList<string> Lens, float LuminanceNits, float BrakeLuminanceNits, Vector3 Color);

public sealed record RainLampLook(IReadOnlyList<LampAnchor> Anchors, IReadOnlyList<string> Lens, float LuminanceNits);

/// <summary>Bloc <c>lamps</c> de <c>vehicle.json</c> (contrat-feux-voitures.md) ; absent : aucun feu de nuit.</summary>
public sealed record VehicleLampsLook(HeadlightsLook? Headlights, TailLampsLook? Tail, RainLampLook? Rain, float DashboardNightDim);

/// <summary>Une livrée du manifeste : identifiant et texture, chemin relatif au contenu (<c>vehicles/&lt;id&gt;/liveries/…</c>).</summary>
public readonly record struct VehicleLiveryLook(string Id, string TexturePath);

/// <summary>
/// Bloc <c>visual.liveries</c> : matériau glTF dont la texture de base est remplacée, livrée par défaut, livrée choisie pour la partie
/// (la défaut sans choix valide) et catalogue complet (l'import Unreal a besoin de toutes les textures).
/// </summary>
public sealed record VehicleLiveriesLook(string Material, string Default, string Selected, IReadOnlyList<VehicleLiveryLook> Items);

public sealed class VehicleSceneDescription
{
    private static readonly string[] WheelNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];

    public required Vector3 DriverEyeMeters { get; init; }
    public required Vector3 SteeringPivotMeters { get; init; }
    /// <summary>Clé <c>target_dimensions_meters</c> de la racine de <c>model.tscn</c> : largeur, hauteur, longueur (mètres, repère du fichier) ; nul si absente.</summary>
    public required Vector3 TargetDimensionsMeters { get; init; }
    /// <summary>Clé <c>steering_wheel_group_path</c> de la racine (chemin sous la racine) ; vide si absente.</summary>
    public required string SteeringWheelGroupPath { get; init; }
    /// <summary>Tous les nœuds de <c>model.tscn</c> hors racine, dans l'ordre du fichier.</summary>
    public required IReadOnlyList<VehicleNode> Nodes { get; init; }
    /// <summary>Noms des quatre nœuds de roue : avant gauche, avant droite, arrière gauche, arrière droite.</summary>
    public required IReadOnlyList<string> WheelNodes { get; init; }
    public required IReadOnlyList<string> Groups { get; init; }
    /// <summary>Modèle glTF de la voiture (<c>path="res://…"</c> de la scène <c>model.tscn</c>), relatif au contenu ; vide si la scène n'en nomme pas.</summary>
    public string VisualModel { get; init; } = "";
    /// <summary>Chemins des pièces de l'habitacle (<c>visual.nodes.cabin</c> du manifeste), relatifs à la racine du modèle ; vide si absent.</summary>
    public IReadOnlyList<string> CabinNodes { get; init; } = [];
    /// <summary>Scène du modèle (<c>visual.scene</c>), relative au dossier du véhicule.</summary>
    public string ModelScene { get; init; } = "";
    /// <summary>Rayons de roue dans le modèle importé (<c>visual.importedWheelRadiusMeters</c>, avant : <c>importedFrontWheelRadiusMeters</c> ou le rayon arrière).</summary>
    public float ImportedWheelRadiusMeters { get; init; }
    public float ImportedFrontWheelRadiusMeters { get; init; }
    public required IReadOnlyDictionary<string, string[]> PaintRoles { get; init; }
    public required VehiclePaintLook SurfaceSettings { get; init; }
    /// <summary>Complément du plan 71 (prompt 14) : absent du manifeste, désactivé.</summary>
    public VehicleKeychainLook Keychain { get; init; } = new(false, null);
    public VehicleTireDeformationLook TireDeformation { get; init; } = new(false, null);
    /// <summary>Feux de nuit (plan 89) ; nul sans bloc <c>lamps</c>.</summary>
    public VehicleLampsLook? Lamps { get; init; }
    /// <summary>Livrées (<c>visual.liveries</c>) ; nul sans bloc : une seule livrée, celle du modèle.</summary>
    public VehicleLiveriesLook? Liveries { get; init; }

    /// <param name="liveryId">Livrée choisie ; inconnue ou nulle : celle par défaut du manifeste.</param>
    public static VehicleSceneDescription Describe(IContentStore store, string vehicleId, string? liveryId = null)
    {
        string manifestPath = $"{VehicleCatalog.Root}/{vehicleId}/vehicle.json";
        var (definition, modelPath) = VehicleCatalog.ReadManifest(store, manifestPath);
        TscnScene scene;
        string visualModel;
        using (Stream stream = store.OpenRead(modelPath))
        using (StreamReader reader = new(stream))
        {
            string text = reader.ReadToEnd();
            scene = TscnReader.Read(text);
            System.Text.RegularExpressions.Match glb = System.Text.RegularExpressions.Regex.Match(text, @"path=""res://([^""]+\.glb)""");
            visualModel = glb.Success ? glb.Groups[1].Value : "";
        }

        Vector3 Position(string name) => scene.Nodes.FirstOrDefault(n => n.Path == name && n.Placed) is { Placed: true } node
            ? SceneJson.ToIso(node.Local.Translation) : Vector3.Zero;

        Dictionary<string, string[]> roles = [];
        VehiclePaintLook paint = new(0.6f, Vector3.One, 0f, 1f);
        VehicleKeychainLook keychain = new(false, null);
        VehicleTireDeformationLook tires = new(false, null);
        List<string> cabin = [];
        VehicleLampsLook? lamps = null;
        using (Stream stream = store.OpenRead(manifestPath))
        using (JsonDocument document = JsonDocument.Parse(stream))
        {
            if (document.RootElement.TryGetProperty("lamps", out JsonElement lampsBlock) && lampsBlock.ValueKind == JsonValueKind.Object)
                lamps = ReadLamps(lampsBlock, Position);
            if (document.RootElement.TryGetProperty("visual", out JsonElement visual))
            {
                if (visual.TryGetProperty("materials", out JsonElement materials))
                    foreach (JsonProperty role in materials.EnumerateObject())
                        roles[role.Name] = [.. role.Value.EnumerateArray().Select(item => item.GetString() ?? "")];
                if (visual.TryGetProperty("nodes", out JsonElement nodes) && nodes.ValueKind == JsonValueKind.Object
                    && nodes.TryGetProperty("cabin", out JsonElement cabinNodes) && cabinNodes.ValueKind == JsonValueKind.Array)
                    cabin = [.. cabinNodes.EnumerateArray().Select(item => item.GetString() ?? "")];
                keychain = ReadKeychain(visual);
                tires = ReadTireDeformation(visual);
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
        }

        return new VehicleSceneDescription
        {
            TargetDimensionsMeters = RootVector(scene, "target_dimensions_meters"),
            SteeringWheelGroupPath = RootNodePath(scene, "steering_wheel_group_path"),
            Nodes = [.. scene.Nodes.Select(n => new VehicleNode(n.Path, n.Placed,
                new Vector3(n.Local.M11, n.Local.M12, n.Local.M13), new Vector3(n.Local.M21, n.Local.M22, n.Local.M23),
                new Vector3(n.Local.M31, n.Local.M32, n.Local.M33), n.Local.Translation))],
            DriverEyeMeters = Position("DriverEye"),
            SteeringPivotMeters = Position("SteeringWheel"),
            WheelNodes = WheelNames,
            Groups = [.. scene.Nodes.SelectMany(n => n.Groups).Distinct(StringComparer.Ordinal)],
            VisualModel = visualModel,
            CabinNodes = cabin,
            ModelScene = definition.Visual.Scene,
            ImportedWheelRadiusMeters = definition.Visual.ImportedWheelRadiusMeters,
            ImportedFrontWheelRadiusMeters = definition.Visual.ResolveImportedFrontWheelRadiusMeters(),
            PaintRoles = roles,
            SurfaceSettings = paint,
            Keychain = keychain,
            TireDeformation = tires,
            Lamps = lamps,
            Liveries = definition.Visual.ResolveLiveries() is { } liveries
                ? new VehicleLiveriesLook(liveries.Material, liveries.Default, liveries.Resolve(liveryId).Id,
                    [.. liveries.Items.Select(i => new VehicleLiveryLook(i.Id, $"{VehicleCatalog.Root}/{vehicleId}/{i.Texture}"))])
                : null,
        };
    }

    private static VehicleLampsLook ReadLamps(JsonElement block, Func<string, Vector3> position)
    {
        static float Num(JsonElement e, string key, float fallback) => e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;
        static string[] Strings(JsonElement e, string key) => e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.Array
            ? [.. v.EnumerateArray().Select(i => i.GetString() ?? "")] : [];
        LampAnchor[] Anchors(JsonElement e) => [.. Strings(e, "anchors").Select(n => new LampAnchor(n, position(n)))];
        HeadlightsLook? headlights = block.TryGetProperty("headlights", out JsonElement h) && h.ValueKind == JsonValueKind.Object
            ? new(Anchors(h), Num(h, "candela", 0), Num(h, "innerConeDeg", 0), Num(h, "outerConeDeg", 0), Num(h, "pitchDownDeg", 0), Num(h, "colorK", 5600), Strings(h, "lens")) : null;
        TailLampsLook? tail = null;
        if (block.TryGetProperty("tail", out JsonElement t) && t.ValueKind == JsonValueKind.Object)
        {
            Vector3 color = t.TryGetProperty("color", out JsonElement c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() == 3
                ? new Vector3(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()) : new Vector3(1f, 0.05f, 0.02f);
            tail = new(Anchors(t), Strings(t, "lens"), Num(t, "luminanceNits", 0), Num(t, "brakeLuminanceNits", 0), color);
        }
        RainLampLook? rain = block.TryGetProperty("rain", out JsonElement r) && r.ValueKind == JsonValueKind.Object
            ? new(Anchors(r), Strings(r, "lens"), Num(r, "luminanceNits", 0)) : null;
        float dim = block.TryGetProperty("dashboard", out JsonElement d) && d.ValueKind == JsonValueKind.Object ? Num(d, "nightDim", 1f) : 1f;
        return new(headlights, tail, rain, dim);
    }

    /// <summary>Même règle que <c>VehicleVisualConfiguration.KeychainEnabled</c> : <c>enabled</c> (vrai par défaut) et un modèle nommé.</summary>
    private static VehicleKeychainLook ReadKeychain(JsonElement visual)
    {
        if (!visual.TryGetProperty("keychain", out JsonElement block) || block.ValueKind != JsonValueKind.Object) return new(false, null);
        string? model = block.TryGetProperty("model", out JsonElement m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
        bool enabled = !block.TryGetProperty("enabled", out JsonElement e) || e.ValueKind != JsonValueKind.False;
        return enabled && model is not null ? new(true, model) : new(false, null);
    }

    /// <summary>Même règle que le bloc <c>TireDeformation</c> de la session : <c>enabled</c> (vrai par défaut) et les quatre pneus nommés.</summary>
    private static VehicleTireDeformationLook ReadTireDeformation(JsonElement visual)
    {
        if (!visual.TryGetProperty("tireDeformation", out JsonElement block) || block.ValueKind != JsonValueKind.Object) return new(false, null);
        bool enabled = !block.TryGetProperty("enabled", out JsonElement e) || e.ValueKind != JsonValueKind.False;
        if (!enabled || !block.TryGetProperty("tireMeshes", out JsonElement meshes) || meshes.ValueKind != JsonValueKind.Object) return new(false, null);
        string? Mesh(string key) => meshes.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        return new(true, [Mesh("frontLeft"), Mesh("frontRight"), Mesh("rearLeft"), Mesh("rearRight")]);
    }

    /// <summary>Clé <c>Vector3(x, y, z)</c> de la racine ; nul si absente ou incomplète.</summary>
    private static Vector3 RootVector(TscnScene scene, string key)
    {
        if (!scene.RootAttributes.TryGetValue(key, out string? value)) return Vector3.Zero;
        int open = value.IndexOf('('), close = value.LastIndexOf(')');
        if (open < 0 || close <= open) return Vector3.Zero;
        string[] parts = value[(open + 1)..close].Split(',');
        return parts.Length == 3 && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
            && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)
            && float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z)
            ? new Vector3(x, y, z) : Vector3.Zero;
    }

    /// <summary>Clé <c>NodePath("chemin")</c> de la racine ; vide si absente.</summary>
    private static string RootNodePath(TscnScene scene, string key)
    {
        if (!scene.RootAttributes.TryGetValue(key, out string? value)) return "";
        int open = value.IndexOf('"');
        int close = open < 0 ? -1 : value.IndexOf('"', open + 1);
        return close < 0 ? "" : value[(open + 1)..close];
    }
}
