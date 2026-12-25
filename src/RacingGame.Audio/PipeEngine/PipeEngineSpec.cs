using System.Text.Json;
using System.Text.Json.Serialization;

namespace RacingGame.Audio;

public enum PipeInduction { None, Turbo, Supercharger }

public enum PipeBlowOff { None, Vent, Flutter }

public enum PipeValve { Open, Closed, Auto }

/// <summary>Un allumage : angle de vilebrequin dans le cycle et banc (0 ou 1).</summary>
public readonly record struct PipeFiring(double Angle, int Bank);

/// <summary>
/// Conduits, boîte et prise de son de <see cref="PipeEngine"/>. Les valeurs par défaut sont celles du simulateur de keir.is/revving
/// (@probabletrain), dont ce modèle est tiré, avec l'accord de l'auteur. Longueurs en mètres, couples en Nm.
/// </summary>
public sealed class PipeEngineSpec
{
    public string Name { get; set; } = "";

    public PipeFiring[] Firing { get; set; } = [new(0, 0), new(120, 1), new(240, 0), new(360, 1), new(480, 0), new(600, 1)];
    /// <summary>Nombre d'échappements séparés, 1 ou 2.</summary>
    public int Banks { get; set; } = 2;
    /// <summary>Angle entre les deux bancs (180 : à plat), pour la vue du moteur ; sans effet sur le son.</summary>
    public double BankAngleDeg { get; set; } = 90;
    /// <summary>Durée du cycle en degrés : 720, ou 1080 pour un moteur rotatif.</summary>
    public double CycleDeg { get; set; } = 720;
    public double IdleRpm { get; set; } = 850;
    public double RedlineRpm { get; set; } = 7000;
    public double PeakTorqueNm { get; set; } = 400;
    /// <summary>Régime du second profil de came ; 0 : aucun.</summary>
    public double HighCamRpm { get; set; }

    public double HeaderMeters { get; set; } = .6;
    public double CollectorMeters { get; set; } = 1;
    public double TailMeters { get; set; } = 1.2;
    public double ChamberMeters { get; set; } = .42;
    public double ChamberGain { get; set; } = .5;
    public double Muffler { get; set; } = .5;
    public PipeValve Valve { get; set; } = PipeValve.Open;
    public double ValveRpm { get; set; } = 3500;
    /// <summary>Clapet tenu ouvert après le démarrage, en secondes.</summary>
    public double ValveColdSeconds { get; set; }
    public double IntakeMeters { get; set; } = .35;
    public double BankBalance { get; set; }
    public double BlowdownSharp { get; set; }

    public double[] Gears { get; set; } = [3.3, 2.1, 1.5, 1.15, .92, .78];
    public double FinalDrive { get; set; } = 3.9;
    public double Pops { get; set; } = .5;
    public double PopRate { get; set; } = 1;
    public double PopSub { get; set; } = 4;
    public double PopSpreadMs { get; set; } = 10;
    public double PopCrack { get; set; } = 1;
    public double PopThump { get; set; } = 1;
    public double PopBang { get; set; }
    public double PopPitch { get; set; } = 1;
    public double PopBright { get; set; } = 1;
    public double PopWhump { get; set; } = .1;
    public double PopTone { get; set; }

    public PipeInduction Induction { get; set; }
    public double Boost { get; set; } = .8;
    public double Whine { get; set; } = .5;
    public double WhinePitch { get; set; } = 1;
    public PipeBlowOff BlowOff { get; set; } = PipeBlowOff.Vent;
    public double FlutterHz { get; set; } = 14;
    public double FlutterPitchHz { get; set; } = 650;
    public double FlutterPitchEndHz { get; set; } = 130;
    public double FlutterHiss { get; set; } = .6;
    public double BlowOffLevel { get; set; } = .5;
    /// <summary>Sifflement de la machine électrique liée au vilebrequin.</summary>
    public double ElectricWhine { get; set; }

    public double GearWhine { get; set; }
    /// <summary>Dents du pignon d'attaque, sur l'arbre de sortie.</summary>
    public double FinalTeeth { get; set; } = 11;
    public double GearWhineInput { get; set; } = .3;
    /// <summary>Dents du pignon d'entrée de chaque rapport ; vide : <see cref="InputTeethDefault"/> pour tous.</summary>
    public double[] InputTeeth { get; set; } = [];
    public double InputTeethDefault { get; set; } = 23;
    /// <summary>Niveau du chant du pont, seul à suivre la vitesse sur tous les rapports.</summary>
    public double GearWhineFinal { get; set; } = 1;
    /// <summary>Seconde note du pont, 1,12 fois plus haute.</summary>
    public double GearWhineSecond { get; set; } = .25;
    /// <summary>Souffle du contact des dents, à la hauteur du pont.</summary>
    public double GearWhineBreath { get; set; } = 1;
    /// <summary>Régime de l'arbre de sortie, en tours par seconde, où le niveau de référence est atteint.</summary>
    public double GearWhineFullRps { get; set; } = 68;
    /// <summary>Montée du niveau jusqu'à ce régime : exposant, 0 pour un niveau constant.</summary>
    public double GearWhineRise { get; set; } = 3;
    /// <summary>Plafond du niveau au-delà, rapporté au niveau de référence.</summary>
    public double GearWhineCeiling { get; set; } = 1.4;
    /// <summary>Niveau sans couple ; à plein couple il vaut 0,39.</summary>
    public double GearWhineFree { get; set; } = .03;
    /// <summary>Effet du couple quand la voiture entraîne le moteur, rapporté à la traction.</summary>
    public double GearWhineOverrun { get; set; } = .45;
    /// <summary>Harmoniques : 0 pour une note pure.</summary>
    public double GearWhineHarmonics { get; set; } = 1;
    /// <summary>Tremblement du niveau et de la hauteur : 0 pour une note fixe.</summary>
    public double GearWhineWobble { get; set; } = 1;
    /// <summary>Résonances et écho du carter et de la caisse.</summary>
    public double GearWhineCase { get; set; } = 1;
    /// <summary>Part entendue hors de la voiture.</summary>
    public double GearWhineOutside { get; set; } = .5;

