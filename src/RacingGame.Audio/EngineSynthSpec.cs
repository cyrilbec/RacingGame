using System.Text.Json;

namespace RacingGame.Audio;

/// <summary>
/// Section <c>audio.engineSynth</c> de <c>vehicle.json</c> : description d'un moteur synthétisé. Modifiable, pour que
/// l'atelier <c>tools/engine_sound</c> règle le même objet que celui du jeu.
/// </summary>
public sealed class EngineSynthSpec
{
    /// <summary>Ordre d'allumage, cylindres numérotés à partir de 1.</summary>
    public int[] FiringOrder { get; set; } = [1, 5, 3, 6, 2, 4];
    /// <summary>Banc (0 ou 1) de chaque cylindre.</summary>
    public int[] BankOfCylinder { get; set; } = [0, 0, 0, 1, 1, 1];
    /// <summary>Écarts d'allumage en degrés vilebrequin (somme 720) ; vide = réguliers.</summary>
    public double[] FiringIntervals { get; set; } = [];
    /// <summary>Angle entre les deux bancs (180 : à plat) ; pour la vue du simulateur, sans effet sur le son.</summary>
    public double BankAngleDeg { get; set; } = 90;

    public double Sharpness { get; set; } = .6;
    public double BlowdownMs { get; set; } = 1.6;
    public double Crack { get; set; } = .8;
    public double CycleJitter { get; set; } = .09;
    public double CylinderSpread { get; set; } = .12;
    public double Turbulence { get; set; } = .4;
    public double OffLoadLevel { get; set; } = .45;

    public double HeaderMeters { get; set; } = .65;
    public double HeaderSpreadMeters { get; set; } = .08;
    public double CollectorMeters { get; set; } = .5;
    public double ChamberMeters { get; set; } = .35;
    public double ChamberGain { get; set; } = .5;
    public double TailpipeMeters { get; set; } = .7;
    public double Muffler { get; set; } = .35;
    public double Radiation { get; set; } = 1.4;
    public double Drive { get; set; } = 1.8;
    /// <summary>Part de <see cref="HeaderSpreadMeters"/> ajoutée au tube de chaque cylindre, de -1 à 1 ; vide = répartition calculée.</summary>
    public double[] HeaderPattern { get; set; } = [];
    /// <summary>Part de <see cref="CylinderSpread"/> ajoutée à la force de chaque cylindre, de -1 à 1 ; vide = répartition calculée.</summary>
    public double[] CylinderPattern { get; set; } = [];
    /// <summary>Écart de longueur entre les deux échappements.</summary>
    public double BankSkew { get; set; } = .06;
    /// <summary>Écart de niveau entre les deux sorties à haut régime : 0 égales, 1 la première seule.</summary>
    public double BankBalance { get; set; } = .4;
    /// <summary>Saturation de l'ensemble : dense et tenu, ou aéré.</summary>
    public double Density { get; set; } = 1;
    /// <summary>Niveau conservé pied levé, puis montée du niveau avec le régime (exposant).</summary>
    public double LiftLevel { get; set; } = .6;
    public double Dynamics { get; set; } = .6;
    /// <summary>Étouffement par la turbine d'un turbo, 0 pour un atmosphérique.</summary>
    public double Turbine { get; set; }

    public double IntakeLevel { get; set; } = .5;
    public double IntakeMeters { get; set; } = .35;
    public double Mechanical { get; set; } = .2;
    public double Body { get; set; } = .5;

    // Détonations : fréquence, puis forme de chacune.
    public double Pops { get; set; } = .4;
    public double PopRate { get; set; } = 1;
    /// <summary>Part des cycles ratés en décélération : le moteur crépite sans détoner.</summary>
    public double Misfire { get; set; } = .25;
    /// <summary>Nombre de claquements d'une détonation, et leur étalement.</summary>
    public double PopCracks { get; set; } = 3;
    public double PopSpreadMs { get; set; } = 20;
    public double PopSharpness { get; set; } = 1;
    public double PopSize { get; set; } = 1;
    /// <summary>Part des détonations qui deviennent des coups de canon.</summary>
    public double Bangs { get; set; }
    public double PopPitch { get; set; } = 1;
    public double PopCrack { get; set; } = 1;
    public double PopWhump { get; set; } = .1;
    public double PopTone { get; set; }

