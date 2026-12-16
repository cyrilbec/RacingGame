using RacingGame.Physics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using RacingGame.Host.Features;

namespace RacingGame.Host.Tests;

/// <summary>
/// « fonctionnalités : complètes » (plan 118) : chaque entrée de <see cref="HostFeatures.All"/> déclare des données, une lecture Godot
/// (ou une dérogation motivée), un scénario existant et une ancre de documentation existante.
/// </summary>
internal static partial class FonctionnalitesRegistreScenarios
{
    private const string Exemption = "dérogation : ";
    private const string NoBlock = "dérogation : sans bloc";

    public static void Verify()
    {
        string root = RepositoryRoot();
        string godot = Path.Combine(root, "src", "clients", "RacingGame.Client.Godot");
        string[] runNames = RunNames(Path.Combine(root, "tests"));
        List<string> errors = [];
        int exemptions = 0;
        foreach (HostFeatureEntry entry in HostFeatures.All)
        {
            FeatureRegistry r = entry.Registry;
            if (!DataExists(root, r.Data)) errors.Add($"{entry.Name} : données « {r.Data} » introuvables");

            if (entry.Writes.Length == 0)
            {
                if (r.GodotRead != NoBlock && !r.GodotRead.StartsWith(NoBlock, StringComparison.Ordinal)) errors.Add($"{entry.Name} : module sans bloc, GodotRead doit commencer par « {NoBlock} »");
            }
            else if (r.GodotRead.StartsWith(Exemption, StringComparison.Ordinal))
            {
                if (r.GodotRead.Length <= Exemption.Length + 3) errors.Add($"{entry.Name} : dérogation sans raison");
            }
            else
            {
                string file = Path.Combine(root, r.GodotRead.Replace('/', Path.DirectorySeparatorChar));
                if (!r.GodotRead.StartsWith("src/clients/RacingGame.Client.Godot/", StringComparison.Ordinal) || !File.Exists(file)) errors.Add($"{entry.Name} : fichier Godot « {r.GodotRead} » introuvable");
                else
                {
                    string text = File.ReadAllText(file);
                    if (!entry.Writes.Any(w => text.Contains(w, StringComparison.Ordinal))) errors.Add($"{entry.Name} : {r.GodotRead} ne contient aucun champ écrit ({string.Join(", ", entry.Writes)})");
                }
            }
            if (r.GodotRead.StartsWith(Exemption, StringComparison.Ordinal)) exemptions++;

            if (!runNames.Any(n => n == r.Scenario || n.StartsWith(r.Scenario + " (", StringComparison.Ordinal))) errors.Add($"{entry.Name} : scénario « {r.Scenario} » absent des tests (DisplayName)");
            if (!DocAnchorExists(root, r.Doc)) errors.Add($"{entry.Name} : documentation « {r.Doc} » introuvable");
            if (entry.Create is null) errors.Add($"{entry.Name} : fabrique nulle");
        }
        Console.WriteLine($"  fonctionnalités complètes : {HostFeatures.All.Length} entrées, {exemptions} sans lecture Godot propre (dérogations)");
        if (errors.Count > 0) throw new InvalidOperationException(string.Join(" ; ", errors));

        // Négatif : un registre incomplet est refusé.
        if (DataExists(root, "content/inexistant") || DocAnchorExists(root, "src/RacingGame.Host/README.md#ancre-inexistante"))
            throw new InvalidOperationException("auto-test : un registre incomplet est accepté");
    }

    // Libellés des tests (DisplayName) de tests/ : le scénario d'une fonctionnalité en est un, ou son préfixe suivi de « (… »).
    private static string[] RunNames(string testsDirectory) =>
        [.. Directory.EnumerateFiles(testsDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(file => DisplayNameRegex().Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value.Replace("\\\"", "\"")))];

    [GeneratedRegex(@"DisplayName = ""((?:[^""\\]|\\.)*)""")]
    private static partial Regex DisplayNameRegex();

    private static bool DataExists(string root, string data)
    {
        if (data == "aucune") return true;
        if (!data.StartsWith("content/", StringComparison.Ordinal)) return false;
        string[] parts = data.Split('/');
        return Exists(root, parts, 0);

        static bool Exists(string current, string[] parts, int i)
        {
            if (i == parts.Length) return File.Exists(current) || Directory.Exists(current);
            if (!parts[i].Contains('*')) return Exists(Path.Combine(current, parts[i]), parts, i + 1);
            if (!Directory.Exists(current)) return false;
            IEnumerable<string> children = i == parts.Length - 1 ? Directory.GetFileSystemEntries(current, parts[i]) : Directory.GetDirectories(current, parts[i]);
            return children.Any(c => Exists(c, parts, i + 1));
        }
    }

    private static bool DocAnchorExists(string root, string doc)
    {
        int hash = doc.IndexOf('#');
        if (hash <= 0) return false;
        string file = Path.Combine(root, doc[..hash].Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(file)) return false;
        string anchor = doc[(hash + 1)..];
        return File.ReadLines(file).Where(l => l.StartsWith('#')).Any(l => Slug(l.TrimStart('#').Trim()) == anchor);
    }

    // Anchor of a Markdown title: lower case, punctuation removed, spaces to hyphens (as GitHub).
    private static string Slug(string title) =>
        new([.. title.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').Select(c => c == ' ' ? '-' : c)]);

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? dir = new(Path.GetDirectoryName(SourceFile())!); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "src"))) return dir.FullName;
        throw new InvalidOperationException("racine du dépôt introuvable");
    }

    private static string SourceFile([CallerFilePath] string source = "") => source;
}
