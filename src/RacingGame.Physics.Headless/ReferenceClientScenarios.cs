using System.Diagnostics;
using System.Text.Json;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Client de référence (Python, ctypes, en-têtes seuls) : lanceur et scénarios « client de référence : ».
/// Aucune horloge ni durée : <c>WaitForExit</c> ne sert que de borne de sécurité, le client attend un état de la simulation.
/// </summary>
internal static class ReferenceClientScenarios
{
    // Borne de sécurité du lanceur (production NativeAOT à froid comprise), pas un seuil de verdict.
    private const int SafetyBoundMilliseconds = 1_800_000;

    /// <summary>Résultat d'un lancement du client.</summary>
    private sealed record Launch(int ExitCode, string Output, string Errors, string OutputDirectory);

    /// <summary>Un seul processus à la fois produit la DLL (les contrôles de la suite sont des processus parallèles).</summary>
    private static void EnsureDll(string root)
    {
        using Mutex mutex = new(false, @"Local\rg-reference-client-dll");
        mutex.WaitOne();
        try
        {
            Launch built = Spawn(root, ["-SeulementDll"], "");
            Require(built.ExitCode == 0, $"DLL native non produite (preuve non exécutée) : code {built.ExitCode} {Tail(built.Errors)}{Tail(built.Output)}");
        }
        finally { mutex.ReleaseMutex(); }
    }

    private static Launch Run(params string[] clientArgs)
    {
        string root = Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!;
        EnsureDll(root);
        string output = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-refclient-"));
        Directory.CreateDirectory(output);
        string[] args = [.. clientArgs, "--sortie", output];
        return Spawn(root, args, output);
    }

    private static Launch Spawn(string root, string[] args, string outputDirectory)
    {
        ProcessStartInfo info = new("powershell")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-File");
        info.ArgumentList.Add(Path.Combine(root, "tools", "reference_client", "run.ps1"));
        foreach (string a in args) info.ArgumentList.Add(a);
        using Process process = Process.Start(info) ?? throw new InvalidOperationException("powershell : lancement impossible (Python et PowerShell requis)");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> errors = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(SafetyBoundMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            throw new InvalidOperationException("client de référence : borne de sécurité du lanceur dépassée");
        }
        process.WaitForExit();
        return new Launch(process.ExitCode, output.Result, errors.Result, outputDirectory);
    }

    private static JsonElement Report(Launch launch)
    {
        string path = Path.Combine(launch.OutputDirectory, "rapport.json");
        Require(File.Exists(path), $"rapport absent (code {launch.ExitCode}) : {Tail(launch.Errors)}{Tail(launch.Output)}");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
    }

    private static string Tail(string text) => text.Length <= 600 ? text : text[^600..];

    /// <summary>ctypes construit des en-têtes seuls : sizeof et offsets égaux aux static_assert et à rg_frame_view_size().</summary>
    public static void VerifyBinding()
    {
        Launch launch = Run("--liaison");
        Require(launch.ExitCode == 0, $"liaison C : code {launch.ExitCode} {Tail(launch.Errors)}{Tail(launch.Output)}");
        Console.WriteLine($"    {launch.Output.Trim().Split('\n')[^1].Trim()}");
    }

    /// <summary>Sans DLL : chaque feuille des vues, chaque export et chaque type d'événement est rattaché à un besoin ou à une exemption.</summary>
    public static void VerifyCoverage()
    {
        string root = Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!;
        ProcessStartInfo info = new("python") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        info.ArgumentList.Add("-I");
        info.ArgumentList.Add(Path.Combine(root, "tools", "reference_client", "rg_reference_client.py"));
        info.ArgumentList.Add("--verifier-besoins");
        using Process process = Process.Start(info) ?? throw new InvalidOperationException("python : lancement impossible (Python requis)");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> errors = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(SafetyBoundMilliseconds)) { process.Kill(entireProcessTree: true); throw new InvalidOperationException("couverture des vues : borne de sécurité dépassée"); }
        process.WaitForExit();
        Require(process.ExitCode == 0, $"chemins non classés : {Tail(output.Result)}{Tail(errors.Result)}");
        Console.WriteLine($"    {output.Result.Trim().Split('\n')[^1].Trim()}");
    }

    private static JsonElement PlayAll()
    {
        Launch launch = Run("--parties", "sec,pluie,rejeu");
        JsonElement report = Report(launch);
        Require(launch.ExitCode == 0 || report.TryGetProperty("erreur", out _), $"client de référence : code {launch.ExitCode} {Tail(launch.Errors)}");
        if (report.TryGetProperty("erreur", out JsonElement error)) throw new InvalidOperationException("partie échouée : " + error.GetString());
        return report;
    }

    private static string Join(JsonElement array) => string.Join(", ", array.EnumerateArray().Select(e => e.ToString()));

    /// <summary>Les deux verdicts lisent la même partie, jouée une seule fois (elle tourne en temps réel) ; les deux échecs sont rendus.</summary>
    public static void VerifyPlayed()
    {
        JsonElement report = PlayAll();
        List<string> failures = [];
        foreach (Action<JsonElement> verdict in new Action<JsonElement>[] { VerifyApiOnly, VerifyNeeds })
        {
            try { verdict(report); }
            catch (InvalidOperationException exception) { failures.Add(exception.Message); }
        }
        Require(failures.Count == 0, string.Join(" | ", failures));
    }

    /// <summary>Partie jouée : aucun fichier du jeu ouvert, aucun symbole hors API, aucun jeton de matériau, tous les exports appelés ou exemptés.</summary>
    private static void VerifyApiOnly(JsonElement report)
    {
        Require(report.GetProperty("fichiers_ouverts").GetArrayLength() == 0, "fichiers du jeu ouverts : " + Join(report.GetProperty("fichiers_ouverts")));
        Require(report.GetProperty("symboles_hors_api").GetArrayLength() == 0, "symboles hors API : " + Join(report.GetProperty("symboles_hors_api")));
        Require(report.GetProperty("jetons_interdits").GetArrayLength() == 0, "jetons de matériau interdits : " + Join(report.GetProperty("jetons_interdits")));
        Require(report.GetProperty("exports_non_appeles").GetArrayLength() == 0, "exports non appelés ni exemptés : " + Join(report.GetProperty("exports_non_appeles")));
        Console.WriteLine($"    API seule : {report.GetProperty("exports_appeles").GetArrayLength()} exports appelés, {report.GetProperty("exports_exemptes").EnumerateObject().Count()} exemptés");
    }

    /// <summary>Partie jouée : aucun besoin <c>absent</c> ni <c>manque</c>.</summary>
    private static void VerifyNeeds(JsonElement report)
    {
        List<string> failing = [];
        int ok = 0;
        foreach (JsonElement need in report.GetProperty("besoins").EnumerateArray())
        {
            string state = need.GetProperty("etat").GetString()!;
            if (state == "ok" || state == "plan") { ok++; continue; }
            failing.Add($"{need.GetProperty("id").GetString()} [{state}] {need.GetProperty("detail").GetString()}");
        }
        // Diagnostic : le client écrit le motif quand il ne joue pas le rejeu (chemin absent de l'API, fichier non écrit dans sa borne).
        string motifRejeu = report.TryGetProperty("rejeu", out JsonElement rejeu) ? $" (rejeu : {rejeu.GetString()})" : "";
        Require(failing.Count == 0, $"{failing.Count} besoin(s) sans donnée{motifRejeu} : " + string.Join(" ; ", failing));
        Console.WriteLine($"    besoins couverts : {ok}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
