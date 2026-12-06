using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Famille de matériaux hors route. Mêmes noms et même ordre que Godot <c>Track/SurfaceFamilies.cs</c>.</summary>
public enum SurfaceFamily { Beton = 0, Metal = 1, Pneus = 2, Grillage = 3, Tole = 4, Toile = 5, Crepi = 6, Vitrage = 7, Vehicule = 8, Coque = 9 }

/// <summary>Règles de classement des matériaux d'un circuit (<c>materials_look.json</c>, clé <c>families</c>) : la première expression qui trouve le nom l'emporte.</summary>
public sealed class SurfaceFamilyRules
{
    private static readonly string[] Names = ["beton", "metal", "pneus", "grillage", "tole", "toile", "crepi", "vitrage", "vehicule", "coque"];

    private readonly List<(SurfaceFamily Family, Regex Match)> _rules;

    private SurfaceFamilyRules(List<(SurfaceFamily, Regex)> rules) => _rules = rules;

    public static SurfaceFamilyRules Read(IContentStore store, string stageId)
    {
        List<(SurfaceFamily, Regex)> rules = [];
        using JsonDocument? document = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (document is null) return new SurfaceFamilyRules(rules);
        try
        {
            if (!document.RootElement.TryGetProperty("families", out JsonElement entries)) return new SurfaceFamilyRules(rules);
            foreach (JsonElement entry in entries.EnumerateArray())
            {
                string? name = entry.TryGetProperty("family", out JsonElement f) ? f.GetString() : null;
                string? pattern = entry.TryGetProperty("match", out JsonElement m) ? m.GetString() : null;
                int index = Array.IndexOf(Names, name);
                if (index < 0 || string.IsNullOrEmpty(pattern)) continue;
                rules.Add(((SurfaceFamily)index, new Regex(pattern, RegexOptions.CultureInvariant)));
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            rules.Clear();
        }
        return new SurfaceFamilyRules(rules);
    }

    /// <summary>Famille du matériau, ou null si aucune règle ne le retient (comme <c>SurfaceFamilies.Classify</c>).</summary>
    public SurfaceFamily? Classify(string materialName)
    {
        foreach ((SurfaceFamily family, Regex match) in _rules)
            if (match.IsMatch(materialName)) return family;
        return null;
    }
}
