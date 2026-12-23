using System.Text.Json;
using RacingGame.Physics.Components.Tires;

namespace RacingGame.Physics.Configuration;

/// <summary>
/// Lecture de la clé facultative <c>physicsModel.&lt;essieu&gt;.belt</c> (ceinture du pneu, anneau rigide) : parts de masse et d'inertie, puis un mode
/// (fréquence en Hz, taux d'amortissement) par degré de liberté. Clé absente : pas de ceinture. Clé inconnue ou valeur hors bornes : refus,
/// avec le chemin JSON.
/// </summary>
internal static class PhysicsModelBeltParser
{
    internal const string Key = "belt";
    private static readonly string[] Modes = ["rotation", "vertical", "longitudinal", "lateral", "yaw"];

    internal static TireBeltSpecs? Parse(JsonElement axle, string axlePath)
    {
        if (!Find(axle, Key, out JsonElement belt) || belt.ValueKind == JsonValueKind.Null) return null;
        string path = $"{axlePath}.{Key}";
        if (belt.ValueKind != JsonValueKind.Object) throw new InvalidDataException($"{path} must be an object.");
        foreach (JsonProperty property in belt.EnumerateObject())
            if (!Modes.Concat(["massShare", "inertiaShare"]).Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException($"{path}.{property.Name} is not a parameter of the tire belt (massShare, inertiaShare, {string.Join(", ", Modes)}).");
        float massShare = Number(belt, "massShare", path, .01, .4);
        float inertiaShare = Number(belt, "inertiaShare", path, .05, .8);
        TireBeltMode?[] modes = new TireBeltMode?[Modes.Length];
        bool any = false;
        for (int i = 0; i < Modes.Length; i++)
        {
            if (!Find(belt, Modes[i], out JsonElement mode) || mode.ValueKind == JsonValueKind.Null) continue;
            string modePath = $"{path}.{Modes[i]}";
            if (mode.ValueKind != JsonValueKind.Object) throw new InvalidDataException($"{modePath} must be an object.");
            foreach (JsonProperty property in mode.EnumerateObject())
                if (!string.Equals(property.Name, "frequencyHz", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(property.Name, "dampingRatio", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{modePath}.{property.Name} is not a parameter of a belt mode (frequencyHz, dampingRatio).");
            modes[i] = new TireBeltMode(Number(mode, "frequencyHz", modePath, 20, 200), Number(mode, "dampingRatio", modePath, .01, .9));
            any = true;
        }
        if (!any) throw new InvalidDataException($"{path} needs at least one mode ({string.Join(", ", Modes)}).");
        return new TireBeltSpecs(massShare, inertiaShare, modes[0], modes[1], modes[2], modes[3], modes[4]);
    }

    private static float Number(JsonElement obj, string name, string path, double min, double max)
    {
        if (!Find(obj, name, out JsonElement element) || element.ValueKind == JsonValueKind.Null)
            throw new InvalidDataException($"{path}.{name} is required.");
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out double value) || !double.IsFinite(value))
            throw new InvalidDataException($"{path}.{name} must be a finite number.");
        if (value < min || value > max)
            throw new InvalidDataException($"{path}.{name} = {value:R} is outside [{min:R}, {max:R}].");
        return (float)value;
    }

    private static bool Find(JsonElement obj, string name, out JsonElement value)
    {
        foreach (JsonProperty property in obj.EnumerateObject())
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) { value = property.Value; return true; }
        value = default;
        return false;
    }
}
