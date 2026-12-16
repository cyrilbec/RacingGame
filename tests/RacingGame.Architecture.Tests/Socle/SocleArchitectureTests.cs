using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Architecture.Tests;

/// <summary>Tests nouveaux du plan 126 : graphe des projets de tests et état statique des assemblages du jeu.</summary>
public sealed class SocleArchitectureTests
{
    private static readonly string[] Assemblies =
    [
        "RacingGame.Physics", "RacingGame.Session", "RacingGame.AI", "RacingGame.ForceFeedback",
        "RacingGame.Controls", "RacingGame.Audio", "RacingGame.Frontend", "RacingGame.Host",
    ];

    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Fact(DisplayName = "socle : tests/ProjectGraph.props égal aux .csproj de tests/ (projets et références)")]
    public void Socle_ProjectGraphDesTests()
    {
        string tests = Path.Combine(TestPaths.Repository, "tests");
        Dictionary<string, (string[] References, string[] Packages)> graph = XDocument.Load(Path.Combine(tests, "ProjectGraph.props"))
            .Descendants("RgProject").ToDictionary(p => (string)p.Attribute("Include")!, p => (Names(p, "References"), Names(p, "Packages")));
        Dictionary<string, string> found = Directory.GetFiles(tests, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path)).ToDictionary(path => Path.GetFileNameWithoutExtension(path));
        Assert.True(found.Keys.Order().SequenceEqual(graph.Keys.Order()),
            $"projets de tests/ ({string.Join(", ", found.Keys.Order())}) différents de ceux de tests/ProjectGraph.props ({string.Join(", ", graph.Keys.Order())})");
        foreach ((string name, string path) in found)
        {
            string[] references = XDocument.Load(path).Descendants("ProjectReference")
                .Select(r => Path.GetFileNameWithoutExtension(((string)r.Attribute("Include")!).Replace('\\', '/'))).Order().ToArray();
            Assert.True(references.SequenceEqual(graph[name].References.Order()),
                $"{name} référence [{string.Join(", ", references)}], attendu [{string.Join(", ", graph[name].References)}]");
        }
    }

    [Fact(DisplayName = "socle : aucun état statique modifiable dans Physics, Session, AI, ForceFeedback, Controls, Audio, Frontend et Host")]
    public void Socle_EtatStatique()
    {
        Dictionary<string, string> allowed = ReadAllowList();
        HashSet<string> found = [];
        foreach (string name in Assemblies)
            foreach (Type type in SafeTypes(Assembly.Load(name)))
            {
                if (type.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.Name.StartsWith('<')) continue;
                foreach (FieldInfo field in type.GetFields(Declared))
                    if (!field.IsLiteral && !field.IsInitOnly && !field.IsDefined(typeof(CompilerGeneratedAttribute), false) && !field.Name.StartsWith('<'))
                        found.Add($"{type.FullName}.{field.Name}");
                foreach (PropertyInfo property in type.GetProperties(Declared))
                    if (property.SetMethod is { IsStatic: true })
                        found.Add($"{type.FullName}.{property.Name}");
            }
        string[] unlisted = found.Where(f => !allowed.ContainsKey(f)).Order(StringComparer.Ordinal).ToArray();
        string[] stale = allowed.Keys.Where(k => !found.Contains(k)).Order(StringComparer.Ordinal).ToArray();
        Assert.True(unlisted.Length == 0, $"{unlisted.Length} état(s) statique(s) modifiable(s) hors de etat-statique.txt : {string.Join(", ", unlisted)}");
        Assert.True(stale.Length == 0, $"lignes de etat-statique.txt sans champ correspondant : {string.Join(", ", stale)}");
    }

    private static Dictionary<string, string> ReadAllowList()
    {
        string path = Path.Combine(TestPaths.Repository, "tests", "RacingGame.Architecture.Tests", "etat-statique.txt");
        Dictionary<string, string> entries = new(StringComparer.Ordinal);
        foreach (string line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#')) continue;
            int cut = line.IndexOf(';');
            Assert.True(cut > 0 && cut < line.Length - 1, $"etat-statique.txt : « {line} » sans raison (Type.Champ;raison)");
            string key = line[..cut].Trim(), reason = line[(cut + 1)..].Trim();
            Assert.True(reason.Length > 0 && entries.TryAdd(key, reason), $"etat-statique.txt : « {key} » en double ou sans raison");
        }
        Assert.True(entries.Values.Distinct().Count() == entries.Count, "etat-statique.txt : une raison doit être propre à chaque ligne");
        return entries;
    }

    private static string[] Names(XElement project, string attribute) =>
        ((string?)project.Attribute(attribute) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool IsBuildOutput(string path)
    {
        string normalized = path.Replace('\\', '/');
        return normalized.Contains("/obj/") || normalized.Contains("/bin/");
    }

    private static IEnumerable<Type> SafeTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t is not null)!; }
    }
}