    /// <summary>Largeur stéréo : part de chaque banc envoyée de son côté.</summary>
    public double Width { get; set; } = .5;
    /// <summary>Irrégularité du niveau d'un allumage à l'autre, bien plus forte en décélération.</summary>
    public double Roughness { get; set; } = .1;
    // Timbre de la sortie : graves (80 Hz), présence (2 kHz) et air (8 kHz), en dB.
    public double LowDb { get; set; }
    public double PresenceDb { get; set; }
    public double AirDb { get; set; }
    /// <summary>Coupure de la sortie pied levé (Hz) ; sans effet en charge.</summary>
    public double LiftHz { get; set; } = 8000;
    /// <summary>Part des écarts entre tubes et entre bancs gardée au ralenti : 0, ralenti régulier ; plus haut, il glougloute (V8 croisé).</summary>
    public double IdleSpread { get; set; }

    /// <summary>Clapet : toujours ouvert, toujours fermé, ou ouvert au-dessus de <see cref="ValveOpensRpm"/>.</summary>
    public ExhaustValveMode ExhaustValve { get; set; }
    public double ValveOpensRpm { get; set; } = 3500;
    /// <summary>Clapet ouvert quelques secondes au démarrage, si 1.</summary>
    public double ValveOpenOnStart { get; set; } = 1;

    // Suralimentation : pression maximale relative et sons propres au turbo ou au compresseur.
    public InductionKind Induction { get; set; }
    public double BoostBar { get; set; } = .8;
    public double Whine { get; set; } = .5;
    public double WhinePitch { get; set; } = 1;
    public double TurboLagSeconds { get; set; } = .6;
    public BlowOffKind BlowOff { get; set; } = BlowOffKind.Vent;
    public double BlowOffLevel { get; set; } = .5;
    public double FlutterHz { get; set; } = 14;
    public double FlutterPitchHz { get; set; } = 600;
    public double FlutterPitchEndHz { get; set; } = 150;
    public double FlutterSeconds { get; set; } = 1;
    public double FlutterHiss { get; set; } = .6;
    /// <summary>Sifflement de la machine électrique de récupération.</summary>
    public double RecoveryWhine { get; set; }

    // Vie du moteur : température, coupures d'allumage.
    /// <summary>Effet de la température : tubes plus longs tant que les gaz sont froids, mécanique plus bruyante moteur froid.</summary>
    public double HeatEffect { get; set; } = .5;
    /// <summary>Antipatinage : 0 le papillon se referme en douceur, 1 des cylindres sautent leur allumage.</summary>
    public double TractionSkip { get; set; } = .7;
    /// <summary>Claquement du premier allumage après une coupure (rapport, limiteur).</summary>
    public double Relight { get; set; } = .5;
    /// <summary>Tremblement du régime sous les explosions, jamais égales ; 0 : vilebrequin parfaitement régulier.</summary>
    public double CrankShake { get; set; } = .3;

    public double CabinHz { get; set; } = 2400;
    public double CabinBoomDb { get; set; } = 8;
    /// <summary>Habitacle : part venue par l'air (échappement) et part venue par les fixations du moteur.</summary>
    public double CabinExhaust { get; set; } = .8;
    public double CabinStructure { get; set; } = .6;
    public double Gain { get; set; } = 1;