    /// <summary>Micro : 0 près des sorties, 1 près du moteur.</summary>
    public double Mic { get; set; } = .3;
    public double Body { get; set; } = 2.5;
    public double Room { get; set; } = .4;
    /// <summary>Résonances de l'habitacle, de 0 à 1.</summary>
    public double Cabin { get; set; } = .5;
    public double Wind { get; set; } = 1;
    public bool OpenAir { get; set; }
    public double Clip { get; set; } = .15;
    public double Master { get; set; } = 1;
    /// <summary>Compléments au modèle d'origine ; tous nuls par défaut.</summary>
    public PipeRealism Realism { get; set; } = new();

    public static PipeEngineSpec Parse(string json)
    {
        PipeEngineSpec spec;
        try { spec = JsonSerializer.Deserialize(json, PipeEngineJsonContext.Default.PipeEngineSpec) ?? throw new InvalidDataException("pipeEngine is empty."); }
        catch (JsonException e) { throw new InvalidDataException($"pipeEngine: {e.Message}", e); }
        spec.Validate();
        return spec;
    }

    public string ToJson() => JsonSerializer.Serialize(this, PipeEngineJsonContext.Default.PipeEngineSpec);

    /// <summary>Refuse les valeurs qui feraient diverger ou planter le modèle.</summary>
    public void Validate()
    {
        void Positive(double value, string name)
        {
            if (!(value > 0) || !double.IsFinite(value)) throw new InvalidDataException($"pipeEngine.{name} must be positive.");
        }
        if (Firing.Length is < 1 or > PipeEngine.MaxCylinders) throw new InvalidDataException("pipeEngine.firing must list 1 to 16 firings.");
        if (Array.Exists(Firing, f => f.Bank is < 0 or > 1 || !(f.Angle >= 0 && f.Angle < CycleDeg)))
            throw new InvalidDataException("pipeEngine.firing: bank must be 0 or 1 and angle within the cycle.");
        if (Banks is < 1 or > 2) throw new InvalidDataException("pipeEngine.banks must be 1 or 2.");
        if (!(BankAngleDeg is >= 0 and <= 180)) throw new InvalidDataException("pipeEngine.bankAngleDeg must be between 0 and 180.");
        if (CycleDeg is not (720 or 1080)) throw new InvalidDataException("pipeEngine.cycleDeg must be 720 or 1080.");
        if (Gears.Length == 0 || Array.Exists(Gears, g => !(g > 0))) throw new InvalidDataException("pipeEngine.gears must be positive.");
        if (InputTeeth.Length != 0 && InputTeeth.Length < Gears.Length) throw new InvalidDataException("pipeEngine.inputTeeth needs one value per gear.");
        if (!(RedlineRpm > IdleRpm)) throw new InvalidDataException("pipeEngine.redlineRpm must exceed idleRpm.");
        Positive(IdleRpm, "idleRpm"); Positive(PeakTorqueNm, "peakTorqueNm");
        Positive(HeaderMeters, "headerMeters"); Positive(CollectorMeters, "collectorMeters"); Positive(TailMeters, "tailMeters");
        Positive(ChamberMeters, "chamberMeters"); Positive(IntakeMeters, "intakeMeters"); Positive(FinalDrive, "finalDrive");
        (Realism ?? throw new InvalidDataException("pipeEngine.realism is empty.")).Validate();
        Positive(PopPitch, "popPitch");
        void Within(double value, double min, double max, string name)
        {
            if (!(value >= min && value <= max)) throw new InvalidDataException($"pipeEngine.{name} must be between {min} and {max}.");
        }
        Within(GearWhineFinal, 0, 3, "gearWhineFinal"); Within(GearWhineSecond, 0, 2, "gearWhineSecond"); Within(GearWhineBreath, 0, 5, "gearWhineBreath");
        Within(GearWhineFullRps, 5, 300, "gearWhineFullRps"); Within(GearWhineRise, 0, 6, "gearWhineRise"); Within(GearWhineCeiling, .1, 5, "gearWhineCeiling");
        Within(GearWhineFree, 0, .39, "gearWhineFree"); Within(GearWhineOverrun, 0, 2, "gearWhineOverrun"); Within(GearWhineHarmonics, 0, 3, "gearWhineHarmonics");
        Within(GearWhineWobble, 0, 2, "gearWhineWobble"); Within(GearWhineCase, 0, 3, "gearWhineCase"); Within(GearWhineOutside, 0, 2, "gearWhineOutside");
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(PipeEngineSpec))]
internal sealed partial class PipeEngineJsonContext : JsonSerializerContext;
