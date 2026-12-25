using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace EngineSound.Sim;

/// <summary>Un véhicule du jeu tel que le jeu le lit : sa physique, son profil audio et ses conduits ajustés par la même règle.</summary>
public sealed class GameVehicle
{
    private readonly Project _project;
    /// <summary>Bloc <c>audio.pipeEngine</c> tel qu'il est écrit dans <c>vehicle.json</c>.</summary>
    private string _block;

    private GameVehicle(Project project, string id)
    {
        _project = project;
        Id = id;
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(Path.Combine(project.VehicleFolder(id), "vehicle.json"));
        Physics = package.Physics;
        Specs = Physics.ToVehicleSpecs();
        // Comme l'hôte du jeu.
        Profile = AudioProfile.FromVehicle(package.Audio).WithTires(Physics.TireSqueal(), Specs.MassKg).WithPowertrain(Physics);
        Pipes = PipeEngineVoice.Fit(Profile.PipeEngine ?? throw new InvalidDataException($"{id} : audio.pipeEngine absent."), Profile);
        _block = project.Pipes(id)!;
        var vehicle = project.Vehicle(id);
        Name = vehicle?["displayName"]?.GetValue<string>() ?? id;
        Shape = new EngineShape(Pipes, Pipes.BankAngleDeg);
    }

    public string Id { get; }
    public string Name { get; }
    public VehicleConfiguration Physics { get; }
    public VehicleSpecs Specs { get; }
    public AudioProfile Profile { get; }
    /// <summary>Réglages entendus dans le jeu, que les curseurs modifient.</summary>
    public PipeEngineSpec Pipes { get; }
    public EngineShape Shape { get; }

    public static GameVehicle Load(Project project, string id) => new(project, id);

    /// <summary>Écrit dans <c>vehicle.json</c> les seuls réglages modifiés.</summary>
    public void Save() => _block = _project.SavePipes(Id, _block, PipeEngineVoice.Fit(PipeEngineSpec.Parse(_block), Profile), Pipes);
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