    /// <summary>Section absente ou <c>enabled: false</c> : null (le son du moteur vient alors de la banque).</summary>
    public static EngineSynthSpec? Parse(JsonElement section)
    {
        if (section.ValueKind != JsonValueKind.Object) throw new InvalidDataException("audio.engineSynth must be an object.");
        if (section.TryGetProperty("enabled", out JsonElement enabled) && enabled.ValueKind == JsonValueKind.False) return null;
        EngineSynthSpec s = new();
        foreach (JsonProperty p in section.EnumerateObject())
        {
            switch (p.Name)
            {
                case "enabled": break;
                case "firingOrder": s.FiringOrder = Integers(p.Value); break;
                case "bankOfCylinder": s.BankOfCylinder = Integers(p.Value); break;
                case "firingIntervals": s.FiringIntervals = Numbers(p.Value); break;
                case "sharpness": s.Sharpness = Number(p, 0, 1); break;
                case "blowdownMs": s.BlowdownMs = Number(p, .3, 6); break;
                case "crack": s.Crack = Number(p, 0, 3); break;
                case "cycleJitter": s.CycleJitter = Number(p, 0, .5); break;
                case "cylinderSpread": s.CylinderSpread = Number(p, 0, .5); break;
                case "turbulence": s.Turbulence = Number(p, 0, 2); break;
                case "offLoadLevel": s.OffLoadLevel = Number(p, .05, 1); break;
                case "headerMeters": s.HeaderMeters = Number(p, .2, 1.6); break;
                case "headerSpreadMeters": s.HeaderSpreadMeters = Number(p, 0, .4); break;
                case "collectorMeters": s.CollectorMeters = Number(p, .1, 2); break;
                case "chamberMeters": s.ChamberMeters = Number(p, .05, 1.5); break;
                case "chamberGain": s.ChamberGain = Number(p, 0, 1.2); break;
                case "tailpipeMeters": s.TailpipeMeters = Number(p, .1, 3); break;
                case "muffler": s.Muffler = Number(p, 0, 1); break;
                case "radiation": s.Radiation = Number(p, 0, 4); break;
                case "drive": s.Drive = Number(p, .2, 6); break;
                case "headerPattern": s.HeaderPattern = Numbers(p.Value); break;
                case "cylinderPattern": s.CylinderPattern = Numbers(p.Value); break;
                case "bankSkew": s.BankSkew = Number(p, 0, .8); break;
                case "bankBalance": s.BankBalance = Number(p, 0, 1); break;
                case "density": s.Density = Number(p, .1, 6); break;
                case "liftLevel": s.LiftLevel = Number(p, .05, 1); break;
                case "dynamics": s.Dynamics = Number(p, -1, 2); break;
                case "turbine": s.Turbine = Number(p, 0, 1); break;
                case "intakeLevel": s.IntakeLevel = Number(p, 0, 2); break;
                case "intakeMeters": s.IntakeMeters = Number(p, .1, 1); break;
                case "mechanical": s.Mechanical = Number(p, 0, 1); break;
                case "body": s.Body = Number(p, 0, 2); break;
                case "pops": s.Pops = Number(p, 0, 1); break;
                case "width": s.Width = Number(p, 0, 1); break;
                case "roughness": s.Roughness = Number(p, 0, 1); break;
                case "lowDb": s.LowDb = Number(p, -15, 15); break;
                case "presenceDb": s.PresenceDb = Number(p, -15, 15); break;
                case "airDb": s.AirDb = Number(p, -15, 20); break;
                case "idleSpread": s.IdleSpread = Number(p, 0, 1); break;
                case "liftHz": s.LiftHz = Number(p, 300, 20000); break;
                case "bankAngleDeg": s.BankAngleDeg = Number(p, 0, 180); break;
                case "misfire": s.Misfire = Number(p, 0, .8); break;
                case "popRate": s.PopRate = Number(p, 0, 4); break;
                case "popCracks": s.PopCracks = Number(p, 1, 8); break;
                case "popSpreadMs": s.PopSpreadMs = Number(p, 1, 60); break;
                case "popSharpness": s.PopSharpness = Number(p, .2, 4); break;
                case "popSize": s.PopSize = Number(p, 0, 3); break;
                case "bangs": s.Bangs = Number(p, 0, 1); break;
                case "popPitch": s.PopPitch = Number(p, .3, 3); break;
                case "popCrack": s.PopCrack = Number(p, 0, 3); break;
                case "popWhump": s.PopWhump = Number(p, 0, 2); break;
                case "popTone": s.PopTone = Number(p, 0, 2); break;
                case "exhaustValve": s.ExhaustValve = Choice<ExhaustValveMode>(p); break;
                case "valveOpensRpm": s.ValveOpensRpm = Number(p, 500, 15000); break;
                case "valveOpenOnStart": s.ValveOpenOnStart = Number(p, 0, 1); break;
                case "induction": s.Induction = Choice<InductionKind>(p); break;
                case "boostBar": s.BoostBar = Number(p, 0, 4); break;
                case "whine": s.Whine = Number(p, 0, 2); break;
                case "whinePitch": s.WhinePitch = Number(p, .3, 2); break;
                case "turboLagSeconds": s.TurboLagSeconds = Number(p, .02, 3); break;
                case "blowOff": s.BlowOff = Choice<BlowOffKind>(p); break;
                case "blowOffLevel": s.BlowOffLevel = Number(p, 0, 2); break;
                case "flutterHz": s.FlutterHz = Number(p, 4, 40); break;
                case "flutterPitchHz": s.FlutterPitchHz = Number(p, 80, 3000); break;
                case "flutterPitchEndHz": s.FlutterPitchEndHz = Number(p, 40, 3000); break;
                case "flutterSeconds": s.FlutterSeconds = Number(p, .1, 3); break;
                case "flutterHiss": s.FlutterHiss = Number(p, 0, 2); break;
                case "recoveryWhine": s.RecoveryWhine = Number(p, 0, 2); break;
                case "heatEffect": s.HeatEffect = Number(p, 0, 2); break;
                case "tractionSkip": s.TractionSkip = Number(p, 0, 1); break;
                case "relight": s.Relight = Number(p, 0, 2); break;
                case "crankShake": s.CrankShake = Number(p, 0, 4); break;
                case "cabinExhaust": s.CabinExhaust = Number(p, 0, 2); break;
                case "cabinStructure": s.CabinStructure = Number(p, 0, 2); break;
                case "cabinHz": s.CabinHz = Number(p, 300, 8000); break;
                case "cabinBoomDb": s.CabinBoomDb = Number(p, 0, 18); break;
                case "gain": s.Gain = Number(p, 0, 3); break;
                default: throw new InvalidDataException($"audio.engineSynth has an unknown key '{p.Name}'.");
            }
        }
        s.Validate();
        return s;
    }

