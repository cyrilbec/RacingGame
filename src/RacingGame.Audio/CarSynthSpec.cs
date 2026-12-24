using System.Text.Json;

namespace RacingGame.Audio;

/// <summary>Un réglage de <see cref="CarSynthSpec"/> : clé du manifeste, rubrique et libellé de l'atelier, bornes et accès.</summary>
public sealed record CarSynthField(string Key, string Group, string Label, double Min, double Max,
    Func<CarSynthSpec, double> Get, Action<CarSynthSpec, double> Set);

/// <summary>
/// Section <c>audio.carSynth</c> de <c>vehicle.json</c> : sons de la voiture hors moteur (boîte, pneus, air, caisse) et place des
/// sources sur la caisse. Absente, les valeurs par défaut servent. Modifiable, pour que l'atelier règle le même objet que le jeu.
/// </summary>
public sealed class CarSynthSpec
{
    // Boîte : pignons droits (riches et chantants) ou hélicoïdaux (doux).
    public double GearWhine { get; set; } = .3;
    public double GearStraight { get; set; } = .8;
    /// <summary>Somme des dents d'un couple de pignons : avec le rapport, elle donne la fréquence d'engrènement.</summary>
    public double GearTeeth { get; set; } = 50;
    public double FinalWhine { get; set; } = .7;
    public double FinalTeeth { get; set; } = 15;
    public double GearRattle { get; set; } = .4;
    public double ShiftLevel { get; set; } = .6;
    public double ShiftAir { get; set; } = .4;

    /// <summary>Élasticité de la transmission (<see cref="DrivelineFeel"/>) : fréquence d'oscillation au rapport 1, en Hz ; 0 : rigide.</summary>
    public double ShaftHz { get; set; } = 19;
    public double ShaftDamping { get; set; } = .1;
    /// <summary>Jeu de la transmission, en degrés de vilebrequin au rapport 1 : il se rattrape d'un choc quand le couple change de sens.</summary>
    public double ShaftLash { get; set; } = 9;
    /// <summary>Freinage maximal du moteur par l'embrayage, en milliers de tr/min par seconde.</summary>
    public double ClutchGrip { get; set; } = 35;
    /// <summary>Temps où le moteur reste libre pendant une montée de rapport, en secondes.</summary>
    public double ShiftHold { get; set; } = .06;
    /// <summary>Secousse de la transmission transmise à la caisse : coup sourd à la coupure, puis vibration du rebond.</summary>
    public double ShiftJolt { get; set; } = .7;

    public double Squeal { get; set; } = .5;
    public double SquealHz { get; set; } = 780;
    public double Scrub { get; set; } = .7;
    public double Roll { get; set; } = .5;
    public double RollHz { get; set; } = 850;
    /// <summary>Dents du vibreur et méplats, sol meuble (gravier, herbe, sable), freins.</summary>
    public double Kerb { get; set; } = .8;
    public double Loose { get; set; } = .7;
    public double Brakes { get; set; } = .4;

    public double Wind { get; set; } = .5;
    public double WindHz { get; set; } = 600;
    public double Whistle { get; set; } = .15;
    /// <summary>Habitacle ouvert, de 0 à 1 : le vent y entre sans filtre.</summary>
    public double OpenCockpit { get; set; }

    public double Rattle { get; set; } = .4;
    public double Thump { get; set; } = .5;

    // Place des sources (m, repère de la caisse : x vers l'avant depuis le milieu de l'empattement, z depuis le sol).
    public double ExhaustX { get; set; } = -2.2;
    public double ExhaustZ { get; set; } = .35;
    public double IntakeX { get; set; } = -1;
    public double IntakeZ { get; set; } = .9;
    public double GearboxX { get; set; } = -1.3;
    /// <summary>Effet de l'angle d'écoute sur l'échappement : 0 le même partout, 1 sourd et faible devant la voiture.</summary>
    public double Directivity { get; set; } = .7;
    /// <summary>Force des échos sur les murs et sous un pont.</summary>
    public double Echo { get; set; } = .7;

    public double Gain { get; set; } = 1;

