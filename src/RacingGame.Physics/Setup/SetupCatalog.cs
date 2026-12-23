using System.Text.Json;
using System.Text.Json.Nodes;

namespace RacingGame.Physics.Setup;

/// <summary>
/// Un réglage mécanique connu du jeu : identifiant (suffixé par l'unité), libellé, unité d'affichage, et la façon dont il se lit
/// et s'écrit dans le bloc <c>physics</c> d'un manifeste de véhicule. Générique : aucune règle propre à une voiture ; la
/// voiture ne le propose que si elle déclare ses bornes (<c>setup</c>) et porte la donnée physique qu'il règle.
/// </summary>
public sealed class SetupDefinition
{
    internal SetupDefinition(string id, string label, string unit, Func<JsonObject, double?> readOrigin, Action<JsonObject, double> write)
    {
        Id = id;
        Label = label;
        Unit = unit;
        ReadOrigin = readOrigin;
        Write = write;
    }

    public string Id { get; }
    public string Label { get; }
    /// <summary>Unité d'affichage et de saisie (bornes, pas et valeurs du bloc <c>setup</c> sont exprimés dans cette unité).</summary>
    public string Unit { get; }

    /// <summary>Valeur d'origine lue dans le bloc <c>physics</c> ; null si la voiture n'a pas la donnée physique.</summary>
    internal Func<JsonObject, double?> ReadOrigin { get; }

    /// <summary>Écrit la valeur (unité d'affichage) dans le bloc <c>physics</c> ; ne touche que des clés déjà présentes (ou ses sous-objets).</summary>
    internal Action<JsonObject, double> Write { get; }
}

/// <summary>Table des réglages connus (voir <c>content/vehicles/README.md</c>, « Réglages du garage »).</summary>
public static class SetupCatalog
{
    /// <summary>Traînée de l'aileron : part d'augmentation de la traînée de la carte aéro par part d'appui arrière ajouté (estimation, rapport appui/traînée d'un aileron de GT autour de 6 à 8).</summary>
    public const double WingDragPerDownforce = 0.12;

    private static readonly SetupDefinition[] _all = Build();

    public static IReadOnlyList<SetupDefinition> All => _all;

    public static SetupDefinition? Find(string id)
    {
        foreach (SetupDefinition definition in _all)
            if (string.Equals(definition.Id, id, StringComparison.Ordinal)) return definition;
        return null;
    }

    private static SetupDefinition[] Build()
    {
        List<SetupDefinition> list = [];
        foreach ((string axle, string suffix, string word) in new[] { ("front", "Front", "avant"), ("rear", "Rear", "arrière") })
        {
            list.Add(Scalar($"tirePressure{suffix}Kpa", $"Pneus : pression à froid {word}", "kPa", 100, ["tires", axle + "Model", "thermal", "coldPressureBar"]));
            list.Add(Scalar($"spring{suffix}NPerMm", $"Suspension : ressort {word}", "N/mm", 0.001, ["suspension", axle, "springRateNPerMeter"],
                fallback: ["suspension", "springRateNPerMeter"]));
            list.Add(Scalar($"heaveSpring{suffix}NPerMm", $"Suspension : troisième ressort {word}", "N/mm", 0.001, ["suspension", axle, "heaveSpring", "rateNPerMeter"]));
            list.Add(Scalar($"antiRoll{suffix}NPerMm", $"Suspension : barre antiroulis {word}", "N/mm", 0.001, ["suspension", axle, "antiRollRateNPerMeter"], allowZero: true));
            list.Add(Damper($"damperSlowCompression{suffix}NsPerMeter", $"Amortisseur : compression lente {word}", axle, "slowCompressionNsPerMeter"));
            list.Add(Damper($"damperFastCompression{suffix}NsPerMeter", $"Amortisseur : compression rapide {word}", axle, "fastCompressionNsPerMeter"));
            list.Add(Damper($"damperSlowRebound{suffix}NsPerMeter", $"Amortisseur : détente lente {word}", axle, "reboundNsPerMeter"));
            list.Add(Damper($"damperFastRebound{suffix}NsPerMeter", $"Amortisseur : détente rapide {word}", axle, "reboundFastNsPerMeter"));
            list.Add(Camber($"camber{suffix}Deg", $"Géométrie : carrossage {word}", axle));
            list.Add(Toe($"toe{suffix}Deg", $"Géométrie : pincement {word}", axle));
            list.Add(Scalar($"rideHeight{suffix}Mm", $"Hauteur de caisse {word} (référence aéro)", "mm", 1000, ["aerodynamics", axle + "ReferenceHeightMeters"]));
        }

        list.Add(RearWing());
        list.Add(DiffPreload());
        list.Add(BrakeBias());
        list.Add(Scalar("finalDriveRatio", "Transmission : rapport final", "", 1, ["gearbox", "finalDriveRatio"]));
        return [.. list];
    }

