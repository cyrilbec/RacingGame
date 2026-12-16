using RacingGame.HeaderGenerator;
using RacingGame.Harness;
using RacingGame.Tests.Support;
using System.Text.RegularExpressions;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Plan 73 : Godot et Unreal lisent la même vue. Trois scénarios sur les tables d'exceptions de
/// <see cref="FrontiereClientScenarios"/> et sur les sources des deux clients.
/// </summary>
internal static class FrontiereVueCommuneScenarios
{
    // Jetons de lecture de réglages de vue hors vue (contrat-inventaire.md, « Jetons »).
    private static readonly string[] Tokens =
    [
        "MirrorLeftCustom", "MirrorRightCustom", "MirrorCenterCustom", "MirrorLeft.", "MirrorRight.", "MirrorCenter.",
        "KeychainPendulumDynamics",
    ];

    // Feuilles lues par l'hôte sous un autre nom (propriétés calculées de StageView).
    private static readonly Dictionary<string, string> HostAliases = new() { ["BestSeconds"] = "Best", ["Flags"] = "IsRunning" };

    private static IEnumerable<(string Table, IReadOnlyDictionary<string, string> Entries)> Tables() =>
    [
        ("ReadElsewhere", FrameViewLeaves.ReadElsewhere),
    ];

    /// <summary>A : aucune valeur de table ne contient « transitoire » et aucune table PendingPlan* n'existe.</summary>
    public static void VerifyNoTransient()
    {
        List<string> found = [];
        foreach ((string table, IReadOnlyDictionary<string, string> entries) in Tables())
            foreach ((string field, string reason) in entries)
                if (reason.Contains("transitoire", StringComparison.OrdinalIgnoreCase)) found.Add($"{table} : {field} : {reason}");
        foreach (System.Reflection.FieldInfo f in typeof(FrontiereClientScenarios).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
            if (f.Name.StartsWith("PendingPlan", StringComparison.Ordinal)) found.Add($"table {f.Name}");
        Require(found.Count == 0, $"{found.Count} exception(s) transitoire(s) : {string.Join(" ; ", found)}");
        Console.WriteLine("    aucune exception transitoire");
    }

    /// <summary>B : toute exception de lecture hors [hôte] et [contrat] n'est lue par Unreal sous aucun nom ; une clé [hôte] a sa feuille dans le fichier cité.</summary>
    public static void VerifyBothClients()
    {
        string src = Path.GetDirectoryName(Path.GetDirectoryName(Path.Combine(TestPaths.Source, "clients", "RacingGame.Client.Godot")))!;
        string hostDirectory = Path.Combine(src, "RacingGame.Host");
        string unrealSources = Path.Combine(src, "clients", "RacingGame.Client.Unreal", "Source");
        List<string> problems = [];
        List<(string Path, string Text)> unreal = [];
        if (Directory.Exists(unrealSources))
            foreach (string file in Directory.GetFiles(unrealSources, "*.*", SearchOption.AllDirectories))
            {
                string normalized = file.Replace("\\", "/");
                if ((file.EndsWith(".h") || file.EndsWith(".cpp")) && !normalized.Contains("/Tests/")) unreal.Add((file, File.ReadAllText(file)));
            }
        foreach ((string field, string reason) in FrameViewLeaves.ReadElsewhere)
        {
            string[] segments = field.Split('.');
            string leaf = segments[^1];
            if (reason.StartsWith("[contrat]", StringComparison.Ordinal)) continue;
            if (reason.StartsWith("[hôte]", StringComparison.Ordinal))
            {
                Match cited = Regex.Match(reason, @"([\w/]+\.cs)");
                string? path = cited.Success ? Directory.GetFiles(hostDirectory, Path.GetFileName(cited.Value), SearchOption.AllDirectories).FirstOrDefault() : null;
                string name = HostAliases.TryGetValue(leaf, out string? alias) ? alias : leaf;
                if (path is null) problems.Add($"{field} : fichier hôte cité absent de la raison ou de src/RacingGame.Host");
                else if (!Regex.IsMatch(File.ReadAllText(path), $@"\b(?:{Regex.Escape(leaf)}|{Regex.Escape(name)})\b"))
                    problems.Add($"{field} : feuille absente de {Path.GetFileName(path)}");
                continue;
            }
            string snakeLeaf = NativeHeaderWriter.Snake(leaf);
            string snakeParent = segments.Length > 1 ? NativeHeaderWriter.Snake(segments[^2]) : "";
            Regex read = new($@"(?:\.|->)\s*{Regex.Escape(snakeLeaf)}\b");
            foreach ((string path, string text) in unreal)
                foreach (string line in text.Split('\n'))
                    if (read.IsMatch(line) && (snakeParent.Length == 0 || line.Contains(snakeParent, StringComparison.Ordinal)))
                    {
                        problems.Add($"{field} : lu par Unreal ({Path.GetFileName(path)}), absent de Godot");
                        goto next;
                    }
            next:;
        }
        Require(problems.Count == 0, $"{problems.Count} champ(s) non lus par les deux clients : {string.Join(" ; ", problems)}");
        Console.WriteLine("    champs lus par les deux clients");
    }

    /// <summary>C : Godot ne lit aucun réglage de vue hors de la vue.</summary>
    public static void VerifyGodotSettings()
    {
        List<string> found = [];
        foreach (string file in Directory.GetFiles(Path.Combine(TestPaths.Source, "clients", "RacingGame.Client.Godot"), "*.cs", SearchOption.AllDirectories))
        {
            string normalized = file.Replace("\\", "/");
            if (normalized.Contains("/obj/") || normalized.Contains("/bin/")) continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
                foreach (string token in Tokens)
                    if (lines[i].Contains(token, StringComparison.Ordinal)) found.Add($"{Path.GetFileName(file)}:{i + 1} : {token}");
        }
        Require(found.Count == 0, $"{found.Count} lecture(s) de réglages de vue hors vue : {string.Join(" ; ", found)}");
        Console.WriteLine("    Godot lit les réglages de vue par la vue");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
