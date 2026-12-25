using System.Text.Json.Nodes;
using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace EngineSound.Sim;

/// <summary>Un véhicule du jeu tel que le jeu le lit : sa physique, son profil audio et ses réglages ajustés par la même règle.</summary>
public sealed class GameVehicle
{
    private readonly Project _project;
    private readonly AudioProfile _profile;
    /// <summary>Réglages du fichier, tels que le jeu les entend.</summary>
    private Tuned _saved;

    private GameVehicle(Project project, string id, PipeRealism extra, EngineIrregularitySpecs defects)
    {
        _project = project;
        Id = id;
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(Path.Combine(project.VehicleFolder(id), "vehicle.json"));
        Physics = package.Physics;
        Specs = Physics.ToVehicleSpecs();
        // Comme l'hôte du jeu.
        _profile = AudioProfile.FromVehicle(package.Audio).WithPowertrain(Physics);
        Tuned = new Tuned(PipeEngineVoice.Fit(_profile.PipeEngine ?? throw new InvalidDataException($"{id} : audio.pipeEngine absent."), _profile), _profile.CarSynth, extra, defects);
        _saved = Tuned.Copy();
        Name = project.Vehicle(id)?["displayName"]?.GetValue<string>() ?? id;
        Shape = new EngineShape(Tuned.Pipes, Tuned.Pipes.BankAngleDeg);
    }

    public string Id { get; }
    public string Name { get; }
    public VehicleConfiguration Physics { get; }
    public VehicleSpecs Specs { get; }
    /// <summary>Réglages entendus, que les curseurs modifient.</summary>
    public Tuned Tuned { get; }
    public EngineShape Shape { get; }
    /// <summary>Vibration des roues dans l'habitacle, celle du fichier ; nulle si la voiture n'en a pas.</summary>
    public CabinVibrationSpec? CabinVibration => _profile.CabinVibration;
    /// <summary>Matériaux et niveaux des sons de contact.</summary>
    public ContactSoundSpec Contacts { get; } = new();

    public static GameVehicle Load(Project project, string id, PipeRealism extra, EngineIrregularitySpecs defects) => new(project, id, extra, defects);

    /// <summary>Profil du véhicule avec d'autres sons hors moteur.</summary>
    public AudioProfile Profile(CarSynthSpec car) => _profile with { CarSynth = car };

    /// <summary>Valeur du réglage dans le fichier.</summary>
    public double Saved(Setting s) => s.Get(_saved);
    public bool Modified(Setting s) => s.Kind == SettingKind.Vehicle && Math.Abs(s.Get(Tuned) - s.Get(_saved)) > 1e-6;

    /// <summary>Écrit dans <c>vehicle.json</c> les seuls réglages modifiés ; rend leur nombre.</summary>
    public int Save()
    {
        Tuned.Pipes.Validate();
        var (pipes, car) = Changes(_saved, Tuned);
        if (pipes.Count + car.Count > 0) _project.Save(Id, ("carSynth", car), ("pipeEngine", pipes));
        _saved = Tuned.Copy();
        return pipes.Count + car.Count;
    }

    /// <summary>Clés de <c>pipeEngine</c> et de <c>carSynth</c> qui diffèrent, avec leur nouvelle valeur.</summary>
    public static (JsonObject Pipes, JsonObject Car) Changes(Tuned before, Tuned after)
    {
        JsonObject pipes = [], car = [], old = Json(before.Pipes);
        foreach (var (key, value) in Json(after.Pipes)) if (!JsonNode.DeepEquals(value, old[key])) pipes[key] = value?.DeepClone();
        foreach (CarSynthField f in CarSynthSpec.Fields) if (f.Get(before.Car) != f.Get(after.Car)) car[f.Key] = f.Get(after.Car);
        return (pipes, car);
    }

    public static IEnumerable<string> PipeKeys(PipeEngineSpec spec) => Json(spec).Select(p => p.Key);

    private static JsonObject Json(PipeEngineSpec spec) => (JsonObject)JsonNode.Parse(spec.ToJson())!;
}

/// <summary>Architecture du moteur dessiné, tirée des allumages de <c>audio.pipeEngine</c> ; les cylindres sont numérotés banc par banc.</summary>
public sealed class EngineShape
{
    /// <summary>Avant le premier véhicule : rien à dessiner.</summary>
    public static readonly EngineShape None = new(new PipeEngineSpec { Firing = [] }, 90);

    /// <summary>Conduits et suralimentation, lus à chaque image.</summary>
    public PipeEngineSpec Pipes { get; }
    public double BankAngleDeg { get; }
    /// <summary>Numéros des cylindres dans l'ordre d'allumage.</summary>
    public int[] Order { get; }
    /// <summary>Banc de chaque cylindre.</summary>
    public int[] Banks { get; }
    /// <summary>Angle d'allumage de chaque cylindre, en degrés vilebrequin.</summary>
    public double[] Angles { get; }

    public EngineShape(PipeEngineSpec pipes, double bankAngleDeg)
    {
        (Pipes, BankAngleDeg) = (pipes, bankAngleDeg);
        PipeFiring[] firing = pipes.Firing;
        int[] byBank = [.. Enumerable.Range(0, firing.Length).OrderBy(i => firing[i].Bank)];
        Order = new int[firing.Length];
        for (int cylinder = 0; cylinder < byBank.Length; cylinder++) Order[byBank[cylinder]] = cylinder + 1;
        Banks = [.. byBank.Select(i => firing[i].Bank)];
        Angles = [.. byBank.Select(i => firing[i].Angle)];
    }
}
