using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AiLearning;

/// <summary>
/// Lance et arrête le calcul, qui est la commande sans fenêtre de <c>RacingGame.DevTools</c>. Elle tourne sur une copie de l'outil compilé, dans
/// <c>artifacts/atelier-ia/outil</c> : le dépôt se recompile et change de branche pendant un calcul de plusieurs heures.
/// </summary>
public sealed partial class Launcher(string root)
{
    private readonly object _gate = new();
    /// <summary>Ce que fait le lancement avant que le calcul n'écrive son avancement, ou ce qui l'a fait échouer ; nul au repos.</summary>
    public string? Preparing { get; private set; }

    [GeneratedRegex("^[a-z0-9_]+/[a-z0-9_]+$")]
    private static partial Regex Couple();

    /// <summary>Rend nul si le lancement est parti, sinon pourquoi il est refusé.</summary>
    public string? Start(JsonElement wanted)
    {
        string mode = wanted.GetProperty("mode").GetString() ?? "";
        string[] couples = [.. wanted.GetProperty("couples").EnumerateArray().Select(c => c.GetString() ?? "")];
        if (couples.Any(c => !Couple().IsMatch(c))) return "Couple circuit et voiture inconnu.";
        if (mode != "status" && couples.Length == 0) return "Aucun couple circuit et voiture choisi.";
        int threads = Math.Clamp(wanted.GetProperty("threads").GetInt32(), 1, Environment.ProcessorCount);
        List<string> arguments = mode switch
        {
            "status" => ["--ai-recompute", "--status"],
            "recompute" => ["--ai-recompute"],
            "observe" => ["--ai-limit", "--observe", "--pairs", "1", "--generations", $"{Math.Clamp(wanted.GetProperty("generations").GetInt32(), 2, 40)}"],
            _ => throw new InvalidOperationException($"Mode inconnu : {mode}"),
        };
        if (mode == "recompute" && wanted.GetProperty("force").GetBoolean()) arguments.Add("--force");
        if (couples.Length > 0) arguments.AddRange(["--couples", string.Join(',', couples)]);
        arguments.AddRange(["--threads", $"{threads}"]);
        lock (_gate)
        {
            if (Preparing is { } busy && !busy.StartsWith("Échec", StringComparison.Ordinal)) return "Un lancement est déjà en préparation.";
            if (Library.Running(root).Any()) return "Un calcul est déjà en route dans ce dossier.";
            Preparing = "Compilation de l'outil…";
        }
        _ = Task.Run(() =>
        {
            try { Preparing = Launch(arguments); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception) { Preparing = $"Échec du lancement : {ex.Message}"; }
        });
        return null;
    }

    private string? Launch(List<string> arguments)
    {
        string project = Path.Combine(root, "src", "RacingGame.DevTools"), tool = Path.Combine(root, "artifacts", "atelier-ia", "outil"), log = Path.Combine(root, "artifacts", "atelier-ia", "calcul.log");
        // Sans serveur de compilation persistant : il garderait des fichiers du dépôt ouverts.
        ProcessStartInfo build = new("dotnet") { WorkingDirectory = root, CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (string part in new[] { "build", project, "-c", "Release", "-nologo", "-v", "q", "-p:UseSharedCompilation=false", "-nodeReuse:false" }) build.ArgumentList.Add(part);
        using (Process compiler = Process.Start(build)!)
        {
            string output = compiler.StandardOutput.ReadToEnd();
            compiler.WaitForExit();
            if (compiler.ExitCode != 0) return $"Échec de la compilation : {output.Split('\n').FirstOrDefault(l => l.Contains("error"))?.Trim() ?? "voir dotnet build"}";
        }
        string built = Directory.GetFiles(Path.Combine(project, "bin", "Release"), "RacingGame.DevTools.dll", SearchOption.AllDirectories).Where(f => !f.Contains("ref" + Path.DirectorySeparatorChar)).OrderByDescending(File.GetLastWriteTimeUtc).First();
        if (Directory.Exists(tool)) Directory.Delete(tool, recursive: true);
        Copy(Path.GetDirectoryName(built)!, tool);
        // Le journal passe par l'interpréteur de commandes : le calcul écrit encore après la fermeture de la fenêtre, ce qu'un tube interdirait.
        string line = string.Join(' ', arguments.Select(a => $"\"{a}\""));
        ProcessStartInfo run = new("cmd.exe") { WorkingDirectory = root, CreateNoWindow = true, UseShellExecute = false, Arguments = $"/d /s /c \"dotnet \"{Path.Combine(tool, "RacingGame.DevTools.dll")}\" {line} > \"{log}\" 2>&1\"" };
        using Process started = Process.Start(run)!;
        for (int i = 0; i < 600; i++)
        {
            if (Library.Running(root).Any()) return null;
            if (started.HasExited) return started.ExitCode == 0 ? null : $"Échec du calcul (code {started.ExitCode}) : {File.ReadLines(log).LastOrDefault(l => l.Length > 0) ?? "journal vide"}";
            Preparing = "Démarrage du calcul…";
            Thread.Sleep(200);
        }
        return "Échec : le calcul n'a pas démarré en deux minutes.";
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (string directory in Directory.GetDirectories(from)) Copy(directory, Path.Combine(to, Path.GetFileName(directory)));
    }

    /// <summary>Demande l'arrêt : le calcul finit sa génération, enregistre et sort. <c>now</c> : tout de suite, en perdant la génération en cours.</summary>
    public string? Stop(JsonElement wanted)
    {
        bool now = wanted.GetProperty("now").GetBoolean(), any = false;
        foreach ((string work, int pid) in Library.Running(root))
        {
            any = true;
            File.WriteAllText(Path.Combine(work, Library.StopFile), "");
            if (!now) continue;
            try { using Process process = Process.GetProcessById(pid); process.Kill(entireProcessTree: true); }
            catch (ArgumentException) { }
        }
        return any ? null : "Aucun calcul en route dans ce dossier.";
    }
}
