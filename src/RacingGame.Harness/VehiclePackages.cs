using RacingGame.Audio;
using RacingGame.Physics.Configuration;

namespace RacingGame.Harness;

/// <summary>Dossiers de packages de véhicules et sections facultatives, lus par <c>--check-vehicle</c> et par le contrat des véhicules.</summary>
public static class VehiclePackages
{
    /// <summary>Package folders (those holding a <c>vehicle.json</c>) of a packages directory, sorted by name.</summary>
    public static string[] PackageFolders(string packagesDirectory) => Directory.Exists(packagesDirectory)
        ? Directory.GetDirectories(packagesDirectory).Where(folder => File.Exists(Path.Combine(folder, "vehicle.json")))
            .Order(StringComparer.Ordinal).ToArray()
        : [];

    /// <summary>Validates the optional sections that exist: dashboard screens, LEDs, cockpit, cabin vibration, Studio bank files.</summary>
    public static void VerifyOptionalSections(string folder, VehiclePackageDefinition package)
    {
        // LoadPackage already validated displays, cockpit (inside Physics) and audio; build the LED engine to check the node map.
        if (package.DashboardLights is { } lights) _ = new RacingGame.Host.Presentation.DashboardLightsEngine(RacingGame.Host.Presentation.DashboardLightsConversion.From(lights)!);
        if (package.Audio is { } audio)
        {
            AudioProfile profile = AudioProfile.FromVehicle(audio);
            if (audio.CabinVibration is { ValueKind: System.Text.Json.JsonValueKind.Object } section &&
                !(section.TryGetProperty("enabled", out System.Text.Json.JsonElement enabled) && enabled.ValueKind == System.Text.Json.JsonValueKind.False))
                Require(profile.CabinVibration is not null, "audio.cabinVibration ne se charge pas");
            foreach (string file in (audio.Bank is { } bank ? [bank] : Array.Empty<string>()).Concat(audio.StudioMasterBanks ?? []))
                Require(File.Exists(Path.Combine(folder, file)), $"fichier audio introuvable : {file}");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
