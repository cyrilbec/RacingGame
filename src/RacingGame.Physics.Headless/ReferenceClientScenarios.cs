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
        using Mutex mutex = new(false, "Local\rg-reference-client-dll");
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
