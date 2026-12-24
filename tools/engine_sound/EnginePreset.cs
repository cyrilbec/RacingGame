using System.Globalization;
using System.Text.Json;
using RacingGame.Audio;

namespace EngineSound;

/// <summary>Un moteur réglable : la section <c>audio.engineSynth</c> du véhicule et ses régimes (bloc physique).</summary>
public sealed class EnginePreset
{
    public required string Name { get; init; }
    public required EngineSynthSpec Spec { get; init; }
    /// <summary>Sons hors moteur et place des sources : section <c>audio.carSynth</c>.</summary>
    public CarSynthSpec Car { get; init; } = new();
    public double IdleRpm { get; init; } = 1200;
    public double RedlineRpm { get; init; } = 8500;

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0} ({1}-{2} tr/min)", Name, IdleRpm, RedlineRpm);
}

/// <summary>Curseurs de l'interface : propriété de <see cref="EngineSynthSpec"/>, libellé et bornes.</summary>
public sealed record Tunable(string Group, string Property, string Label, double Min, double Max)
{
    /// <summary>Choix nommés, dans l'ordre des valeurs ; vide pour un curseur.</summary>
    public string[] Choices { get; init; } = [];

    public static readonly Tunable[] All =
    [
        new("Combustion", nameof(EngineSynthSpec.Sharpness), "Raideur de la bouffée", 0, 1),
        new("Combustion", nameof(EngineSynthSpec.BlowdownMs), "Détente (ms)", 0.3, 6),
        new("Combustion", nameof(EngineSynthSpec.Crack), "Claquement en charge", 0, 3),
        new("Combustion", nameof(EngineSynthSpec.CycleJitter), "Irrégularité entre cycles", 0, 0.5),
        new("Combustion", nameof(EngineSynthSpec.CylinderSpread), "Différence entre cylindres", 0, 0.5),
        new("Combustion", nameof(EngineSynthSpec.Turbulence), "Souffle des gaz", 0, 2),
        new("Combustion", nameof(EngineSynthSpec.OffLoadLevel), "Niveau à vide", 0.05, 1),
        new("Échappement", nameof(EngineSynthSpec.HeaderMeters), "Tubes primaires (m)", 0.2, 1.6),
        new("Échappement", nameof(EngineSynthSpec.HeaderSpreadMeters), "Inégalité des primaires (m)", 0, 0.4),
        new("Échappement", nameof(EngineSynthSpec.CollectorMeters), "Collecteur (m)", 0.1, 2),
        new("Échappement", nameof(EngineSynthSpec.ChamberMeters), "Chambre de détente (m)", 0.05, 1.5),
        new("Échappement", nameof(EngineSynthSpec.ChamberGain), "Résonance de la chambre", 0, 1.2),
        new("Échappement", nameof(EngineSynthSpec.TailpipeMeters), "Sortie (m)", 0.1, 3),
        new("Échappement", nameof(EngineSynthSpec.Muffler), "Silencieux", 0, 1),
        new("Échappement", nameof(EngineSynthSpec.Radiation), "Mordant", 0, 4),
        new("Échappement", nameof(EngineSynthSpec.Drive), "Saturation", 0.2, 6),
        new("Échappement", nameof(EngineSynthSpec.BankSkew), "Écart de longueur entre bancs", 0, 0.8),
        new("Échappement", nameof(EngineSynthSpec.BankBalance), "Écart de niveau entre bancs", 0, 1),
        new("Échappement", nameof(EngineSynthSpec.Density), "Densité", 0.1, 6),
        new("Échappement", nameof(EngineSynthSpec.LiftLevel), "Niveau pied levé", 0.05, 1),
        new("Échappement", nameof(EngineSynthSpec.Dynamics), "Montée du niveau avec le régime", -1, 2),
        new("Échappement", nameof(EngineSynthSpec.Turbine), "Étouffement par turbo", 0, 1),
        new("Échappement", nameof(EngineSynthSpec.Width), "Largeur stéréo", 0, 1),
        new("Échappement", nameof(EngineSynthSpec.Roughness), "Irrégularité du niveau", 0, 1),
        new("Échappement", nameof(EngineSynthSpec.LowDb), "Graves (dB)", -15, 15),
        new("Échappement", nameof(EngineSynthSpec.PresenceDb), "Présence (dB)", -15, 15),
        new("Échappement", nameof(EngineSynthSpec.AirDb), "Air (dB)", -15, 20),
        new("Échappement", nameof(EngineSynthSpec.IdleSpread), "Ralenti irrégulier", 0, 1),
        new("Échappement", nameof(EngineSynthSpec.LiftHz), "Coupure pied levé (Hz)", 300, 20000),
        new("Échappement", nameof(EngineSynthSpec.ExhaustValve), "Clapet", 0, 2) { Choices = ["toujours ouvert", "toujours fermé", "selon le régime"] },
        new("Échappement", nameof(EngineSynthSpec.ValveOpensRpm), "Ouverture du clapet (tr/min)", 500, 15000),
        new("Échappement", nameof(EngineSynthSpec.ValveOpenOnStart), "Clapet ouvert au démarrage", 0, 1) { Choices = ["non", "oui"] },
        new("Admission et mécanique", nameof(EngineSynthSpec.IntakeLevel), "Admission", 0, 2),
        new("Admission et mécanique", nameof(EngineSynthSpec.IntakeMeters), "Conduit d'admission (m)", 0.1, 1),
        new("Admission et mécanique", nameof(EngineSynthSpec.Mechanical), "Bruits mécaniques", 0, 1),
        new("Admission et mécanique", nameof(EngineSynthSpec.Body), "Grondement du bloc", 0, 2),
        new("Détonations", nameof(EngineSynthSpec.Pops), "Détonations", 0, 1),
        new("Détonations", nameof(EngineSynthSpec.Misfire), "Ratés en décélération", 0, 0.8),
        new("Détonations", nameof(EngineSynthSpec.PopRate), "Fréquence", 0, 4),
        new("Détonations", nameof(EngineSynthSpec.PopCracks), "Claquements par détonation", 1, 8),
        new("Détonations", nameof(EngineSynthSpec.PopSpreadMs), "Étalement (ms)", 1, 60),
        new("Détonations", nameof(EngineSynthSpec.PopSharpness), "Sécheresse", 0.2, 4),
        new("Détonations", nameof(EngineSynthSpec.PopSize), "Taille", 0, 3),
        new("Détonations", nameof(EngineSynthSpec.Bangs), "Part de coups de canon", 0, 1),
        new("Détonations", nameof(EngineSynthSpec.PopPitch), "Hauteur", 0.3, 3),
        new("Détonations", nameof(EngineSynthSpec.PopCrack), "Souffle du claquement", 0, 3),
        new("Détonations", nameof(EngineSynthSpec.PopWhump), "Coup sourd", 0, 2),
        new("Détonations", nameof(EngineSynthSpec.PopTone), "Note", 0, 2),
        new("Suralimentation", nameof(EngineSynthSpec.Induction), "Type", 0, 2) { Choices = ["atmosphérique", "turbo", "compresseur"] },
        new("Suralimentation", nameof(EngineSynthSpec.BoostBar), "Pression maximale (bar)", 0, 4),
        new("Suralimentation", nameof(EngineSynthSpec.Whine), "Sifflement", 0, 2),
        new("Suralimentation", nameof(EngineSynthSpec.WhinePitch), "Hauteur du sifflement", 0.3, 2),
        new("Suralimentation", nameof(EngineSynthSpec.TurboLagSeconds), "Temps de réponse (s)", 0.02, 3),
        new("Suralimentation", nameof(EngineSynthSpec.BlowOff), "Soupape de décharge", 0, 2) { Choices = ["aucune", "décharge franche", "pompage"] },
        new("Suralimentation", nameof(EngineSynthSpec.BlowOffLevel), "Niveau de la décharge", 0, 2),
        new("Suralimentation", nameof(EngineSynthSpec.FlutterHz), "Cadence du pompage (Hz)", 4, 40),
        new("Suralimentation", nameof(EngineSynthSpec.FlutterPitchHz), "Hauteur au début (Hz)", 80, 3000),
        new("Suralimentation", nameof(EngineSynthSpec.FlutterPitchEndHz), "Hauteur à la fin (Hz)", 40, 3000),
        new("Suralimentation", nameof(EngineSynthSpec.FlutterSeconds), "Durée du pompage (s)", 0.1, 3),
        new("Suralimentation", nameof(EngineSynthSpec.FlutterHiss), "Souffle du pompage", 0, 2),
        new("Suralimentation", nameof(EngineSynthSpec.RecoveryWhine), "Sifflement de la récupération électrique", 0, 2),
        new("Vie du moteur", nameof(EngineSynthSpec.HeatEffect), "Effet de la température", 0, 2),
        new("Vie du moteur", nameof(EngineSynthSpec.TractionSkip), "Antipatinage : papillon (0) ou allumages sautés (1)", 0, 1),
        new("Vie du moteur", nameof(EngineSynthSpec.Relight), "Claquement après une coupure", 0, 2),
        new("Vie du moteur", nameof(EngineSynthSpec.CrankShake), "Vibration du vilebrequin", 0, 4),
        new("Habitacle", nameof(EngineSynthSpec.CabinExhaust), "Échappement par l'air", 0, 2),
        new("Habitacle", nameof(EngineSynthSpec.CabinStructure), "Moteur par la coque", 0, 2),
        new("Habitacle", nameof(EngineSynthSpec.CabinHz), "Coupure de l'air (Hz)", 300, 8000),
        new("Habitacle", nameof(EngineSynthSpec.CabinBoomDb), "Résonances (dB)", 0, 18),
        new("Niveau", nameof(EngineSynthSpec.Gain), "Niveau du moteur en jeu", 0, 3)
    ];

