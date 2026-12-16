using RacingGame.Harness;
using RacingGame.Tests.Support;
using System.Text.RegularExpressions;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Plan 81 : les rendus des deux clients (émissions des pneus, gerbes, flux Niagara) sont alimentés par <c>ParticleSpawns</c> seul : un client
/// ne recalcule ni le placement ni la vitesse d'une particule, et ne lit pas les anciens compteurs ni les tirages de l'hôte.
/// </summary>
internal static class FrontiereParticulesScenarios
{
    /// <summary>Jetons d'un calcul ou d'une lecture d'ancienne donnée, interdits dans les fichiers de rendu.</summary>
    private static readonly string[] ForbiddenTokens =
        ["EjectionVelocity", "ejection_velocity", ".Spawns[", "spawns.items", ".Styles[", "styles.items", "SprayBowSpawns", "SprayJetSpawns",
         "spray_bow_spawns", "spray_jet_spawns", "Throw(", "Gauss("];

    /// <summary>Jetons qu'un fichier de rendu doit porter : <c>ParticleSpawns</c> (Godot), <c>rg_host_particle_spawns</c> (Unreal), <c>ParticleLooks</c> et <c>rg_host_particle_looks</c>.</summary>
    private const string GodotSpawns = "ParticleSpawns", GodotLooks = "ParticleLooks", UnrealSpawns = "rg_host_particle_spawns", UnrealLooks = "rg_host_particle_looks";

    private static string RepoRoot() => TestPaths.Repository;

    /// <summary>Fichiers de rendu des deux clients, relatifs à la racine du dépôt, avec le chemin de lecture (<c>/</c>).</summary>
    private static string[] RenderFiles(string root)
    {
        string godot = Path.Combine(root, "src", "clients", "RacingGame.Client.Godot");
        string unreal = Path.Combine(root, "src", "clients", "RacingGame.Client.Unreal", "Source", "RacingGame");
        List<string> files =
        [
            .. Directory.GetFiles(Path.Combine(godot, "Vehicle"), "VehicleTireEmissions*.cs"),
            Path.Combine(godot, "Gameplay", "SprayView.cs"),
            Path.Combine(unreal, "RacingTireEmissions.cpp"),
            Path.Combine(unreal, "RacingSpray.cpp"),
            Path.Combine(unreal, "RacingNiagaraFeed.cpp"),
        ];
        return [.. files.Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal)];
    }

    private static string StripComments(string text) =>
        Regex.Replace(Regex.Replace(text, @"/\*.*?\*/", " ", RegexOptions.Singleline), @"//[^\n]*", " ");

    /// <summary>Retourne les problèmes trouvés : jetons interdits (fichier et jeton), jetons requis absents.</summary>
    private static List<string> Check(IReadOnlyDictionary<string, string> texts)
    {
        List<string> problems = [];
        foreach (var (file, text) in texts)
            foreach (string token in ForbiddenTokens)
                if (text.Contains(token, StringComparison.Ordinal)) problems.Add($"{file} : jeton interdit « {token} »");

        bool Has(string file, string token) => texts.TryGetValue(file, out string? text) && text.Contains(token, StringComparison.Ordinal);
        bool Any(IEnumerable<string> files, string token) => files.Any(f => Has(f, token));

        string[] godotTires = [.. texts.Keys.Where(f => f.Contains("/Vehicle/VehicleTireEmissions", StringComparison.Ordinal))];
        string spray = texts.Keys.FirstOrDefault(f => f.EndsWith("/SprayView.cs", StringComparison.Ordinal)) ?? "SprayView.cs";
        string[] unreal = [.. texts.Keys.Where(f => f.Contains("/RacingGame.Client.Unreal/", StringComparison.Ordinal))];

        if (!Any(godotTires, GodotSpawns)) problems.Add($"jeton requis absent : {GodotSpawns} dans Vehicle/VehicleTireEmissions*.cs");
        if (!Has(spray, GodotSpawns)) problems.Add($"jeton requis absent : {GodotSpawns} dans Gameplay/SprayView.cs");
        if (!Any(godotTires.Append(spray), GodotLooks)) problems.Add($"jeton requis absent : {GodotLooks} dans les fichiers Godot de rendu");
        if (!Any(unreal, UnrealSpawns)) problems.Add($"jeton requis absent : {UnrealSpawns} dans les fichiers Unreal de rendu");
        if (!Any(unreal, UnrealLooks)) problems.Add($"jeton requis absent : {UnrealLooks} dans les fichiers Unreal de rendu");
        return problems;
    }

    /// <summary>Le scénario réussit sur les fichiers actuels, et détecte un jeton interdit ajouté en mémoire dans un fichier de rendu.</summary>
    public static void Verify()
    {
        string root = RepoRoot();
        Dictionary<string, string> texts = [];
        foreach (string file in RenderFiles(root))
            texts[file] = StripComments(File.ReadAllText(Path.Combine(root, file)));

        // Témoin négatif : une copie en mémoire avec EjectionVelocity doit être refusée, avec le fichier et le jeton.
        string witness = texts.Keys.First(f => f.EndsWith("RacingTireEmissions.cpp", StringComparison.Ordinal));
        Dictionary<string, string> mutated = new(texts) { [witness] = texts[witness] + "\nconst auto Speed = EjectionVelocity;" };
        List<string> witnessProblems = Check(mutated);
        Require(witnessProblems.Any(p => p.Contains(witness, StringComparison.Ordinal) && p.Contains("EjectionVelocity", StringComparison.Ordinal)),
            $"témoin négatif non détecté : EjectionVelocity ajouté à {witness} ({witnessProblems.Count} problème(s))");

        List<string> problems = Check(texts);
        Require(problems.Count == 0, $"{problems.Count} problème(s) frontière particules : {string.Join(" ; ", problems.Take(25))}");
        Console.WriteLine($"    frontière particules : {texts.Count} fichiers de rendu, {ForbiddenTokens.Length} jetons interdits, témoin négatif détecté");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
