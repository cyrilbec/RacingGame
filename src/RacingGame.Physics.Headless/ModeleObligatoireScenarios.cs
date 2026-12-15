using RacingGame.Harness;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 120, prompt 06 : le bloc <c>physicsModel</c> est obligatoire au chargement et au solveur.</summary>
internal static class ModeleObligatoireScenarios
{
    public static void Verify(string packagesDirectory)
    {
        string[] folders = [.. VehiclePackages.PackageFolders(packagesDirectory)];
        if (folders.Length == 0) throw new InvalidOperationException("aucun package de véhicule");
        foreach (string folder in folders)
        {
            string id = Path.GetFileName(folder);
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "vehicle.json")))!;
            if (!manifest.AsObject().Remove("physicsModel")) throw new InvalidOperationException($"{id} : le manifeste livré ne porte pas de bloc physicsModel");
            try
            {
                VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(manifest.ToJsonString())));
                throw new InvalidOperationException($"{id} : un manifeste sans physicsModel doit être refusé");
            }
            catch (InvalidDataException e) when (e.Message.Contains("physicsModel : bloc obligatoire", StringComparison.Ordinal))
            {
            }

            VehicleSpecs specs = VehicleConfigLoader.LoadPackage(Path.Combine(folder, "vehicle.json")).Physics.ToVehicleSpecs();
            specs.PhysicsModel = null;
            try
            {
                new VehicleSimulator().SetVehicleSpecs(in specs);
                throw new InvalidOperationException($"{id} : le solveur doit refuser un VehicleSpecs sans modèle");
            }
            catch (ArgumentException e) when (e.ParamName == "specs" && e.Message.Contains("VehicleSpecs.PhysicsModel est obligatoire", StringComparison.Ordinal))
            {
            }
        }
        Console.WriteLine($"  {folders.Length} package(s) : manifeste sans bloc refusé au chargement, VehicleSpecs sans modèle refusé par le solveur");
    }
}