    private System.Reflection.PropertyInfo Info => typeof(EngineSynthSpec).GetProperty(Property)!;

    public double Get(EngineSynthSpec spec) => Convert.ToDouble(Info.GetValue(spec), CultureInfo.InvariantCulture);
    public void Set(EngineSynthSpec spec, double value) =>
        Info.SetValue(spec, Info.PropertyType.IsEnum ? Enum.ToObject(Info.PropertyType, (int)value) : value);

    private string Json(EngineSynthSpec spec) => Info.PropertyType.IsEnum
        ? $"\"{Info.GetValue(spec)!.ToString()!.ToLowerInvariant()}\"" : Math.Round(Get(spec), 3).ToString(CultureInfo.InvariantCulture);

    /// <summary>Section JSON écrite dans <c>vehicle.json</c>.</summary>
    public static string ToJson(EngineSynthSpec s, string indent, string newLine)
    {
        List<string> lines =
        [
            "\"enabled\": true",
            $"\"firingOrder\": {JsonSerializer.Serialize(s.FiringOrder)}",
            $"\"bankOfCylinder\": {JsonSerializer.Serialize(s.BankOfCylinder)}"
        ];
        if (s.BankOfCylinder.Contains(1)) lines.Add($"\"bankAngleDeg\": {s.BankAngleDeg.ToString(CultureInfo.InvariantCulture)}");
        if (s.FiringIntervals.Length > 0) lines.Add($"\"firingIntervals\": {JsonSerializer.Serialize(s.FiringIntervals)}");
        if (s.CylinderPattern.Length > 0) lines.Add($"\"cylinderPattern\": {JsonSerializer.Serialize(s.CylinderPattern)}");
        if (s.HeaderPattern.Length > 0) lines.Add($"\"headerPattern\": {JsonSerializer.Serialize(s.HeaderPattern)}");
        lines.AddRange(All.Select(t => $"\"{char.ToLowerInvariant(t.Property[0])}{t.Property[1..]}\": {t.Json(s)}"));
        return Object(lines, indent, newLine);
    }

    /// <summary>Section <c>audio.carSynth</c> écrite dans <c>vehicle.json</c>.</summary>
    public static string ToJson(CarSynthSpec s, string indent, string newLine) =>
        Object(CarSynthSpec.Fields.Select(f => $"\"{f.Key}\": {Math.Round(f.Get(s), 3).ToString(CultureInfo.InvariantCulture)}"), indent, newLine);

    private static string Object(IEnumerable<string> lines, string indent, string newLine) =>
        "{" + newLine + string.Join("," + newLine, lines.Select(l => indent + "  " + l)) + newLine + indent + "}";
}
