using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Famille de matériaux hors route. L'entier est la valeur de l'uniforme <c>family</c> de TrackSurface.gdshader.</summary>
internal enum SurfaceFamily { Beton = 0, Metal = 1, Pneus = 2, Grillage = 3, Tole = 4, Toile = 5, Crepi = 6, Vitrage = 7, Vehicule = 8, Coque = 9 }

/// <summary>
/// Définition des familles (textures CC0, échelle, force, rugosité, porosité) et lecture de <c>stages/&lt;id&gt;/materials_look.json</c>,
/// qui classe les matériaux du GLB d'un circuit par expression régulière. Fichier absent : aucune famille.
/// </summary>
internal static class SurfaceFamilies
{
    public const string FileName = "materials_look.json";

    internal sealed record Definition(
        SurfaceFamily Family, string Name, string? TextureDirectory, string? TextureId,
        float TileMeters, float Strength, float Porosity, Vector4 RoughnessCurve);

    /// <summary>Rugosité de base = clamp(a - b * lum, lo, hi), dans l'ordre (a, b, lo, hi).</summary>
    internal static readonly Definition[] All =
    [
        new(SurfaceFamily.Beton, "beton", "res://assets/textures/beton/", "concrete_wall_001", 2.0f, 0.7f, 1.0f, new Vector4(0.95f, 0.35f, 0.55f, 0.95f)),
        new(SurfaceFamily.Metal, "metal", "res://assets/textures/metal/", "painted_metal_shutter", 1.5f, 0.5f, 0.2f, new Vector4(0.75f, 0.3f, 0.35f, 0.75f)),
        new(SurfaceFamily.Pneus, "pneus", null, null, 0.6f, 0.4f, 0.4f, new Vector4(0.85f, 0f, 0.85f, 0.85f)),
        // Grillages : Grillage.gdshader (alpha regonflé par mipmap), pas de texture de détail.
        new(SurfaceFamily.Grillage, "grillage", null, null, 1.0f, 0f, 0f, new Vector4(0.6f, 0f, 0.6f, 0.6f)),
        // Familles procédurales (aucune texture) : tôle ondulée, toile à trame fine, crépi grenu.
        new(SurfaceFamily.Tole, "tole", null, null, 1.0f, 0.6f, 0.3f, new Vector4(0.7f, 0.25f, 0.4f, 0.7f)),
        new(SurfaceFamily.Toile, "toile", null, null, 1.0f, 0.5f, 0.6f, new Vector4(0.9f, 0f, 0.9f, 0.9f)),
        new(SurfaceFamily.Crepi, "crepi", null, null, 1.0f, 0.5f, 0.9f, new Vector4(0.95f, 0.2f, 0.7f, 0.95f)),
        // Vitrage : réglage en place du matériau du GLB (rugosité basse, reflets des sondes et du ciel), pas de shader.
        new(SurfaceFamily.Vitrage, "vitrage", null, null, 1.0f, 0f, 0f, new Vector4(0.06f, 0f, 0.06f, 0.06f)),
        // Véhicules : réglage en place du matériau du GLB (albédo cuit trop sombre relevé par Strength, peinture semi-brillante).
        new(SurfaceFamily.Vehicule, "vehicule", null, null, 1.0f, 2.2f, 0f, new Vector4(0.38f, 0f, 0.38f, 0.38f)),
        // Coques de bateaux : même réglage en place, albédo déjà clair (à peine relevé), gelcoat plus lisse que la peinture.
        new(SurfaceFamily.Coque, "coque", null, null, 1.0f, 1.15f, 0f, new Vector4(0.22f, 0f, 0.22f, 0.22f))
    ];

    internal static Definition Of(SurfaceFamily family) => All[(int)family];