    public static readonly CarSynthField[] Fields =
    [
        new("gearWhine", "Boîte", "Sifflement aigu des pignons", 0, 2, s => s.GearWhine, (s, v) => s.GearWhine = v),
        new("gearStraight", "Boîte", "Pignons droits (1) ou hélicoïdaux (0)", 0, 1, s => s.GearStraight, (s, v) => s.GearStraight = v),
        new("gearTeeth", "Boîte", "Dents d'un couple de pignons", 30, 90, s => s.GearTeeth, (s, v) => s.GearTeeth = v),
        new("finalWhine", "Boîte", "Chant grave du pont", 0, 2, s => s.FinalWhine, (s, v) => s.FinalWhine = v),
        new("finalTeeth", "Boîte", "Dents du pignon d'attaque", 6, 25, s => s.FinalTeeth, (s, v) => s.FinalTeeth = v),
        new("gearRattle", "Boîte", "Cliquetis à vide", 0, 2, s => s.GearRattle, (s, v) => s.GearRattle = v),
        new("shiftLevel", "Boîte", "Claquement des crabots", 0, 2, s => s.ShiftLevel, (s, v) => s.ShiftLevel = v),
        new("shiftAir", "Boîte", "Souffle du passage de rapport", 0, 2, s => s.ShiftAir, (s, v) => s.ShiftAir = v),
        new("shaftHz", "Transmission", "Raideur de la transmission (Hz au rapport 1, 0 : rigide)", 0, 60, s => s.ShaftHz, (s, v) => s.ShaftHz = v),
        new("shaftDamping", "Transmission", "Amortissement du rebond", .02, 1, s => s.ShaftDamping, (s, v) => s.ShaftDamping = v),
        new("shaftLash", "Transmission", "Jeu de la transmission (degrés)", 0, 30, s => s.ShaftLash, (s, v) => s.ShaftLash = v),
        new("clutchGrip", "Transmission", "Mordant de l'embrayage (milliers de tr/min par s)", 5, 150, s => s.ClutchGrip, (s, v) => s.ClutchGrip = v),
        new("shiftHold", "Transmission", "Temps libre pendant le passage (s)", 0, .2, s => s.ShiftHold, (s, v) => s.ShiftHold = v),
        new("shiftJolt", "Transmission", "Secousse de la transmission", 0, 2, s => s.ShiftJolt, (s, v) => s.ShiftJolt = v),
        new("squeal", "Pneus", "Crissement", 0, 2, s => s.Squeal, (s, v) => s.Squeal = v),
        new("squealHz", "Pneus", "Hauteur du crissement (Hz)", 300, 2000, s => s.SquealHz, (s, v) => s.SquealHz = v),
        new("scrub", "Pneus", "Frottement de la gomme", 0, 2, s => s.Scrub, (s, v) => s.Scrub = v),
        new("roll", "Pneus", "Roulement", 0, 2, s => s.Roll, (s, v) => s.Roll = v),
        new("rollHz", "Pneus", "Hauteur du roulement (Hz)", 200, 2500, s => s.RollHz, (s, v) => s.RollHz = v),
        new("kerb", "Pneus", "Vibreurs et méplats", 0, 2, s => s.Kerb, (s, v) => s.Kerb = v),
        new("loose", "Pneus", "Gravier, herbe et sable", 0, 2, s => s.Loose, (s, v) => s.Loose = v),
        new("brakes", "Pneus", "Freins", 0, 2, s => s.Brakes, (s, v) => s.Brakes = v),
        new("wind", "Air", "Vent", 0, 2, s => s.Wind, (s, v) => s.Wind = v),
        new("windHz", "Air", "Hauteur du vent (Hz)", 150, 3000, s => s.WindHz, (s, v) => s.WindHz = v),
        new("whistle", "Air", "Sifflement de l'air", 0, 2, s => s.Whistle, (s, v) => s.Whistle = v),
        new("openCockpit", "Air", "Habitacle ouvert", 0, 1, s => s.OpenCockpit, (s, v) => s.OpenCockpit = v),
        new("rattle", "Caisse", "Vibrations de la caisse", 0, 2, s => s.Rattle, (s, v) => s.Rattle = v),
        new("thump", "Caisse", "Coups de suspension", 0, 2, s => s.Thump, (s, v) => s.Thump = v),
        new("exhaustX", "Place des sources", "Échappement, vers l'avant (m)", -4, 4, s => s.ExhaustX, (s, v) => s.ExhaustX = v),
        new("exhaustZ", "Place des sources", "Échappement, hauteur (m)", 0, 2, s => s.ExhaustZ, (s, v) => s.ExhaustZ = v),
        new("intakeX", "Place des sources", "Admission, vers l'avant (m)", -4, 4, s => s.IntakeX, (s, v) => s.IntakeX = v),
        new("intakeZ", "Place des sources", "Admission, hauteur (m)", 0, 2, s => s.IntakeZ, (s, v) => s.IntakeZ = v),
        new("gearboxX", "Place des sources", "Boîte, vers l'avant (m)", -4, 4, s => s.GearboxX, (s, v) => s.GearboxX = v),
        new("directivity", "Place des sources", "Effet de l'angle d'écoute", 0, 1, s => s.Directivity, (s, v) => s.Directivity = v),
        new("echo", "Place des sources", "Échos des murs", 0, 2, s => s.Echo, (s, v) => s.Echo = v),
        new("gain", "Place des sources", "Niveau général hors moteur", 0, 3, s => s.Gain, (s, v) => s.Gain = v)
    ];

    public static CarSynthSpec Parse(JsonElement section)
    {
        if (section.ValueKind != JsonValueKind.Object) throw new InvalidDataException("audio.carSynth must be an object.");
        CarSynthSpec spec = new();
        foreach (JsonProperty p in section.EnumerateObject())
        {
            CarSynthField field = Array.Find(Fields, f => f.Key == p.Name)
                ?? throw new InvalidDataException($"audio.carSynth has an unknown key '{p.Name}'.");
            if (p.Value.ValueKind != JsonValueKind.Number || !(p.Value.GetDouble() is var v && v >= field.Min && v <= field.Max))
                throw new InvalidDataException($"audio.carSynth.{p.Name} must be a number within [{field.Min}, {field.Max}].");
            field.Set(spec, v);
        }
        return spec;
    }
}
