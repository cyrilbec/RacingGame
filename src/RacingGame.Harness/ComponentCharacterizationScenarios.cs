using RacingGame.Physics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Components.Brakes;

namespace RacingGame.Harness;

/// <summary>
/// Empreinte de caractérisation des composants : variantes en mémoire de la 992 GT3 R qui exercent les branches que les quatre
/// voitures ne couvrent pas. Référence <c>fingerprints/composants-m1.json</c>, enregistrée avant l'extraction des composants
/// (plan 121) et jamais régénérée ensuite ; même calcul que <see cref="SolverFingerprintScenarios.Fingerprint"/>, à 1 000 Hz.
/// </summary>
public static class ComponentCharacterizationScenarios
{
    private const int Hz = 1000;
    private const string BaseVehicle = "2024_porsche_992_gt3_r";

    /// <summary>Positionné par <c>--update-characterization</c> : réécrit la référence au lieu de la comparer.</summary>
    public static bool Update { get; set; }

    public sealed record Variant(string Name, Func<VehicleSpecs, VehicleSpecs> Apply, bool Handbrake);

    /// <summary>3 s d'accélération, frein à main 1 avec volant 0,3 pendant 1,5 s, relâché.</summary>
    public static readonly SolverFingerprintScenarios.Maneuver FreinAMain = new("frein-a-main", 6f, (t, _) =>
        t < 3f ? new DriverInputs { RequestedGear = t < 1.5f ? 1 : 2, Throttle = 1f }
        : t < 4.5f ? new DriverInputs { RequestedGear = 2, Handbrake = 1f, SteeringWheelAngleRad = .3f }
        : new DriverInputs { RequestedGear = 2 });

    public static readonly Variant[] Variants =
    [
        new("awd-embrayage", s =>
        {
            s.Drivetrain = Drivetrain.Awd;
            s.CenterDifferential = new ActiveDiffConfig(50, 60, 30, 1, 1, 0.5f, 1);
            s.CenterDiffHandbrakeThreshold = 0.5f;
            return s;
        }, true),
        new("awd-visqueux", s =>
        {
            s.Drivetrain = Drivetrain.Awd;
            s.CenterViscousCouplingNmPerRadPerSec = 150f;
            return s;
        }, true),
        new("fwd-embrayage", s =>
        {
            s.Drivetrain = Drivetrain.Fwd;
            s.FrontDifferential = new ActiveDiffConfig(50, 40, 20, 1, 1, 0.5f, 1);
            return s;
        }, false),
        new("rwd-sans-rampe", s =>
        {
            s.RearDifferential = new ActiveDiffConfig(50, 50, 25, 1, 1, 0.5f, 1);
            return s;
        }, true),
        new("sans-cinematique", s =>
        {
            s.FrontSuspension = s.FrontSuspension!.Value with { Kinematics = null };
            s.RearSuspension = s.RearSuspension!.Value with { Kinematics = null };
            return s;
        }, false),
        new("essieu-rigide", s =>
        {
            s.RearSuspension = s.RearSuspension!.Value with
            {
                Kinematics = s.RearSuspension.Value.Kinematics! with
                {
                    Linked = new LinkedAxleSpecs
                    {
                        Kind = LinkedAxleKind.Rigid, TrackMeters = s.RearTrackMeters, AxleMassKg = 90f, AxleRollInertiaKgM2 = 40f,
                        Guidance = LateralGuidance.Watt, BodyEndHeightMeters = .30f
                    }
                }
            };
            return s;
        }, false),
        new("frein-sans-thermique", s =>
        {
            s.BrakeThermal = null;
            return s;
        }, false),
    ];

    public static void Verify(string packagesDirectory, string variantName)
    {
        Variant variant = Variants.First(v => v.Name == variantName);
        VehicleSpecs specs = variant.Apply(VehicleConfigLoader.LoadPackage(Path.Combine(packagesDirectory, BaseVehicle, "vehicle.json")).Physics.ToVehicleSpecs());
        List<SolverFingerprintScenarios.Result> results = [];
        foreach (SolverFingerprintScenarios.Maneuver maneuver in SolverFingerprintScenarios.Maneuvers)
            results.Add(SolverFingerprintScenarios.Fingerprint(specs, maneuver, Hz));
        if (variant.Handbrake) results.Add(SolverFingerprintScenarios.Fingerprint(specs, FreinAMain, Hz));
        Console.WriteLine($"  caractérisation {variantName} : {results.Count} manœuvres, {results.Sum(r => r.Steps)} pas");

        string path = ReferencePath();
        if (Update)
        {
            Write(path, variantName, results);
            return;
        }
        JsonNode reference = JsonNode.Parse(File.ReadAllText(path))!;
        List<string> failures = [];
        foreach (SolverFingerprintScenarios.Result result in results)
        {
            JsonNode? entry = reference["fingerprints"]?.AsArray().FirstOrDefault(e =>
                (string?)e?["variant"] == variantName && (int?)e?["hz"] == result.Hz && (string?)e?["maneuver"] == result.Maneuver);
            if (entry is null) failures.Add($"{result.Maneuver} : absente de la référence");
            else if ((string?)entry["sha256"] != result.Sha256 || (int?)entry["steps"] != result.Steps)
                failures.Add($"{result.Maneuver} : empreinte {result.Sha256[..12]}… sur {result.Steps} pas, référence {((string?)entry["sha256"])?[..12]}… sur {(int?)entry["steps"]} pas");
        }
        if (failures.Count > 0) throw new InvalidOperationException($"{variantName} : {string.Join(" ; ", failures)}");
    }

    private static string ReferencePath([CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source) ?? "", "fingerprints", "composants-m1.json");

    private static void Write(string path, string variant, List<SolverFingerprintScenarios.Result> results)
    {
        List<JsonNode> kept = [];
        if (File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is { } existing)
            foreach (JsonNode? entry in existing["fingerprints"]?.AsArray() ?? [])
                if ((string?)entry?["variant"] != variant) kept.Add(entry!.DeepClone());
        foreach (SolverFingerprintScenarios.Result r in results)
            kept.Add(new JsonObject { ["variant"] = variant, ["hz"] = r.Hz, ["maneuver"] = r.Maneuver, ["steps"] = r.Steps, ["sha256"] = r.Sha256 });
        JsonArray sorted = [];
        foreach (JsonNode node in kept.OrderBy(e => (string)e["variant"]!, StringComparer.Ordinal).ThenBy(e => (int)e["hz"]!)
                     .ThenBy(e => (string)e["maneuver"]!, StringComparer.Ordinal))
            sorted.Add(node);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        JsonObject root = new() { ["schema"] = 2, ["physicsModelRevision"] = PhysicsModelRevision.Current, ["fingerprints"] = sorted };
        File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }
}
