using RacingGame.Harness;
using RacingGame.Tests.Support;
namespace RacingGame.Architecture.Tests;

/// <summary>
/// Plan 83 prompt 04 : le client Godot est soumis à la même interdiction que le client Unreal (<see cref="FrontiereUnrealScenarios"/>) : aucun nom
/// de fichier de contenu hors liste admise, et aucun lecteur de JSON hors liste admise. Les jonctions de contenu et les dossiers de sortie sont exclus.
/// </summary>
internal static class FrontiereGodotScenarios
{
    /// <summary>Fichiers du client Godot admis à citer un nom de fichier de contenu, avec la raison.</summary>
    private static readonly Dictionary<string, string> AdmittedNames = new()
    {
        ["RacingGameRoot.cs"] = "chemin res:// du paquet du véhicule, jamais lu comme JSON",
    };

    /// <summary>Fichiers du client Godot admis à lire du JSON, avec la raison.</summary>
    private static readonly Dictionary<string, string> AdmittedJson = new()
    {
        ["Track/StageMaterials.cs"] = "EntryJson fourni par l'hôte",
        ["Track/TracksideField.Dynamic.cs"] = "VisualBindings fournis par SessionInfo via le contrat hôte",
    };

    /// <summary>Jonctions vers <c>content/</c> sous <c>src/clients/RacingGame.Client.Godot</c> : hors du parcours.</summary>
    private static readonly string[] ContentJunctions = ["vehicles", "stages", "surfaces", "vegetation", "trackside", "wildlife"];

    /// <summary>Dossiers de sortie de build : hors du parcours.</summary>
    private static readonly string[] BuildOutputs = ["obj", "bin", ".godot"];

    private static bool IsExcluded(string relative)
    {
        string[] parts = relative.Split('/');
        return parts.Any(BuildOutputs.Contains) || ContentJunctions.Contains(parts[0]);
    }

    /// <summary>Écarts d'un fichier (chemin relatif, barres obliques) : nom de fichier de contenu ou lecteur de JSON hors liste admise.</summary>
    internal static List<string> FileHits(string relative, string text)
    {
        List<string> hits = [];
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.TrimStart(' ', '\t').StartsWith("//", StringComparison.Ordinal)) continue;
            if (!AdmittedNames.ContainsKey(relative))
                foreach (string name in FrontiereUnrealScenarios.ForbiddenFiles)
                    if (line.Contains(name, StringComparison.Ordinal)) hits.Add($"{relative}:{i + 1} : {name}");
            if ((line.Contains("JsonDocument", StringComparison.Ordinal) || line.Contains("JsonSerializer", StringComparison.Ordinal))
                && !AdmittedJson.ContainsKey(relative))
                hits.Add($"{relative}:{i + 1} : lecture de JSON hors de la liste admise");
        }
        return hits;
    }

    /// <summary>Aucun nom de fichier de contenu ni lecteur de JSON hors liste admise dans le client Godot ; auto-test sur une ligne fictive.</summary>
    public static void VerifyNoContentFile()
    {
        Require(FileHits("Probe.cs", "var route = \"route.json\";").Count > 0, "auto-test : « route.json » hors liste non rejeté");
        string sources = Path.Combine(TestPaths.Source, "clients", "RacingGame.Client.Godot");
        foreach (string key in AdmittedNames.Keys.Concat(AdmittedJson.Keys))
            Require(File.Exists(Path.Combine(sources, key.Replace('/', Path.DirectorySeparatorChar))), $"fichier admis absent du client : {key} (liste périmée)");
        List<string> found = [];
        int count = 0;
        foreach (string file in Directory.GetFiles(sources, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(sources, file).Replace('\\', '/');
            if (IsExcluded(relative)) continue;
            count++;
            found.AddRange(FileHits(relative, File.ReadAllText(file)));
        }
        // Anciennes formules de présentation (commentaires compris) : C# et shaders.
        foreach (string file in Directory.GetFiles(sources, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cs") || f.EndsWith(".gdshader")))
        {
            string relative = Path.GetRelativePath(sources, file).Replace('\\', '/');
            if (IsExcluded(relative)) continue;
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
                foreach (string token in FrontiereUnrealScenarios.RemovedFormulaTokens)
                    if (lines[i].Contains(token, StringComparison.Ordinal)) found.Add($"{relative}:{i + 1} : {token}");
        }
        Require(FileHits("Probe.cs", "x").Count == 0 && FrontiereUnrealScenarios.RemovedFormulaTokens.Contains("ColorTemperature"), "auto-test : jeton de formule supprimée absent de la liste");
        Require(found.Count == 0, $"{found.Count} fichier(s) de contenu ou JSON hors liste admise dans le client Godot : {string.Join(" ; ", found.Take(25))}");
        Console.WriteLine($"    client Godot sans fichier de contenu : {count} fichiers C#, {FrontiereUnrealScenarios.ForbiddenFiles.Length} noms interdits, {FrontiereUnrealScenarios.RemovedFormulaTokens.Length} jetons de formule supprimée, {AdmittedNames.Count + AdmittedJson.Count} entrées admises");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