    // ---- Liaisons au manifeste ----

    private static SetupDefinition Scalar(string id, string label, string unit, double factor, string[] path, string[]? fallback = null, bool allowZero = false) => new(id, label, unit,
        physics => Positive(Number(Walk(physics, path[..^1]), path[^1]) ?? (fallback is null ? null : Number(Walk(physics, fallback[..^1]), fallback[^1])), allowZero, factor),
        (physics, value) => Set(Ensure(physics, path[..^1]), path[^1], value / factor));

    private static SetupDefinition Damper(string id, string label, string axle, string key) => new(id, label, "N·s/m",
        physics => Positive(Number(Dampers(physics, axle), key), false, 1),
        (physics, value) =>
        {
            JsonObject suspension = Ensure(physics, ["suspension"]);
            JsonObject axleBlock = Ensure(suspension, [axle]);
            // L'essieu hérite du bloc commun entier : le copier avant d'en changer une pente.
            if (axleBlock["hydraulicDampers"] is not JsonObject own)
            {
                own = suspension["hydraulicDampers"] is JsonObject shared ? (JsonObject)shared.DeepClone() : new JsonObject();
                axleBlock["hydraulicDampers"] = own;
            }

            Set(own, key, value);
        });

    private static JsonObject? Dampers(JsonObject physics, string axle)
    {
        JsonObject? suspension = Walk(physics, ["suspension"]);
        return suspension?[axle] is JsonObject block && block["hydraulicDampers"] is JsonObject own ? own : suspension?["hydraulicDampers"] as JsonObject;
    }

    private static SetupDefinition Camber(string id, string label, string axle) => new(id, label, "°",
        physics => ReadAxis(physics, axle) is { } axis ? Math.Round(axis.Camber * 180 / Math.PI, 6) : null,
        (physics, value) =>
        {
            (double Camber, double Toe) current = ReadAxis(physics, axle) ?? (0, 0);
            WriteAxis(physics, axle, value * Math.PI / 180, current.Toe);
        });

    private static SetupDefinition Toe(string id, string label, string axle) => new(id, label, "°",
        physics => ReadAxis(physics, axle) is { } axis ? Math.Round(axis.Toe * 180 / Math.PI, 6) : null,
        (physics, value) =>
        {
            (double Camber, double Toe) current = ReadAxis(physics, axle) ?? (0, 0);
            WriteAxis(physics, axle, current.Camber, value * Math.PI / 180);
        });

    /// <summary>Carrossage (positif = haut de la roue vers l'extérieur) et pincement (positif = convergent) de l'axe de roue du côté gauche, comme <c>KinematicPose</c>.</summary>
    private static (double Camber, double Toe)? ReadAxis(JsonObject physics, string axle)
    {
        if (Walk(physics, ["suspension", axle, "kinematics"]) is not { } kinematics) return null;
        double x = 0, y = 1, z = 0;
        if (kinematics["wheelAxis"] is { } node)
        {
            if (node is not JsonArray { Count: 3 } axis || axis.Any(item => item is null || item.GetValueKind() != JsonValueKind.Number)) return null;
            x = axis[0]!.GetValue<double>();
            y = axis[1]!.GetValue<double>();
            z = axis[2]!.GetValue<double>();
        }

        double length = Math.Sqrt(x * x + y * y + z * z);
        return length < 1e-9 ? null : (-Math.Asin(Math.Clamp(z / length, -1, 1)), Math.Atan2(x, y));
    }

