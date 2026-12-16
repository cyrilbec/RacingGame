using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Tests.Support;

/// <summary>Véhicules de référence des tests, chargés sans variante d'environnement.</summary>
public static class TestVehicles
{
    public const string ReferenceId = "2024_porsche_992_gt3_r";

    public const string SecondId = "mercedes_amg_gt3";

    public static VehicleSpecs Specs(string id) =>
        VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id)).Physics.ToVehicleSpecs();
}
