namespace RacingGame.Physics.Setup;

/// <summary>
/// Réglage mécanique d'une voiture : valeur par identifiant de réglage (<see cref="SetupCatalog"/>), dans l'unité du réglage.
/// Un réglage absent de la liste garde sa valeur d'origine ; la liste vide est le réglage d'origine, et son application laisse
/// le manifeste identique au bit près. Immuable.
/// </summary>
public sealed class VehicleSetup
{
    private readonly Dictionary<string, double> _values;

    private VehicleSetup(Dictionary<string, double> values) => _values = values;

    /// <summary>Le réglage d'origine : aucune valeur.</summary>
    public static VehicleSetup Origin { get; } = new(new Dictionary<string, double>(StringComparer.Ordinal));

    /// <summary>Valeurs réglées, par identifiant.</summary>
    public IReadOnlyDictionary<string, double> Values => _values;

    public bool IsOrigin => _values.Count == 0;

    /// <summary>Réglage portant ces valeurs ; une valeur non finie ou un identifiant vide est ignoré.</summary>
    public static VehicleSetup Of(IEnumerable<KeyValuePair<string, double>> values)
    {
        Dictionary<string, double> kept = new(StringComparer.Ordinal);
        foreach ((string id, double value) in values)
            if (!string.IsNullOrWhiteSpace(id) && double.IsFinite(value)) kept[id] = value;
        return kept.Count == 0 ? Origin : new VehicleSetup(kept);
    }

    /// <summary>Ce réglage avec <paramref name="id"/> fixé à <paramref name="value"/>.</summary>
    public VehicleSetup With(string id, double value) => Of(_values.Append(new KeyValuePair<string, double>(id, value)));

    /// <summary>Ce réglage sans <paramref name="id"/> : le réglage revient à sa valeur d'origine.</summary>
    public VehicleSetup Without(string id) => _values.ContainsKey(id)
        ? Of(_values.Where(pair => pair.Key != id)) : this;
}
