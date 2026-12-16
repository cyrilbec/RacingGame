using RacingGame.Physics.Contracts;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Chargement des manifestes de véhicule et des circuits, commun aux exécutables de tests et d'outils.</summary>
public static class HarnessLoader
{
    /// <summary>Véhicule sur lequel les scénarios de calibrage sont réglés.</summary>
    public const string ReferenceVehicle = "2024_porsche_992_gt3_r";

    // A/B du pilote (plan 108, prompt 06) : RG_PHYSICS_MODEL=<fichier> pose ce bloc physicsModel sur le manifeste de la voiture de référence ;
    // sans la variable, les manifestes livrés sont lus tels quels (mode historique). Voir variants/README.md.
    public static VehicleConfiguration LoadConfiguration(string path) => Path.GetFileName(path) == "vehicle.json"
        ? PhysicsModelVariant.Load(path, ReferenceVehicle) ?? VehicleConfigLoader.LoadPackage(path).Physics
        : VehicleConfigLoader.Load(path);

    public static VehicleSpecs LoadSpecs(string path) => LoadConfiguration(path).ToVehicleSpecs();

    /// <summary>Chemin du manifeste d'un véhicule sous le dossier des paquets.</summary>
    public static string VehicleManifest(string packagesDirectory, string id) => Path.Combine(packagesDirectory, id, "vehicle.json");

    /// <summary>Circuit <paramref name="id"/> du dossier <paramref name="stagesDirectory"/>.</summary>
    public static StageSetup LoadStage(string stagesDirectory, string id)
    {
        string directory = Path.Combine(stagesDirectory, id);
        Stream Open(string name) => File.OpenRead(Path.Combine(directory, name));
        return StagePackage.Read(Open).Load(Open);
    }
}
