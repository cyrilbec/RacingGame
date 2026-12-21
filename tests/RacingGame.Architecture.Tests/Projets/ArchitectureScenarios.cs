using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using RacingGame.Tests.Support;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Architecture rules of docs/ARCHITECTURE.md (section « Règles ») checked on the sources and the built assemblies:
/// project graph and packages, client composition, native-library exception of the Godot client. Changing a rule means changing the table here and the document together.
/// </summary>
internal static class ArchitectureScenarios
{
    // Références (ensemble exact) et paquets de chaque projet de src/ : src/ProjectGraph.props, aussi lu au build (RG0001).
    private static readonly Dictionary<string, (string[] References, string[] Packages)> Graph =
        XDocument.Load(Path.Combine(SourceRoot(), "ProjectGraph.props")).Descendants("RgProject").ToDictionary(
            p => (string)p.Attribute("Include")!, p => (Names(p, "References"), Names(p, "Packages")));

    private static string[] Names(XElement project, string attribute) =>
        ((string?)project.Attribute(attribute) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static void Verify()
    {
        string src = SourceRoot();
        VerifyProjects(src);
        VerifyClientComposition(src);
        VerifyGodotResolverException(src);
        VerifyGameHostPartials(src);
        VerifyDedicatedServer(src);
    }

    // Le serveur dédié (plan 140, prompt 06) tourne sans fenêtre ni périphérique : aucune référence à l'hôte, aux clients, à FMOD ni à DirectInput, et aucun jeton de ces projets dans ses sources.
    private static readonly string[] DedicatedForbidden = ["RacingGame.Host", "RacingGame.Client", "RacingGame.Launcher", "RacingGame.Composition", "RacingGame.Audio", "RacingGame.Controls", "RacingGame.Harness", "Fmod", "DirectInput"];

    private static void VerifyDedicatedServer(string src)
    {
        const string name = "RacingGame.Race.Dedicated";
        Require(Graph.TryGetValue(name, out var entry) && entry.References.All(r => !DedicatedForbidden.Any(f => r.StartsWith(f, StringComparison.Ordinal))),
            $"{name} référence l'hôte, un client, FMOD ou DirectInput (ProjectGraph.props)");
        string directory = Path.Combine(src, name);
        List<string> hits = [];
        foreach (string path in Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path)) continue;
            string text = File.ReadAllText(path);
            foreach (string term in DedicatedForbidden)
                if (text.Contains(term, StringComparison.Ordinal)) hits.Add($"{Path.GetRelativePath(src, path).Replace('\\', '/')} ({term})");
        }
        Require(hits.Count == 0, $"le serveur dédié cite l'hôte, un client, FMOD ou DirectInput : {string.Join(", ", hits)}");
    }

    // Dossier = espace de noms : chaque .cs de Components/<D>/ déclare RacingGame.Physics.Components.<D>, ceux de la racine Components/ RacingGame.Physics.Components ; Simulation/ n'existe plus.
    public static void VerifyComponents()
    {
        string physics = Path.Combine(SourceRoot(), "RacingGame.Physics");
        Require(!Directory.Exists(Path.Combine(physics, "Simulation")), "le dossier Simulation/ existe encore : les composants vivent sous Components/<Domaine>/");
        string root = Path.Combine(physics, "Components");
        Require(Directory.Exists(root), "Components/ introuvable");
        Regex declared = new(@"^namespace\s+([\w.]+)\s*;", RegexOptions.Multiline);
        List<string> errors = [];
        foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path)) continue;
            string folder = Path.GetRelativePath(root, Path.GetDirectoryName(path)!).Replace('\\', '/');
            string expected = folder == "." ? "RacingGame.Physics.Components" : "RacingGame.Physics.Components." + folder.Replace('/', '.');
            Match match = declared.Match(File.ReadAllText(path));
            if (!match.Success || match.Groups[1].Value != expected)
                errors.Add($"{Path.GetRelativePath(physics, path).Replace('\\', '/')} : espace attendu {expected}, trouvé {(match.Success ? match.Groups[1].Value : "aucun")}");
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
    }

    // Liste fermée des partiels de GameHost (état en fin du plan 118) : une fonctionnalité s'ajoute dans HostFeatures.All, jamais en partiel ni en champ.
    private static readonly string[] GameHostFiles =
    [
        "GameHost.ClientRelay.cs", "GameHost.Commands.cs", "GameHost.Compose.cs", "GameHost.HostComputed.cs", "GameHost.Info.cs", "GameHost.Link.cs",
        "GameHost.Options.cs", "GameHost.Photo.cs", "GameHost.Presentation.cs", "GameHost.Recording.cs", "GameHost.Rehearsals.cs", "GameHost.Tick.cs", "GameHost.cs",
    ];

    private static void VerifyGameHostPartials(string src)
    {
        string[] files = Directory.GetFiles(Path.Combine(src, "RacingGame.Host"), "GameHost*.cs", SearchOption.TopDirectoryOnly).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).ToArray();
        Require(files.SequenceEqual(GameHostFiles.Order(StringComparer.Ordinal)),
            $"partiels de GameHost [{string.Join(", ", files)}] différents de la liste fermée [{string.Join(", ", GameHostFiles)}] : une fonctionnalité s'ajoute dans HostFeatures.All");
        string[] bad = typeof(RacingGame.Host.GameHost).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => typeof(RacingGame.Host.Features.IHostFeature).IsAssignableFrom(f.FieldType))
            .Select(f => f.Name).ToArray();
        Require(bad.Length == 0, $"champs de GameHost de type module : {string.Join(", ", bad)} (passer par HostFeatures.All et context.Get<T>())");
    }


    // G2 : seule exception, NativeLibrary.SetDllImportResolver pour le projet Godot (RG2010 refuse son écriture à la main) : la liste Godot
    // interdit tous les autres membres de NativeLibrary.
    private const string ResolverException = "SetDllImportResolver";

    private static void VerifyGodotResolverException(string src)
    {
        const string Prefix = "M:System.Runtime.InteropServices.NativeLibrary.";
        string[] banned = File.ReadAllLines(Path.Combine(src, "BannedSymbols.Godot.txt")).Where(l => l.Length > 0)
            .Select(l => l.Split(';')[0]).ToArray();
        Require(banned.All(l => l.StartsWith(Prefix, StringComparison.Ordinal)), "BannedSymbols.Godot.txt ne liste que des membres de NativeLibrary");
        string[] listed = banned.Select(l => l[Prefix.Length..].Split('(')[0]).Order(StringComparer.Ordinal).ToArray();
        string[] expected = typeof(System.Runtime.InteropServices.NativeLibrary)
            .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).Where(name => name != ResolverException).Order(StringComparer.Ordinal).ToArray();
        Require(listed.SequenceEqual(expected),
            $"BannedSymbols.Godot.txt interdit [{string.Join(", ", listed)}], attendu [{string.Join(", ", expected)}]");
        Require(File.ReadAllLines(Path.Combine(src, "BannedSymbols.NativeLibrary.txt"))
                .Any(l => l.StartsWith("T:System.Runtime.InteropServices.NativeLibrary;", StringComparison.Ordinal)),
            "BannedSymbols.NativeLibrary.txt n'interdit plus le type NativeLibrary aux autres clients");
    }

    private static void VerifyProjects(string src)
    {
        var found = Directory.GetFiles(src, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path)).ToDictionary(path => Path.GetFileNameWithoutExtension(path));
        Require(found.Keys.Order().SequenceEqual(Graph.Keys.Order()),
            $"projets de src/ ({string.Join(", ", found.Keys.Order())}) différents de ceux de ProjectGraph.props");
        foreach ((string name, string path) in found)
        {
            XDocument project = XDocument.Load(path);
            string[] references = project.Descendants("ProjectReference")
                .Select(r => Path.GetFileNameWithoutExtension((string)r.Attribute("Include")!.Value.Replace('\\', '/'))).Order().ToArray();
            Require(references.SequenceEqual(Graph[name].References.Order()),
                $"{name} référence [{string.Join(", ", references)}], attendu [{string.Join(", ", Graph[name].References)}]");
            Require(project.Descendants("PackageReference").All(p => Graph[name].Packages.Contains((string?)p.Attribute("Include")))
                && !project.Descendants("Reference").Any(),
                $"{name} déclare une référence binaire ou un paquet absent de ProjectGraph.props");
        }
    }

    // The client assembles nothing: session composition, the physics loop, stage and vehicle loading and the audio
    // runtime live in RacingGame.Host. Text search, comments included (as VerifyCoordinateConversions).
    private static readonly string[] CompositionTerms = ["SessionComposer", "RealtimePhysicsLoop", "StagePackage.Read", "VehicleConfigLoader", "new AudioRuntime"];

    private static void VerifyClientComposition(string src)
    {
        List<string> hits = [];
        foreach (string path in Directory.GetFiles(Path.Combine(src, "clients", "RacingGame.Client.Godot"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path)) continue;
            string relative = Path.GetRelativePath(src, path).Replace('\\', '/');
            string[] lines = File.ReadAllLines(path);
            foreach (string term in CompositionTerms)
                if (lines.Any(line => line.Contains(term, StringComparison.Ordinal)))
                    hits.Add($"{relative} : composition hors de RacingGame.Host ({term})");
        }
        Require(hits.Count == 0, string.Join(" ; ", hits.Distinct()));
    }

    private static bool IsBuildOutput(string path)
    {
        string normalized = path.Replace('\\', '/');
        return normalized.Contains("/obj/") || normalized.Contains("/bin/") || normalized.Contains("/.godot/");
    }

    private static string SourceRoot() => TestPaths.Source;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
