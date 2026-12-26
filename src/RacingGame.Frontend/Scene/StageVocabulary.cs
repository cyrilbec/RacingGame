using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Entrée <c>materials</c> : réglage glTF des matériaux nommés.</summary>
public sealed record LookMaterial(IReadOnlyList<string> Match, string? AlphaMode, float? AlphaCutoff, float? RoughnessFactor,
    float? SpecularFactor, bool? DoubleSided, string? Shadows, bool? Anisotropic, Vector3? ColorFactor = null);

/// <summary>Entrée <c>layers</c> : calque de surface ; paramètres des autres types nuls.</summary>
public sealed record LookLayer(string Kind, IReadOnlyList<string> Match, string MinQuality)
{
    public float? Strength { get; init; }
    public float? Tint { get; init; }
    public Vector2? Cells { get; init; }
    public float? AlbedoMax { get; init; }
    public float? JointSpacing { get; init; }
    public float? Top { get; init; }
    public float? Wear { get; init; }
    public float? Tile { get; init; }
    public float? Relief { get; init; }
    public float? Pebble { get; init; }
    public float? TintScale { get; init; }
    public ColorMatrix? Color { get; init; }
    public float? Roughness { get; init; }
}

public sealed record LookWater(string Kind, IReadOnlyList<string> Match);

/// <summary>Entrée <c>nodes</c> : <c>WindSway</c> porte des noms de nœuds, <c>KeepFullDetail</c> des noms de matériaux.</summary>
public sealed record LookNodes(string Kind, IReadOnlyList<string> Nodes, float? Amplitude, float? Frequency);

/// <summary>
/// Vocabulaire générique de <c>materials_look.json</c> v2 (plan 80). Les noms d'énumération sont ceux du contrat d'hôte. Dans le fichier,
/// <c>match</c> et <c>nodes</c> sont une expression (appliquée ici, une fois, aux noms du GLB de la spéciale) ou une liste de noms exacts.
/// Version différente de 2, valeur hors vocabulaire ou entrée incomplète : <see cref="NotSupportedException"/>.
/// </summary>
public sealed record StageVocabulary
{
    public const int Version = 2;

    /// <summary>Outil qui convertit un fichier v1.</summary>
    public const string MigrationTool = "tools/content/migrate_materials_look.py";

    /// <summary>Défauts du shader de drapeau de Godot (<c>flap</c> en mètres, <c>flap_speed</c> en rad/s).</summary>
    public const float FlagAmplitude = 0.25f;
    public const float FlagFrequency = 7f;

    public static StageVocabulary Empty { get; } = new();

    public IReadOnlyList<LookMaterial> Materials { get; init; } = [];
    public IReadOnlyList<LookLayer> Layers { get; init; } = [];
    public GrassLook? Ground { get; init; }
    public float? AlphaCutoffFloor { get; init; }
    /// <summary>Matrices de <c>vegetation.grass</c> et <c>vegetation.foliage</c> ; <c>null</c> : bloc absent ou à ses défauts.</summary>
    public ColorMatrix? Grass { get; init; }
    public ColorMatrix? Foliage { get; init; }
    public IReadOnlyList<LookWater> Water { get; init; } = [];
    public IReadOnlyList<LookNodes> Nodes { get; init; } = [];
    /// <summary>Entrées <c>emitters</c> de genre <c>WaterJet</c> (seul genre).</summary>
    public IReadOnlyList<FountainJet> Emitters { get; init; } = [];
    public IReadOnlyList<StageLight> Lights { get; init; } = [];

