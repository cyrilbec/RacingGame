using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 120, prompt 07 : le radial a une seule source (<c>unsprungWheel</c>) et les clés de composé sans effet sont refusées au chargement.</summary>
internal static class DonneesPneuScenarios
{
    private static readonly string[] RemovedAxleKeys = ["radialStiffnessNPerM", "radialDampingNsPerM", "unsprungMassKg"];
    private static readonly string[] DeadCompoundKeys = ["peakSlipAngleLoadExponent", "longitudinalSlipStiffness"];

    public static void Verify(string packagesDirectory)
    {
        string path = Path.Combine(packagesDirectory, "2024_porsche_992_gt3_r", "vehicle.json");
        foreach (string axle in new[] { "front", "rear" })
            foreach (string key in RemovedAxleKeys)
            {
                JsonNode manifest = JsonNode.Parse(File.ReadAllText(path))!;
                manifest["physicsModel"]![axle]![key] = 1000;
                Expect(manifest, $"physicsModel.{axle}.{key} est retirée : la source unique est physics.suspension.{axle}.unsprungWheel.", $"clé {axle}.{key}");
            }

        {
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(path))!;
            foreach (string axle in new[] { "front", "rear" })
            {
                // Sans cinématique, le seul garde-fou du radial est celui du chargement du bloc physicsModel.
                manifest["physics"]!["suspension"]![axle]!.AsObject().Remove("kinematics");
                if (manifest["physics"]!["suspension"]![axle]!.AsObject().Remove("unsprungWheel") is false)
                    throw new InvalidOperationException($"le manifeste livré ne porte pas physics.suspension.{axle}.unsprungWheel");
            }
            Expect(manifest, "physicsModel : unsprungWheel obligatoire à l'avant et à l'arrière (source unique du radial)", "unsprungWheel absent");
        }

        foreach (string key in DeadCompoundKeys)
        {
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(path))!;
            JsonObject compound = FirstCompound(manifest) ?? throw new InvalidOperationException("aucun composé dans le manifeste livré");
            compound[key] = 8;
            Expect(manifest, key, $"clé morte {key}");
        }
        {
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(path))!;
            manifest["physicsModel"]!["tireModel"] = "inconnu";
            Expect(manifest, "physicsModel.tireModel must be", "tireModel inconnu");
        }
        {
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(path))!;
            manifest["physicsModel"]!["front"]!["pressureRadialStiffnessFactor"] = 0.7;
            Expect(manifest, "physicsModel.front.pressureRadialStiffnessFactor exige physicsModel.tireModel", "pression avec brushCarcass");
        }
        {
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(path))!;
            manifest["physicsModel"]!["tireModel"] = "discreteBrush";
            manifest["physicsModel"]!["rear"]!["pressureCarcassLateralFactor"] = 5;
            Expect(manifest, "physicsModel.rear.pressureCarcassLateralFactor = 5 is outside", "coefficient de pression hors plage");
        }
        Console.WriteLine($"  {RemovedAxleKeys.Length * 2} clés d'essieu retirées, unsprungWheel absent, {DeadCompoundKeys.Length} clés de composé mortes : toutes refusées ; tireModel inconnu, pression sans discreteBrush et coefficient hors plage refusés");
    }

    private static JsonObject? FirstCompound(JsonNode manifest) =>
        manifest["physics"]?["tires"]?["compounds"]?["list"]?[0]?["compound"]?["front"] as JsonObject;

    private static void Expect(JsonNode manifest, string message, string what)
    {
        try
        {
            VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(manifest.ToJsonString())));
        }
        catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException)
        {
            if (!error.Message.Contains(message, StringComparison.Ordinal))
                throw new InvalidOperationException($"données du pneu : {what} refusé avec un autre message : {error.Message}");
            return;
        }
        throw new InvalidOperationException($"données du pneu : {what} devrait être refusé au chargement");
    }
}
