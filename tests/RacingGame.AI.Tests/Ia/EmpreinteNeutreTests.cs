using System.Text.Json.Nodes;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Un chemin ignoré par l'empreinte des IA (<see cref="DrivingSource.NeutralVehiclePaths"/>) ne doit rien changer au solveur, au bit près.</summary>
public sealed class EmpreinteNeutreTests
{
    private const int Hz = 400;

    /// <summary>Lancé à 120 km/h : relance, passage de rapport, virage, gros freinage en appui, relance ; ABS, antipatinage, embrayage et carburant travaillent.</summary>
    private static readonly SolverFingerprintScenarios.Maneuver Lap = new("neutre", 3.5f, (t, ratio) => new DriverInputs
    {
        RequestedGear = t < .6f ? 2 : t < 2.6f ? 3 : 2,
        Throttle = t < 1.6f ? 1f : t < 2.6f ? 0f : .7f,
        Brake = t is >= 1.6f and < 2.6f ? 1f : 0f,
        SteeringWheelAngleRad = t >= 1.1f ? .04f * ratio : 0f,
    }, LaunchKph: 120f);

    public static TheoryData<string> Cars => [.. Directory.GetFiles(TestPaths.Vehicles, "vehicle.json", SearchOption.AllDirectories).Select(p => Path.GetFileName(Path.GetDirectoryName(p)!))];

    [Theory(DisplayName = "empreinte neutre : chaque chemin ignoré laisse le solveur identique au bit près")]
    [MemberData(nameof(Cars))]
    public void CheminsIgnores_NeChangentNiLEmpreinteNiLeSolveur(string car)
    {
        string text = File.ReadAllText(Path.Combine(TestPaths.Vehicles, car, "vehicle.json"));
        (string hash, string state) = Measure(text);

        JsonObject neutral = JsonNode.Parse(text)!.AsObject();
        int touched = DrivingSource.NeutralVehiclePaths.Count(path => Change(neutral, path));
        Assert.True(touched >= 5, $"{car} : {touched} chemins trouvés seulement");
        (string neutralHash, string neutralState) = Measure(neutral.ToJsonString());
        Assert.Equal(state, neutralState);
        Assert.Equal(hash, neutralHash);

        // Contre-épreuve : la manœuvre voit bien un vrai changement, et l'empreinte aussi.
        JsonObject heavier = JsonNode.Parse(text)!.AsObject();
        JsonNode component = heavier["physics"]!["massComponents"]![0]!;
        component["massKg"] = component["massKg"]!.GetValue<double>() * 1.001;
        (string heavierHash, string heavierState) = Measure(heavier.ToJsonString());
        Assert.NotEqual(state, heavierState);
        Assert.NotEqual(hash, heavierHash);
    }

    [Fact(DisplayName = "empreinte neutre : chaque chemin ignoré existe dans au moins une voiture livrée")]
    public void CheminsIgnores_Existent()
    {
        JsonObject[] cars = [.. Directory.GetFiles(TestPaths.Vehicles, "vehicle.json", SearchOption.AllDirectories).Select(p => JsonNode.Parse(File.ReadAllText(p))!.AsObject())];
        Assert.All(DrivingSource.NeutralVehiclePaths, path => Assert.True(cars.Count(car => Change(car, path)) > 0, path));
    }

    /// <summary>Supprime un bloc, décale une valeur en la laissant valide. Faux si le chemin est absent.</summary>
    private static bool Change(JsonObject root, string path)
    {
        string[] keys = path.Split('.');
        JsonObject? parent = root;
        foreach (string key in keys[..^1]) parent = parent?[key] as JsonObject;
        if (parent?[keys[^1]] is not { } node) return false;
        if (node is JsonObject) parent.Remove(keys[^1]);
        else parent[keys[^1]] = node.GetValue<double>() * .97;
        return true;
    }

    private static (string Hash, string State) Measure(string vehicleJson)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, vehicleJson);
            VehicleSpecs specs = VehicleConfigLoader.LoadPackage(path).Physics.ToVehicleSpecs();
            (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, Lap);
            for (int i = 0; i < (int)(Lap.Seconds * Hz); i++)
            {
                DriverInputs inputs = Lap.Inputs((float)i / Hz, specs.SteeringRatio);
                solver.Step(1f / Hz, in inputs);
            }
            byte[] state = new byte[solver.StateSizeBytes];
            solver.SaveState(state);
            return (LimitFingerprint.Physics(path), Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(state)));
        }
        finally { File.Delete(path); }
    }
}
