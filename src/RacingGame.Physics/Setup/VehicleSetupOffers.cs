using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RacingGame.Physics.Setup;

/// <summary>Un réglage proposé par une voiture : bornes et pas déclarés dans <c>setup</c>, valeur d'origine lue dans la physique (unité du réglage).</summary>
public sealed record SetupOffer(SetupDefinition Definition, double Min, double Max, double Step, double Origin)
{
    public string Id => Definition.Id;

    /// <summary>La valeur ramenée dans [Min, Max] ; non finie, elle devient l'origine.</summary>
    public double Clamp(double value) => double.IsFinite(value) ? Math.Clamp(value, Min, Max) : Origin;
}

/// <summary>
/// Ce qu'une voiture permet de régler : les réglages déclarés dans le bloc <c>setup</c> de son manifeste (à la racine) dont la
/// donnée physique existe. Un réglage non déclaré, ou sans donnée physique, n'est pas proposé.
/// </summary>
public sealed class VehicleSetupOffers
{
    /// <summary>Clé du bloc à la racine du manifeste.</summary>
    public const string BlockKey = "setup";

    public static VehicleSetupOffers None { get; } = new([], []);

    private VehicleSetupOffers(IReadOnlyList<SetupOffer> items, IReadOnlyList<string> diagnostics)
    {
        Items = items;
        Diagnostics = diagnostics;
    }

    /// <summary>Réglages proposés, dans l'ordre du catalogue.</summary>
    public IReadOnlyList<SetupOffer> Items { get; }

    /// <summary>Anomalies du manifeste sans conséquence bloquante (origine hors des bornes déclarées, donnée physique absente).</summary>
    public IReadOnlyList<string> Diagnostics { get; }

    public SetupOffer? Find(string id)
    {
        foreach (SetupOffer offer in Items)
            if (offer.Id == id) return offer;
        return null;
    }

    public static VehicleSetupOffers Read(Stream manifest) =>
        JsonNode.Parse(manifest) is JsonObject root ? FromManifest(root) : None;

    /// <summary>Offres d'un manifeste (objet racine de <c>vehicle.json</c>).</summary>
    /// <exception cref="InvalidDataException">Bloc <c>setup</c> invalide (identifiant inconnu, bornes ou pas incohérents).</exception>
    public static VehicleSetupOffers FromManifest(JsonObject root)
    {
        if (!root.TryGetPropertyValue(BlockKey, out JsonNode? node) || node is null) return None;
        IReadOnlyDictionary<string, (double Min, double Max, double Step)> block = ParseBlock(node);
        JsonObject? physics = root["physics"] as JsonObject;
        List<SetupOffer> items = [];
        List<string> diagnostics = [];
        foreach (SetupDefinition definition in SetupCatalog.All)
        {
            if (!block.TryGetValue(definition.Id, out (double Min, double Max, double Step) bounds) || physics is null) continue;
            if (definition.ReadOrigin(physics) is not { } origin)
            {
                diagnostics.Add($"setup.{definition.Id} : la voiture n'a pas la donnée physique, réglage non proposé.");
                continue;
            }

            double min = bounds.Min, max = bounds.Max;
            if (origin < min || origin > max)
            {
                diagnostics.Add(string.Create(CultureInfo.InvariantCulture,
                    $"setup.{definition.Id} : l'origine {origin} sort des bornes [{min}, {max}] ; bornes élargies à l'origine."));
                min = Math.Min(min, origin);
                max = Math.Max(max, origin);
            }

            items.Add(new SetupOffer(definition, min, max, bounds.Step, origin));
        }

        return items.Count == 0 && diagnostics.Count == 0 ? None : new VehicleSetupOffers(items, diagnostics);
    }

    /// <summary>Valide le bloc <c>setup</c> (chargement du manifeste).</summary>
    /// <exception cref="InvalidDataException">Identifiant inconnu, bornes non finies, min ≥ max, pas nul ou plus grand que la plage.</exception>
    internal static IReadOnlyDictionary<string, (double Min, double Max, double Step)> ParseBlock(JsonNode node)
    {
        if (node is not JsonObject block) throw new InvalidDataException("setup : objet attendu, un réglage par clé.");
        Dictionary<string, (double Min, double Max, double Step)> result = new(StringComparer.Ordinal);
        foreach ((string id, JsonNode? value) in block)
        {
            if (SetupCatalog.Find(id) is null) throw new InvalidDataException($"setup.{id} : réglage inconnu.");
            if (value is not JsonObject entry) throw new InvalidDataException($"setup.{id} : objet {{ min, max, step }} attendu.");
            foreach ((string key, _) in entry)
                if (key is not ("min" or "max" or "step")) throw new InvalidDataException($"setup.{id}.{key} : clé inconnue (min, max, step).");
            double min = Field(entry, id, "min"), max = Field(entry, id, "max"), step = Field(entry, id, "step");
            if (!(min < max)) throw new InvalidDataException($"setup.{id} : min doit être inférieur à max.");
            if (!(step > 0) || step > max - min) throw new InvalidDataException($"setup.{id} : step doit être positif et tenir dans la plage.");
            result[id] = (min, max, step);
        }

        return result;
    }

    private static double Field(JsonObject entry, string id, string key)
    {
        if (!entry.TryGetPropertyValue(key, out JsonNode? node) || node is null || node.GetValueKind() != JsonValueKind.Number)
            throw new InvalidDataException($"setup.{id}.{key} : nombre requis.");
        double value = node.GetValue<double>();
        return double.IsFinite(value) ? value : throw new InvalidDataException($"setup.{id}.{key} : nombre fini requis.");
    }
}

/// <summary>Application d'un réglage à un manifeste : fonction pure, avant le calcul des <c>VehicleSpecs</c>.</summary>
public static class VehicleSetupApplier
{
    /// <summary>
    /// Copie du manifeste <paramref name="manifest"/> dont le bloc <c>physics</c> porte <paramref name="setup"/>. Une valeur hors
    /// bornes est ramenée à la borne ; un réglage non proposé par la voiture est ignoré ; un réglage égal à son origine ne touche
    /// à rien. Chaque cas ajoute une ligne à <paramref name="diagnostics"/>. Réglage vide : copie identique.
    /// </summary>
    public static JsonObject Apply(JsonObject manifest, VehicleSetup setup, ICollection<string>? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(setup);
        JsonObject copy = (JsonObject)manifest.DeepClone();
        if (setup.IsOrigin || copy["physics"] is not JsonObject physics) return copy;
        VehicleSetupOffers offers = VehicleSetupOffers.FromManifest(copy);
        foreach (KeyValuePair<string, double> pair in setup.Values.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (offers.Find(pair.Key) is not { } offer)
            {
                diagnostics?.Add($"Réglage « {pair.Key} » : non proposé par cette voiture, ignoré.");
                continue;
            }

            double value = offer.Clamp(pair.Value);
            if (value != pair.Value)
                diagnostics?.Add(string.Create(CultureInfo.InvariantCulture,
                    $"Réglage « {pair.Key} » : {pair.Value} hors des bornes [{offer.Min}, {offer.Max}], ramené à {value}."));
            if (value == offer.Origin) continue;
            offer.Definition.Write(physics, value);
        }

        return copy;
    }
}
