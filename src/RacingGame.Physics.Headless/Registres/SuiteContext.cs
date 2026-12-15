using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Controls.DirectInput;
using RacingGame.Session;
using RacingGame.Audio;

namespace RacingGame.Physics.Headless.Registres;

// Dépendances que Program.cs remet aux registres de contrôles. Aucune logique.
internal sealed class SuiteContext(
    Action<string, Action> run,
    Action<string, Action> bench,
    Action<string> setStage,
    Func<string, VehicleSpecs> loadSpecs,
    Func<string, VehicleConfiguration> loadConfiguration,
    Func<string, string> vehicleManifest,
    Func<string, StageSetup> loadStage,
    Func<StageSetup> sebring,
    Lazy<StageSetup> sebringStage,
    string packagesDirectory,
    string stagesDirectory,
    string porscheConfigPath,
    string referenceVehicle,
    string secondVehicle,
    bool updateFingerprints,
    Func<IReadOnlyList<Check>> registered)
{
    /// <summary>Contrôle bloquant de la suite.</summary>
    public Action<string, Action> Run { get; } = run;

    /// <summary>Contrôle de réglage (marqueur de chantier).</summary>

    /// <summary>Mesure du banc, hors suite bloquante.</summary>
    public Action<string, Action> Bench { get; } = bench;

    /// <summary>Circuit attribué aux contrôles enregistrés ensuite (null : suite principale).</summary>
    public Action<string> SetStage { get; } = setStage;

    public Func<string, VehicleSpecs> LoadSpecs { get; } = loadSpecs;

    public Func<string, VehicleConfiguration> LoadConfiguration { get; } = loadConfiguration;

    public Func<string, string> VehicleManifest { get; } = vehicleManifest;

    public Func<string, StageSetup> LoadStage { get; } = loadStage;

    /// <summary>Sebring, chargé au premier contrôle qui le demande.</summary>
    public Func<StageSetup> Sebring { get; } = sebring;

    public Lazy<StageSetup> SebringStage { get; } = sebringStage;

    public string PackagesDirectory { get; } = packagesDirectory;

    public string StagesDirectory { get; } = stagesDirectory;

    public string PorscheConfigPath { get; } = porscheConfigPath;

    public string ReferenceVehicle { get; } = referenceVehicle;

    public string SecondVehicle { get; } = secondVehicle;

    public bool UpdateFingerprints { get; } = updateFingerprints;

    /// <summary>Contrôles enregistrés jusqu'ici (gel.txt).</summary>
    public Func<IReadOnlyList<Check>> Registered { get; } = registered;
}
