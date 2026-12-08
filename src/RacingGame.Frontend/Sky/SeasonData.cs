using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;

namespace RacingGame.Frontend.Sky;

/// <summary>Bloc <c>climate</c> de site.json (contrat-climat.md) : 12 valeurs par série, janvier à décembre.</summary>
public sealed record ClimateInfo(double[] TMaxC, double[] TMinC, double[] RainDays, double[] CloudCover01, double[] FogDays, double[] TurbidityBeta);

/// <summary>Réglages de phénologie d'un lieu (site.json) : décalages en jours, remplacements par essence, herbe.</summary>
public sealed record SiteSeasonInfo(double SpringShiftDays, double AutumnShiftDays, IReadOnlyDictionary<string, SpeciesOverride> Overrides, double[]? GrassGreen01);

public readonly record struct SpeciesOverride(LeafHabit? Habit, double? MinLeaf);

public static class SeasonData
{
    public const string PhenologyPath = "vegetation/phenology.json";

    /// <summary>Bloc <c>climate</c> de site.json ; absent ou illisible : null.</summary>
    public static ClimateInfo? LoadClimate(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "site.json");
        if (document is null || !document.RootElement.TryGetProperty("climate", out JsonElement c)) return null;
        try
        {
            double[]? tMax = Months(c, "tMaxC"), tMin = Months(c, "tMinC"), rain = Months(c, "rainDays"),
                cloud = Months(c, "cloudCover01"), fog = Months(c, "fogDays"), beta = Months(c, "turbidityBeta");
            return tMax is null || tMin is null || rain is null || cloud is null || fog is null || beta is null
                ? null : new ClimateInfo(tMax, tMin, rain, cloud, fog, beta);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Blocs <c>phenology</c> (facultatif) et <c>grassGreen01</c> de site.json ; site.json absent : null.</summary>
    public static SiteSeasonInfo? LoadSiteSeason(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "site.json");
        if (document is null) return null;
        try
        {
            JsonElement root = document.RootElement;
            double spring = 0, autumn = 0;
            Dictionary<string, SpeciesOverride> overrides = new(StringComparer.Ordinal);
            if (root.TryGetProperty("phenology", out JsonElement p) && p.ValueKind == JsonValueKind.Object)
            {
                if (p.TryGetProperty("springShiftDays", out JsonElement sp)) spring = sp.GetDouble();
                if (p.TryGetProperty("autumnShiftDays", out JsonElement au)) autumn = au.GetDouble();
                if (p.TryGetProperty("overrides", out JsonElement ov) && ov.ValueKind == JsonValueKind.Object)
                    foreach (JsonProperty o in ov.EnumerateObject())
                        overrides[o.Name] = new SpeciesOverride(
                            o.Value.TryGetProperty("habit", out JsonElement h) ? ParseHabit(h.GetString()) : null,
                            o.Value.TryGetProperty("minLeaf", out JsonElement m) ? m.GetDouble() : null);
            }
            return new SiteSeasonInfo(spring, autumn, overrides, Months(root, "grassGreen01"));
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary><c>vegetation/phenology.json</c> (contrat-phenologie.md) : essences par identifiant ; absent ou illisible : null.</summary>
    public static IReadOnlyDictionary<string, SpeciesPhenology>? LoadPhenology(IContentStore store)
    {
        if (!store.FileExists(PhenologyPath)) return null;
        try
        {
            using Stream stream = store.OpenRead(PhenologyPath);
            using JsonDocument document = JsonDocument.Parse(stream);
            Dictionary<string, SpeciesPhenology> table = new(StringComparer.Ordinal);
            foreach (JsonProperty s in document.RootElement.GetProperty("species").EnumerateObject())
            {
                JsonElement e = s.Value;
                table[s.Name] = new SpeciesPhenology(
                    ParseHabit(e.GetProperty("habit").GetString()) ?? LeafHabit.Deciduous, e.GetProperty("minLeaf").GetDouble(),
                    e.GetProperty("budBreakDoy").GetInt32(), e.GetProperty("fullLeafDoy").GetInt32(),
                    e.GetProperty("colorStartDoy").GetInt32(), e.GetProperty("colorPeakDoy").GetInt32(), e.GetProperty("leafFallEndDoy").GetInt32(),
                    OptionalDay(e, "bloomStartDoy"), OptionalDay(e, "bloomPeakDoy"), OptionalDay(e, "bloomEndDoy"),
                    OptionalDay(e, "springFlushStartDoy"), OptionalDay(e, "springFlushEndDoy"));
            }
            return table;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Identifiants de <c>vegetation/species.json</c> dans l'ordre du fichier (le rang indexe <c>SeasonView</c>) ; absent ou illisible : liste vide.</summary>
    public static IReadOnlyList<string> LoadSpeciesIds(IContentStore store)
    {
        const string path = "vegetation/species.json";
        if (!store.FileExists(path)) return [];
        try
        {
            using Stream stream = store.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            List<string> ids = [];
            if (document.RootElement.TryGetProperty("species", out JsonElement species) && species.ValueKind == JsonValueKind.Array)
                foreach (JsonElement s in species.EnumerateArray())
                    ids.Add(s.TryGetProperty("id", out JsonElement id) && id.GetString() is { } name ? name : "");
            return ids;
        }
        catch (JsonException) { return []; }
    }

    private static LeafHabit? ParseHabit(string? habit) => habit switch
    {
        "deciduous" => LeafHabit.Deciduous,
        "semi" => LeafHabit.Semi,
        "evergreen" => LeafHabit.Evergreen,
        _ => null,
    };

    private static int? OptionalDay(JsonElement e, string name)
        => e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

    /// <summary>Tableau de 12 valeurs ; absent, nul ou de mauvaise longueur : null.</summary>
    private static double[]? Months(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement a) || a.ValueKind != JsonValueKind.Array || a.GetArrayLength() != 12) return null;
        double[] values = new double[12];
        int i = 0;
        foreach (JsonElement v in a.EnumerateArray()) values[i++] = v.GetDouble();
        return values;
    }
}