    private static void WriteAxis(JsonObject physics, string axle, double camber, double toe)
    {
        JsonObject kinematics = Ensure(physics, ["suspension", axle, "kinematics"]);
        kinematics["wheelAxis"] = new JsonArray(
            JsonValue.Create(Math.Round(Math.Cos(camber) * Math.Sin(toe), 7)),
            JsonValue.Create(Math.Round(Math.Cos(camber) * Math.Cos(toe), 7)),
            JsonValue.Create(Math.Round(-Math.Sin(camber), 7)));
    }

    /// <summary>Appui arrière de la carte aéro (<c>aeroMap.rearDownforceScale</c>) en pour cent ; la traînée suit (<see cref="WingDragPerDownforce"/>).</summary>
    private static SetupDefinition RearWing() => new("rearWingPercent", "Aérodynamique : aileron arrière (appui arrière)", "%",
        physics => Walk(physics, ["aerodynamics", "aeroMap"]) is { } map ? Math.Round((Number(map, "rearDownforceScale") ?? 1) * 100, 6) : null,
        (physics, value) =>
        {
            JsonObject map = Ensure(physics, ["aerodynamics", "aeroMap"]);
            double before = Number(map, "rearDownforceScale") ?? 1, after = value / 100;
            Set(map, "rearDownforceScale", after);
            Set(map, "dragScale", (Number(map, "dragScale") ?? 1) * (1 + WingDragPerDownforce * (after - before)));
        });

    /// <summary>Précharge du différentiel arrière : celle de l'autobloquant à rampes s'il en a un, sinon <c>preloadNm</c> du différentiel.</summary>
    private static SetupDefinition DiffPreload() => new("diffPreloadNm", "Différentiel arrière : précharge", "N·m",
        physics => Number(PreloadHolder(physics), "preloadNm") is { } preload && preload >= 0 ? Math.Round(preload, 6) : null,
        (physics, value) => { if (PreloadHolder(physics) is { } holder) Set(holder, "preloadNm", value); });

    private static JsonObject? PreloadHolder(JsonObject physics)
    {
        JsonObject? rear = Walk(physics, ["differentials", "rear"]);
        return rear?["rampLsd"] is JsonObject ramp && ramp.ContainsKey("preloadNm") ? ramp : rear;
    }

    /// <summary>Répartition de freinage de base : part du couple de frein à l'avant (%), couple total conservé.</summary>
    private static SetupDefinition BrakeBias() => new("brakeBiasFrontPercent", "Freins : répartition de base (part avant)", "%",
        physics =>
        {
            double front = Number(physics, "frontBrakeTorqueNm") ?? 0, rear = Number(physics, "rearBrakeTorqueNm") ?? 0;
            return front > 0 && rear > 0 ? Math.Round(100 * front / (front + rear), 6) : null;
        },
        (physics, value) =>
        {
            double total = (Number(physics, "frontBrakeTorqueNm") ?? 0) + (Number(physics, "rearBrakeTorqueNm") ?? 0);
            double front = Math.Round(total * value / 100, 3);
            Set(physics, "frontBrakeTorqueNm", front);
            Set(physics, "rearBrakeTorqueNm", Math.Round(total - front, 3));
        });

    // ---- JSON ----

    private static double? Positive(double? raw, bool allowZero, double factor) =>
        raw is { } value && double.IsFinite(value) && (allowZero ? value >= 0 : value > 0) ? Math.Round(value * factor, 6) : null;

    internal static JsonObject? Walk(JsonObject? from, string[] path)
    {
        JsonObject? current = from;
        foreach (string key in path) current = current?[key] as JsonObject;
        return current;
    }

    internal static double? Number(JsonObject? owner, string key) =>
        owner is not null && owner.TryGetPropertyValue(key, out JsonNode? node) && node is not null && node.GetValueKind() == JsonValueKind.Number
            ? node.GetValue<double>() : null;

    private static JsonObject Ensure(JsonObject from, string[] path)
    {
        JsonObject current = from;
        foreach (string key in path)
        {
            if (current[key] is not JsonObject child)
            {
                child = new JsonObject();
                current[key] = child;
            }

            current = child;
        }

        return current;
    }

    private static void Set(JsonObject owner, string key, double value) => owner[key] = JsonValue.Create(Math.Round(value, 7));
}
