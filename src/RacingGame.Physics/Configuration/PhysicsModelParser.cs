using System.Text.Json;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Chassis;

namespace RacingGame.Physics.Configuration;

/// <summary>
/// Lecture du bloc optionnel <c>physicsModel</c> du manifeste (contrat C1 du plan 107, chargement) : un bloc absent laisse le mode historique ;
/// un bloc inconnu, incomplet ou invalide est refusé par un message qui nomme le chemin JSON, sans conversion silencieuse.
/// Les paramètres forment une liste fermée (contrat C6) : aucun paramètre dérivé, aucun paramètre sans essai d'identification.
/// </summary>
internal static class PhysicsModelParser
{
    internal const string Root = "physicsModel";

    /// <summary>Paramètres dérivés (jamais saisis) : angle et exposant de pic, longueurs de relaxation, adhérence statique, raideur de glissement, amortissement latéral, rétention du couple.</summary>
    private static readonly string[] Derived =
    [
        "peakSlipAngleDegrees", "peakSlipAngleLoadExponent", "longitudinalRelaxationLengthMeters", "lateralRelaxationLengthMeters",
        "staticGripMultiplier", "longitudinalSlipStiffness", "carcassLateralDampingRatio", "roadTorqueRetention"
    ];

    private readonly record struct Parameter(string Key, double Min, double Max, bool Required);

    /// <summary>Paramètres d'un essieu, dans l'ordre où le premier manquant est nommé. Bornes physiques, SI.</summary>
    private static readonly Parameter[] AxleParameters =
    [
        new("brushStiffnessLongitudinalNPerM2", 1e5, 1e9, true),
        new("brushStiffnessLateralNPerM2", 1e5, 1e9, true),
        new("carcassLongitudinalStiffnessNPerM", 1e3, 1e7, true),
        new("carcassLateralStiffnessNPerM", 1e3, 1e7, true),
        new("carcassTorsionalStiffnessNmPerRad", 1, 1e6, true),
        new("radialNonlinearityPerM", 0, 1000, false),
        new("camberThrustPerRad", 0, 20, false),
        new("camberOptimumRad", 0, 0.2, false),
        new("camberCurvaturePerRad2", 0, 1e5, false),
        new("mountToeLateralRadPerN", -1e-4, 1e-4, false),
        new("mountToeLongitudinalRadPerN", -1e-4, 1e-4, false),
        new("mountCamberLateralRadPerN", -1e-4, 1e-4, false),
        new("mountSetbackLongitudinalMPerN", -1e-5, 1e-5, false),
        new("mountTimeConstantSeconds", 1e-3, 1, false)
    ];

    /// <summary>Clés de pression (MF-Tyre 6.1, plan 123), acceptées avec <c>tireModel = "discreteBrush"</c> seulement.</summary>
    private static readonly Parameter[] PressureParameters =
    [
        new("pressureRadialStiffnessFactor", 0, 1, false),
        new("pressureCarcassLongitudinalFactor", -1, 2, false),
        new("pressureCarcassLateralFactor", -1, 2, false),
        new("pressureGripLongitudinalLinear", -1, 1, false),
        new("pressureGripLongitudinalQuadratic", -1, 1, false),
        new("pressureGripLateralLinear", -1, 1, false),
        new("pressureGripLateralQuadratic", -1, 1, false)
    ];

    /// <summary>Clés d'essieu retirées (plan 120) : la raideur, l'amortissement et la masse non suspendue viennent de <c>unsprungWheel</c>.</summary>
    private static readonly string[] RemovedAxleKeys = ["radialStiffnessNPerM", "radialDampingNsPerM", "unsprungMassKg"];

    private const string BrakeMount = "brakeMount";