    /// <summary>Familles du circuit dans l'ordre du fichier : la première dont l'expression trouve le nom l'emporte.</summary>
    internal static List<(SurfaceFamily Family, Regex Match)> Read(string packageDirectory)
    {
        List<(SurfaceFamily, Regex)> rules = [];
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return rules;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            if (!root.TryGetProperty("families", out JsonElement entries)) return rules;
            foreach (JsonElement entry in entries.EnumerateArray())
            {
                string? name = entry.TryGetProperty("family", out JsonElement f) ? f.GetString() : null;
                string? pattern = entry.TryGetProperty("match", out JsonElement m) ? m.GetString() : null;
                Definition? definition = All.FirstOrDefault(d => d.Name == name);
                if (definition is null || string.IsNullOrEmpty(pattern))
                {
                    GD.PushWarning($"{path}: famille ou expression invalide ({name}).");
                    continue;
                }
                rules.Add((definition.Family, new Regex(pattern, RegexOptions.CultureInvariant)));
            }
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
            rules.Clear();
        }
        return rules;
    }

    /// <summary>
    /// Clé facultative <c>opaque</c> : expression des matériaux qu'AC dessine opaques mais que l'import a mis en transparence
    /// mélangée (shader <c>ksPerPixelReflection</c> sans alpha blend : alpha 0,5). Absente ou invalide : null.
    /// </summary>
    internal static Regex? ReadOpaque(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty("opaque", out JsonElement value) && value.GetString() is { Length: > 0 } pattern
                ? new Regex(pattern, RegexOptions.CultureInvariant) : null;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            GD.PushWarning($"{path}: opaque is unreadable: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Clé facultative <c>road</c> : expression des matériaux en dur que la cuisson n'a pas classés en route (majorité de
    /// leurs sommets hors de la route : béton partagé avec les stands) et qui doivent en recevoir l'état. Absente ou invalide : null.
    /// </summary>
    internal static Regex? ReadRoad(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty("road", out JsonElement value) && value.GetString() is { Length: > 0 } pattern
                ? new Regex(pattern, RegexOptions.CultureInvariant) : null;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            GD.PushWarning($"{path}: road is unreadable: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Clé facultative <c>hiddenNodes</c> : expression des noms de nœuds du GLB à masquer (maillages visuels en double).
    /// Absente ou invalide : null.
    /// </summary>
    internal static Regex? ReadHiddenNodes(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty("hiddenNodes", out JsonElement value) && value.GetString() is { Length: > 0 } pattern
                ? new Regex(pattern, RegexOptions.CultureInvariant) : null;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            GD.PushWarning($"{path}: hiddenNodes is unreadable: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Clé facultative <c>flagNodes</c> : expression des noms de nœuds du GLB qui sont des drapeaux (tissu statique à l'import),
    /// animés par <see cref="StageMaterials.ApplyFlags"/>. Absente ou invalide : null.
    /// </summary>
    internal static Regex? ReadFlagNodes(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty("flagNodes", out JsonElement value) && value.GetString() is { Length: > 0 } pattern
                ? new Regex(pattern, RegexOptions.CultureInvariant) : null;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            GD.PushWarning($"{path}: flagNodes is unreadable: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Clé facultative <c>familiesMinQuality</c> (<c>"Haut"</c>) : préréglage à partir duquel toutes les familles du circuit sont
    /// actives (défaut : Ultra seul). Absente ou invalide : null.
    /// </summary>
    internal static string? ReadFamiliesMinQuality(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty("familiesMinQuality", out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            GD.PushWarning($"{path}: familiesMinQuality is unreadable: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Clé facultative <c>streaks</c> (<c>{"strength":0.3,"match":"expression"}</c>) : coulures sur les matériaux de famille dont le nom
    /// correspond. Absente ou invalide : null.
    /// </summary>
    internal static (Regex Match, float Strength)? ReadStreaks(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            if (!root.TryGetProperty("streaks", out JsonElement value) || !value.TryGetProperty("match", out JsonElement match)
                || match.GetString() is not { Length: > 0 } pattern || !value.TryGetProperty("strength", out JsonElement strength)) return null;
            return (new Regex(pattern, RegexOptions.CultureInvariant), strength.GetSingle());
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"{path}: streaks is unreadable: {ex.Message}");
            return null;
        }
    }

    internal static SurfaceFamily? Classify(IReadOnlyList<(SurfaceFamily Family, Regex Match)> rules, string materialName)
    {
        foreach ((SurfaceFamily family, Regex match) in rules)
            if (match.IsMatch(materialName)) return family;
        return null;
    }
}