    /// <summary>Fichier absent ou illisible : <see cref="Empty"/>. Les listes de noms vides du GLB donnent des <c>match</c> vides.</summary>
    internal static StageVocabulary Read(IContentStore store, string stageId, string[] materials, string[] nodes)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (document is null || document.RootElement.ValueKind != JsonValueKind.Object) return Empty;
        JsonElement root = document.RootElement;
        string file = $"{stageId}/{SceneJson.LookFileName}";
        if (!root.TryGetProperty("version", out JsonElement version) || !version.TryGetInt32(out int number) || number != Version)
            throw new NotSupportedException($"{file} : version {Version} attendue ; convertir le fichier avec python -I {MigrationTool}.");
        try
        {
            return new StageVocabulary
            {
                Materials = [.. Entries(root, "materials").Select(e => Material(e, materials))],
                Layers = [.. Entries(root, "layers").Select(e => Layer(e, materials))],
                Ground = ReadGround(root),
                AlphaCutoffFloor = root.TryGetProperty("vegetation", out JsonElement v) && Bounded(v, "alphaCutoffFloor", 0f, 0.45f) is { } floor ? floor : null,
                Grass = root.TryGetProperty("vegetation", out JsonElement grass) ? Tone(grass, "grass", "gain") : null,
                Foliage = root.TryGetProperty("vegetation", out JsonElement foliage) ? Tone(foliage, "foliage", "gain") : null,
                Water = [.. Entries(root, "water").Select(e => new LookWater(Name(e, "kind", "Sea", "Pool", "Fountain"), Select(e, "match", materials)))],
                Nodes = [.. Entries(root, "nodes").Select(e => Behavior(e, materials, nodes))],
                Emitters = [.. Entries(root, "emitters").Select(Jet)],
                Lights = [.. Entries(root, "lights").Select(Light)],
            };
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or FormatException or KeyNotFoundException
            or IndexOutOfRangeException)
        {
            throw new NotSupportedException($"{file} : {ex.Message}", ex);
        }
    }

    private static IEnumerable<JsonElement> Entries(JsonElement root, string key) =>
        root.TryGetProperty(key, out JsonElement list) ? list.EnumerateArray() : Enumerable.Empty<JsonElement>();

    private static float? Number(JsonElement e, string key) => e.TryGetProperty(key, out JsonElement v) ? v.GetSingle() : null;

    private static float? Bounded(JsonElement e, string key, float min, float max) => Number(e, key) is { } n ? Math.Clamp(n, min, max) : null;

    private static (float R, float G, float B)? Tint3(JsonElement e) =>
        e.TryGetProperty("tint", out JsonElement t) ? (t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : null;

    /// <summary>Matrice d'un bloc <c>vegetation.&lt;name&gt;</c> (clés gain, saturation, tint), <c>null</c> sans bloc ou sans clé utile.</summary>
    private static ColorMatrix? Tone(JsonElement vegetation, string name, string gainKey) =>
        vegetation.TryGetProperty(name, out JsonElement block) && block.ValueKind == JsonValueKind.Object
            ? ColorTone.Matrix(Number(block, gainKey), Number(block, "saturation"), Tint3(block)) : null;

    private static bool? Flag(JsonElement e, string key) => e.TryGetProperty(key, out JsonElement v) ? v.GetBoolean() : null;

    private static string Name(JsonElement e, string key, params string[] allowed)
    {
        string name = e.GetProperty(key).GetString() ?? "";
        return allowed.Contains(name) ? name
            : throw new ArgumentException($"{key} « {name} » hors vocabulaire ({string.Join(", ", allowed)})");
    }

    private static string? OptionalName(JsonElement e, string key, params string[] allowed) =>
        e.TryGetProperty(key, out _) ? Name(e, key, allowed) : null;

    private static string[] Select(JsonElement entry, string key, string[] names)
    {
        JsonElement match = entry.GetProperty(key);
        if (match.ValueKind == JsonValueKind.Array) return [.. match.EnumerateArray().Select(n => n.GetString() ?? "")];
        if (match.GetString() is not { Length: > 0 } pattern) return [];
        Regex regex = new(pattern, RegexOptions.CultureInvariant);
        return [.. names.Where(n => regex.IsMatch(n))];
    }

    private static LookMaterial Material(JsonElement e, string[] materials) => new(Select(e, "match", materials),
        OptionalName(e, "alphaMode", "Opaque", "Mask", "Blend"), Number(e, "alphaCutoff"), Number(e, "roughnessFactor"), Number(e, "specularFactor"),
        Flag(e, "doubleSided"), OptionalName(e, "shadows", "Default", "TwoSided", "Off"), Flag(e, "anisotropic"),
        ColorTone.Factor(Number(e, "albedo"), Tint3(e)));

    private static LookLayer Layer(JsonElement e, string[] materials)
    {
        string kind = Name(e, "kind", "Streaks", "SlabTint", "WallBlocks", "SoilDetail", "RoadTone");
        LookLayer layer = new(kind, Select(e, "match", materials), OptionalName(e, "minQuality", "Low", "Medium", "High", "Ultra") ?? "Low");
        return kind switch
        {
            "Streaks" => layer with { Strength = Number(e, "strength") },
            "SlabTint" => layer with
            {
                Tint = Number(e, "tint") ?? 0f,
                Cells = new Vector2(e.GetProperty("cells")[0].GetSingle(), e.GetProperty("cells")[1].GetSingle()),
            },
            "WallBlocks" => layer with
            {
                AlbedoMax = Number(e, "albedoMax") ?? 0f, JointSpacing = Number(e, "jointSpacing") ?? 3f,
                Top = Number(e, "top") ?? 1.05f, Wear = Number(e, "wear") ?? 1f,
            },
            "SoilDetail" => layer with
            {
                Tile = Bounded(e, "tile", 0.05f, 8f), Relief = Bounded(e, "relief", 0f, 0.15f),
                Pebble = Bounded(e, "pebble", 0f, 0.08f), TintScale = Bounded(e, "tintScale", 0.2f, 2f) is { } scale ? ColorTone.Linear(scale) : null,
            },
            _ => layer with { Color = ColorTone.Matrix(Number(e, "albedo"), Number(e, "saturation"), Tint3(e)), Roughness = Bounded(e, "roughness", 0f, 1f) },
        };
    }

    private static GrassLook? ReadGround(JsonElement root)
    {
        if (!root.TryGetProperty("ground", out JsonElement ground)) return null;
        int style = OptionalName(ground, "style", "Classic", "Varied") == "Varied" ? 2 : 0;
        return new GrassLook(style, Bounded(ground, "tint", 0f, 0.5f) ?? 0f, Number(ground, "maxLuma") ?? 0f, Number(ground, "backlight") ?? 0f);
    }

    private static LookNodes Behavior(JsonElement e, string[] materials, string[] nodes)
    {
        string kind = Name(e, "kind", "WindSway", "KeepFullDetail");
        return kind == "WindSway"
            ? new LookNodes(kind, Select(e, "nodes", nodes), Number(e, "amplitude") ?? FlagAmplitude, Number(e, "frequency") ?? FlagFrequency)
            : new LookNodes(kind, Select(e, "nodes", materials), null, null);
    }

    private static Vector3 Triple(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    private static FountainJet Jet(JsonElement e)
    {
        Name(e, "kind", "WaterJet");
        Vector3 lean = e.TryGetProperty("lean", out JsonElement l) ? new Vector3(l[0].GetSingle(), 0f, l[1].GetSingle()) : Vector3.Zero;
        float height = e.GetProperty("height").GetSingle();
        if (!(height > 0f)) throw new ArgumentException("height d'un jet : valeur positive attendue");
        return new FountainJet(SceneJson.ToIso(Triple(e.GetProperty("at"))), height, SceneJson.ToIso(lean));
    }

    private static StageLight Light(JsonElement e)
    {
        Name(e, "kind", "Point");
        return new StageLight(SceneJson.ToIso(Triple(e.GetProperty("position"))), Triple(e.GetProperty("color")), e.GetProperty("range").GetSingle(),
            Number(e, "energy") ?? 1f, Flag(e, "castsShadows") ?? false);
    }
}
