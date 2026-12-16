using RacingGame.Harness;
using RacingGame.Tests.Support;
using System.Text.RegularExpressions;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Plan 79 : « le client applique, il ne calcule pas ». Analyse des sources seulement, commentaires ôtés : Godot ne cite plus les services de
/// présentation ni les services de menu, Unreal n'a plus de port de ces calculs. Les listes de jetons sont écrites ici et ne dépendent
/// d'aucun type du contrat (certains disparaissent pendant le plan).
/// </summary>
internal static class HoteCalculeScenarios
{
    // Membres de IPresentationServices, objets qu'il crée et répétitions remplacées. Les quatre conversions de repère gardent leur nom dans
    // CoordinateConverter.cs : seul l'accès au service les trahit (motif « .Presentation »).
    private static readonly string[] PresentationTokens =
    [
        "IPresentationServices", "CreateKeychain", "KeychainTwistFrame", "CreateDriverBody", "CreateWindowNet", "CreateWindscreenWater",
        "CreateDashboardLights", "CreateDashboardRehearsal", "ReadDashboardLights", "TryGetDashboardSignalIndex", "ComputeCameraAnchors",
        "SelectWakeCars", "ComputeWeatherLook", "TryMeasureTire", "ScatterUnit", "HashChunk", "BuildVergeMap", "ToEngineDirection",
        "IKeychainDynamics", "IDriverBodyDynamics", "IWindowNetDynamics", "IWindscreenWater", "IWindscreenDrops", "IDashboardLights",
        "IDashboardRehearsal", "IWiperRehearsal", "CreateWiperRehearsal",
    ];

    // Services et classes de menu (contrat-decisions.md, « Menus et réglages »).
    private static readonly string[] MenuTokens =
    [
        "SessionSetup", "ReplayLauncher", "VehicleCatalog", "StageCatalog", "WeatherMenuSettings", "RubberLevelSettings", "LegacySettingsImporter",
        "IHostMenuOptions", "OpenMenu", "OpenSettings", "IHostCatalog", "IHostReplays", "ILauncherServices", "Settings.SetMirror",
        "SetWeather(", "SetRubberLevel", "SetSimulationRate", "SetRenderQuality", "SetDisplayMode", "SetRenderEffect", "ImportRenderQuality",
        "ImportSimulation", "ImportWeather", "ImportRubber",
    ];

    // « using RacingGame.Host.Presentation; » nomme un espace de noms, pas le service.
    private static readonly Regex ServiceAccess = new(@"(?<!\bHost)\.\s*(?:Presentation|Catalog|Replays|Launcher)\b(?!\s*\.\s*cs\b)");

    // Ce qu'Unreal refait aujourd'hui (contrat-decisions.md, colonne « Unreal aujourd'hui »).
    private static readonly (string Port, string[] Tokens)[] UnrealPorts =
    [
        ("intégration du pendule", ["TwistFrame", "Distance - LoopToCenterM"]),
        ("intégration du pilote", ["FRacingDriverBody", "Oscillate(", "MaxSubstepSeconds"]),
        ("intégration du filet", ["FRacingWindowNet", "RippleOmega", "RippleVelocity"]),
        ("mesure de pneu", ["TryMeasure", "MinRho"]),
        ("table de signaux", ["enum class ERacingSignal", "LapDeltaSeconds = 25"]),
        ("sélection du sillage", ["Distance[Slot - 1]", "Speed > 10.0"]),
        ("tirage de l'herbe", ["HashParameters", "ARacingGrass::Hash", "FRandomStream Random(5)"]),
    ];

    private static string RepoRoot() => TestPaths.Repository;

    private static string StripComments(string text) =>
        Regex.Replace(Regex.Replace(text, @"/\*.*?\*/", m => new string('\n', m.Value.Count(c => c == '\n')), RegexOptions.Singleline), @"//[^\n]*", "");

    public static void VerifyGodot()
    {
        string root = Path.Combine(TestPaths.Source, "clients", "RacingGame.Client.Godot");
        string[] files = [.. new[] { "*.cs", "*.gd" }.SelectMany(pattern => Directory.GetFiles(root, pattern, SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f.Replace('\\', '/'), "/(obj|bin|\\.godot)/"))];
        Require(files.Length > 20, $"sources Godot introuvables sous {root}");
        List<string> found = [];
        foreach (string file in files)
        {
            string[] lines = StripComments(File.ReadAllText(file)).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string where = $"{Path.GetRelativePath(root, file)}:{i + 1}";
                foreach (string token in PresentationTokens.Concat(MenuTokens))
                    if (Regex.IsMatch(lines[i], @"(?<!\w)" + Regex.Escape(token) + (char.IsLetterOrDigit(token[^1]) ? @"(?!\w)" : "")))
                        found.Add($"{where} : {token}");
                foreach (Match access in ServiceAccess.Matches(lines[i])) found.Add($"{where} : {access.Value}");
            }
        }
        foreach (string line in found) Console.WriteLine("    cité : " + line);
        Require(found.Count == 0, $"{found.Count} citation(s) d'un service de présentation ou de menu par Godot : {string.Join(" ; ", found.Take(10))}");
        Console.WriteLine($"    Godot : {files.Length} sources, aucun service de présentation ni de menu");
    }

    public static void VerifyUnreal()
    {
        string root = Path.Combine(RepoRoot(), "src", "clients", "RacingGame.Client.Unreal", "Source");
        string[] files = [.. Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".h") || f.EndsWith(".cpp")) && !f.Replace('\\', '/').Contains("/Tests/"))];
        Require(files.Length > 20, $"sources Unreal introuvables sous {root}");
        List<string> found = [];
        foreach (string file in files)
        {
            string[] lines = StripComments(File.ReadAllText(file)).Split('\n');
            for (int i = 0; i < lines.Length; i++)
                foreach ((string port, string[] tokens) in UnrealPorts)
                    foreach (string token in tokens)
                        if (lines[i].Contains(token, StringComparison.Ordinal)) found.Add($"{port} : {Path.GetFileName(file)}:{i + 1} : {token}");
        }
        foreach (string line in found) Console.WriteLine("    port : " + line);
        string[] ports = [.. found.Select(f => f[..f.IndexOf(" : ", StringComparison.Ordinal)]).Distinct()];
        Require(found.Count == 0, $"{found.Count} jeton(s) de port dans Unreal ({string.Join(", ", ports)})");
        Console.WriteLine($"    Unreal : {files.Length} sources, aucun port");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
