using System.Text.RegularExpressions;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;

namespace RacingGame.DevTools;

/// <summary><c>--check-vehicle</c> : rapport de validation d'un package de véhicule et des fonctionnalités présentes.</summary>
internal static partial class VehicleContractScenariosTool
{
    /// <summary>Node names the game looks for in <c>model.tscn</c> (see <c>vehicles/README.md</c>).</summary>
    private static readonly string[] ModelMarkers =
    [
        "DriverEye", "SteeringWheel", "WiperPivot", "Keychain", "Exhaust", "HeadlightLeft", "HeadlightRight",
        "BrakeLightLeft", "BrakeLightRight", "WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"
    ];

    [GeneratedRegex(@"\[node name=""(\w+)""")]
    private static partial Regex NodeName();

    /// <summary>
    /// <c>--check-vehicle</c>: prints the package validation and the features present or absent. Returns 0 when the package loads and validates.
    /// </summary>
    public static int Check(string packagesDirectory, string id)
    {
        string folder = Path.Combine(packagesDirectory, id);
        string manifest = Path.Combine(folder, "vehicle.json");
        if (!File.Exists(manifest))
        {
            Console.Error.WriteLine($"FAIL  {id} : {manifest} introuvable.");
            return 1;
        }

        VehiclePackageDefinition package;
        try
        {
            package = VehicleConfigLoader.LoadPackage(manifest);
            _ = package.Physics.ToVehicleSpecs();
            VehiclePackages.VerifyOptionalSections(folder, package);
        }
        catch (Exception exception) when (exception is InvalidOperationException or InvalidDataException or IOException or System.Text.Json.JsonException or ArgumentException)
        {
            Console.WriteLine($"FAIL  {id} : package invalide : {exception.Message}");
            return 1;
        }

        Console.WriteLine($"PASS  {id} ({package.DisplayName}) : manifeste valide");
        Console.WriteLine("Données (vehicle.json) :");
        Feature("carte aérodynamique", package.Physics.Aerodynamics?.AeroMap is not null);
        Feature("cockpit (aides, répartition, cartographies)", package.Physics.Cockpit is not null);
        Feature("écran de tableau de bord", package.DashboardDisplay is not null);
        Feature("afficheur de chrono", package.LapTimerDisplay is not null);
        Feature("LED du tableau de bord", package.DashboardLights is not null);
        Feature("moteur synthétisé (audio.pipeEngine)", package.Audio?.PipeEngine is not null);
        Feature("vibrations des vibreurs", package.Audio?.CabinVibration is { ValueKind: System.Text.Json.JsonValueKind.Object });
        Feature("porte-clés (visual.keychain)", package.Visual.KeychainEnabled);
        Feature("essuie-glaces (visual.wipers) : " + (package.Visual.Wipers?.Blades.Count ?? 0) + " balai(s)", package.Visual.Wipers is not null);

        Console.WriteLine("Nœuds du modèle (visual.nodes) :");
        VehicleVisualNodes? declared = package.Visual.Nodes;
        Feature("harnais : " + (declared?.Harness ?? "—"), declared?.Harness is not null);
        Feature("filet de vitre : " + (declared?.WindowNet ?? "—"), declared?.WindowNet is not null);
        Feature("rétroviseur central : " + (declared?.CenterMirror ?? "—"), declared?.CenterMirror is not null);
        Feature("pare-brise : " + (declared?.Windshield ?? "—"), declared?.Windshield is not null);
        Feature("rétroviseurs latéraux : " + (declared?.SideMirrors is { Count: > 0 } sides ? string.Join(", ", sides) : "—"), declared?.SideMirrors is { Count: > 0 });
        Feature("peluche : " + (package.Visual.Keychain?.Model ?? "—"), package.Visual.KeychainEnabled);

        Console.WriteLine("Modèle (" + package.Visual.Scene + ") :");
        string scene = Path.Combine(folder, package.Visual.Scene);
        if (!File.Exists(scene))
        {
            Console.WriteLine($"  absent  fichier de scène introuvable : {package.Visual.Scene}");
            return 0;
        }

        HashSet<string> nodes = NodeName().Matches(File.ReadAllText(scene)).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        foreach (string marker in ModelMarkers) Feature(marker, nodes.Contains(marker));
        return 0;
    }

    private static void Feature(string name, bool present) => Console.WriteLine($"  {(present ? "présent" : "absent ")}  {name}");
}