    public void Validate()
    {
        int n = BankOfCylinder.Length;
        if (n is < 1 or > 16 || FiringOrder.Length != n) throw new InvalidDataException("audio.engineSynth: firingOrder and bankOfCylinder must list every cylinder (1 to 16).");
        bool[] seen = new bool[n];
        foreach (int c in FiringOrder)
        {
            if (c < 1 || c > n || seen[c - 1]) throw new InvalidDataException("audio.engineSynth.firingOrder must name each cylinder once.");
            seen[c - 1] = true;
        }
        foreach (int bank in BankOfCylinder)
            if (bank is < 0 or > 1) throw new InvalidDataException("audio.engineSynth.bankOfCylinder values must be 0 or 1.");
        foreach (double[] pattern in new[] { HeaderPattern, CylinderPattern })
            if (pattern.Length != 0 && (pattern.Length != n || pattern.Any(v => !(Math.Abs(v) <= 1))))
                throw new InvalidDataException("audio.engineSynth: headerPattern and cylinderPattern need one value per cylinder, within [-1, 1].");
        if (FiringIntervals.Length == 0) return;
        double sum = 0;
        foreach (double interval in FiringIntervals) sum += interval > 0 ? interval : double.NaN;
        if (FiringIntervals.Length != n || !(Math.Abs(sum - 720) < .5))
            throw new InvalidDataException("audio.engineSynth.firingIntervals needs one positive interval per cylinder, 720 in total.");
    }

    /// <summary>Angle d'allumage (degrés vilebrequin) de chaque cylindre.</summary>
    public double[] FiringAngles()
    {
        int n = FiringOrder.Length;
        double[] angles = new double[n];
        double at = 0;
        for (int i = 0; i < n; i++)
        {
            angles[FiringOrder[i] - 1] = at;
            at += FiringIntervals.Length == n ? FiringIntervals[i] : 720.0 / n;
        }
        return angles;
    }

    private static double Number(JsonProperty p, double min, double max) =>
        p.Value.ValueKind == JsonValueKind.Number && p.Value.GetDouble() is var v && v >= min && v <= max
            ? v : throw new InvalidDataException($"audio.engineSynth.{p.Name} must be a number within [{min}, {max}].");

    private static T Choice<T>(JsonProperty p) where T : struct, Enum =>
        p.Value.ValueKind == JsonValueKind.String && Array.Find(Enum.GetNames<T>(), n => n.Equals(p.Value.GetString(), StringComparison.OrdinalIgnoreCase)) is { } name
            ? Enum.Parse<T>(name) : throw new InvalidDataException($"audio.engineSynth.{p.Name} must be one of: {string.Join(", ", Enum.GetNames<T>()).ToLowerInvariant()}.");

    private static double[] Numbers(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Array) throw new InvalidDataException("audio.engineSynth: an array was expected.");
        double[] values = new double[e.GetArrayLength()];
        int i = 0;
        foreach (JsonElement item in e.EnumerateArray())
            values[i++] = item.ValueKind == JsonValueKind.Number ? item.GetDouble() : throw new InvalidDataException("audio.engineSynth: numbers were expected.");
        return values;
    }

    private static int[] Integers(JsonElement e)
    {
        double[] numbers = Numbers(e);
        int[] values = new int[numbers.Length];
        for (int i = 0; i < values.Length; i++) values[i] = (int)numbers[i];
        return values;
    }
}