    internal static PhysicsModelSpecs Parse(JsonElement block, VehicleConfiguration physics)
    {
        if (block.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{Root} must be an object.");
        RejectKeys(block, Root, ["revision", "front", "rear", "suspension", "tireModel"]);
        TireModelKind tireModel = TireModel(block);

        if (!Find(block, "revision", out JsonElement revisionElement) || revisionElement.ValueKind == JsonValueKind.Null)
            throw new InvalidDataException($"{Root}.revision is required (this build knows revision {PhysicsModelRevision.Current}).");
        if (revisionElement.ValueKind != JsonValueKind.Number || !revisionElement.TryGetInt32(out int revision))
            throw new InvalidDataException($"{Root}.revision must be an integer (this build knows revision {PhysicsModelRevision.Current}).");
        if (revision < 1 || revision > PhysicsModelRevision.Current)
            throw new InvalidDataException($"{Root}.revision {revision} is unknown: this build knows revision {PhysicsModelRevision.Current}.");

        if ((physics.Suspension?.Front?.UnsprungWheel ?? physics.Suspension?.UnsprungWheel) is null ||
            (physics.Suspension?.Rear?.UnsprungWheel ?? physics.Suspension?.UnsprungWheel) is null)
            throw new InvalidDataException("physicsModel : unsprungWheel obligatoire à l'avant et à l'arrière (source unique du radial)");
        PhysicsModelAxleSpecs front = Axle(block, "front", tireModel);
        PhysicsModelAxleSpecs rear = Axle(block, "rear", tireModel);
        PhysicsModelSuspensionProducer producer = Suspension(block, physics);
        return new PhysicsModelSpecs { Revision = revision, Front = front, Rear = rear, SuspensionProducer = producer, TireModel = tireModel };
    }

    private static TireModelKind TireModel(JsonElement block)
    {
        if (!Find(block, "tireModel", out JsonElement element) || element.ValueKind == JsonValueKind.Null) return TireModelKind.BrushCarcass;
        string? text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        if (string.Equals(text, "brushCarcass", StringComparison.OrdinalIgnoreCase)) return TireModelKind.BrushCarcass;
        if (string.Equals(text, "discreteBrush", StringComparison.OrdinalIgnoreCase)) return TireModelKind.DiscreteBrush;
        throw new InvalidDataException($"{Root}.tireModel must be \"brushCarcass\" or \"discreteBrush\".");
    }

    private static PhysicsModelAxleSpecs Axle(JsonElement block, string name, TireModelKind tireModel)
    {
        string path = $"{Root}.{name}";
        if (!Find(block, name, out JsonElement axle) || axle.ValueKind == JsonValueKind.Null)
            throw new InvalidDataException($"{path} is required (axle parameters of the new physics model).");
        if (axle.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{path} must be an object.");
        foreach (string removed in RemovedAxleKeys)
            if (Find(axle, removed, out _))
                throw new InvalidDataException($"{path}.{removed} est retirée : la source unique est physics.suspension.{name}.unsprungWheel.");
        string[] known = [.. AxleParameters.Select(parameter => parameter.Key), BrakeMount, .. PressureParameters.Select(parameter => parameter.Key)];
        foreach (Parameter pressure in PressureParameters)
            if (tireModel != TireModelKind.DiscreteBrush && Find(axle, pressure.Key, out _))
                throw new InvalidDataException($"{path}.{pressure.Key} exige {Root}.tireModel = \"discreteBrush\".");
        RejectKeys(axle, path, known);
        foreach (Parameter parameter in AxleParameters)
            if (parameter.Required && (!Find(axle, parameter.Key, out JsonElement present) || present.ValueKind == JsonValueKind.Null))
                throw new InvalidDataException($"{path}.{parameter.Key} is required.");

        Dictionary<string, float> values = new(StringComparer.Ordinal);
        foreach (Parameter parameter in AxleParameters)
        {
            if (!Find(axle, parameter.Key, out JsonElement element) || element.ValueKind == JsonValueKind.Null) continue;
            if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out double value) || !double.IsFinite(value))
                throw new InvalidDataException($"{path}.{parameter.Key} must be a finite number.");
            if (value < parameter.Min || value > parameter.Max)
                throw new InvalidDataException($"{path}.{parameter.Key} = {value:R} is outside [{parameter.Min:R}, {parameter.Max:R}] (SI units).");
            values[parameter.Key] = (float)value;
        }
        foreach (Parameter parameter in PressureParameters)
        {
            if (!Find(axle, parameter.Key, out JsonElement element) || element.ValueKind == JsonValueKind.Null) continue;
            if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out double value) || !double.IsFinite(value))
                throw new InvalidDataException($"{path}.{parameter.Key} must be a finite number.");
            if (value < parameter.Min || value > parameter.Max)
                throw new InvalidDataException($"{path}.{parameter.Key} = {value:R} is outside [{parameter.Min:R}, {parameter.Max:R}].");
            values[parameter.Key] = (float)value;
        }
        bool? inboard = null;
        if (Find(axle, BrakeMount, out JsonElement mount) && mount.ValueKind != JsonValueKind.Null)
        {
            string? text = mount.ValueKind == JsonValueKind.String ? mount.GetString() : null;
            if (!string.Equals(text, "inboard", StringComparison.OrdinalIgnoreCase) && !string.Equals(text, "outboard", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{path}.{BrakeMount} must be \"inboard\" or \"outboard\".");
            inboard = string.Equals(text, "inboard", StringComparison.OrdinalIgnoreCase);
        }
        return new PhysicsModelAxleSpecs
        {
            BrushStiffnessLongitudinalNPerM2 = values["brushStiffnessLongitudinalNPerM2"],
            BrushStiffnessLateralNPerM2 = values["brushStiffnessLateralNPerM2"],
            CarcassLongitudinalStiffnessNPerM = values["carcassLongitudinalStiffnessNPerM"],
            CarcassLateralStiffnessNPerM = values["carcassLateralStiffnessNPerM"],
            CarcassTorsionalStiffnessNmPerRad = values["carcassTorsionalStiffnessNmPerRad"],
            RadialNonlinearityPerM = Optional(values, "radialNonlinearityPerM"),
            CamberThrustPerRad = Optional(values, "camberThrustPerRad"),
            CamberOptimumRad = Optional(values, "camberOptimumRad"),
            CamberCurvaturePerRad2 = Optional(values, "camberCurvaturePerRad2"),
            MountToeLateralRadPerN = values.GetValueOrDefault("mountToeLateralRadPerN"),
            MountToeLongitudinalRadPerN = values.GetValueOrDefault("mountToeLongitudinalRadPerN"),
            MountCamberLateralRadPerN = values.GetValueOrDefault("mountCamberLateralRadPerN"),
            MountSetbackLongitudinalMPerN = values.GetValueOrDefault("mountSetbackLongitudinalMPerN"),
            MountTimeConstantSeconds = values.TryGetValue("mountTimeConstantSeconds", out float tau) ? tau : (float)Components.Chassis.MountComplianceDynamics.DefaultTau,
            BrakeInboard = inboard,
            PressureRadialStiffnessFactor = values.GetValueOrDefault("pressureRadialStiffnessFactor"),
            PressureCarcassLongitudinalFactor = values.GetValueOrDefault("pressureCarcassLongitudinalFactor"),
            PressureCarcassLateralFactor = values.GetValueOrDefault("pressureCarcassLateralFactor"),
            PressureGripLongitudinalLinear = values.GetValueOrDefault("pressureGripLongitudinalLinear"),
            PressureGripLongitudinalQuadratic = values.GetValueOrDefault("pressureGripLongitudinalQuadratic"),
            PressureGripLateralLinear = values.GetValueOrDefault("pressureGripLateralLinear"),
            PressureGripLateralQuadratic = values.GetValueOrDefault("pressureGripLateralQuadratic")
        };
    }

    private static float? Optional(Dictionary<string, float> values, string key) => values.TryGetValue(key, out float value) ? value : null;

    /// <summary>Bloc <c>suspension</c> : absent = historique ; <c>producer</c> « tables » exige les tables de cinématique des deux essieux, « linkage » en plus un essieu lié (<c>kinematics.linked</c>).</summary>
    private static PhysicsModelSuspensionProducer Suspension(JsonElement block, VehicleConfiguration physics)
    {
        string path = $"{Root}.suspension";
        if (!Find(block, "suspension", out JsonElement suspension) || suspension.ValueKind == JsonValueKind.Null)
            return PhysicsModelSuspensionProducer.Historical;
        if (suspension.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{path} must be an object.");
        RejectKeys(suspension, path, ["producer"]);
        if (!Find(suspension, "producer", out JsonElement producer) || producer.ValueKind == JsonValueKind.Null)
            throw new InvalidDataException($"{path}.producer is required (\"tables\").");
        string? text = producer.ValueKind == JsonValueKind.String ? producer.GetString() : null;
        bool linkage = string.Equals(text, "linkage", StringComparison.OrdinalIgnoreCase);
        if (!linkage && !string.Equals(text, "tables", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{path}.producer must be \"tables\" or \"linkage\".");
        string producerName = linkage ? "linkage" : "tables";
        foreach ((string axle, SuspensionKinematicsConfiguration? kinematics) in new[]
                     { ("front", physics.Suspension?.Front?.Kinematics), ("rear", physics.Suspension?.Rear?.Kinematics) })
            if (kinematics is null)
                throw new InvalidDataException($"{path}.producer \"{producerName}\" requires physics.suspension.{axle}.kinematics (kinematic tables are absent).");
        bool anyLinked = physics.Suspension?.Front?.Kinematics?.Linked is not null || physics.Suspension?.Rear?.Kinematics?.Linked is not null;
        if (linkage && !anyLinked)
            throw new InvalidDataException($"{path}.producer \"linkage\" requires a linked axle (physics.suspension.front|rear.kinematics.linked is absent).");
        if (!linkage && anyLinked)
            throw new InvalidDataException($"{path}.producer \"tables\" does not drive a linked axle (physics.suspension.*.kinematics.linked): use \"linkage\".");
        return linkage ? PhysicsModelSuspensionProducer.Linkage : PhysicsModelSuspensionProducer.Tables;
    }

    /// <summary>Refuse un paramètre dérivé, puis toute clé hors de la liste fermée, en nommant le chemin JSON.</summary>
    private static void RejectKeys(JsonElement obj, string path, string[] known)
    {
        foreach (JsonProperty property in obj.EnumerateObject())
            if (Derived.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException($"{path}.{property.Name} is derived by the model and cannot be set in a physicsModel manifest.");
        foreach (JsonProperty property in obj.EnumerateObject())
            if (!known.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException($"{path}.{property.Name} is not a parameter of the physics model (closed list, no identification test).");
    }

    private static bool Find(JsonElement obj, string name, out JsonElement value)
    {
        foreach (JsonProperty property in obj.EnumerateObject())
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) { value = property.Value; return true; }
        value = default;
        return false;
    }
}
