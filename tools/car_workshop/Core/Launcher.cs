using System.Diagnostics;
using RacingGame.Host;

namespace CarWorkshop;

/// <summary>Lance le jeu du dépôt sur une voiture et un circuit, seul en piste, avec les derniers réglages de session du joueur.</summary>
public static class Launcher
{
    private static string Client => Path.Combine(Project.Root, "src", "clients", "RacingGame.Client.Godot");

    public static IReadOnlyList<string> Stages { get; } = [.. Directory.GetDirectories(Path.Combine(Project.Root, "content", "stages"))
        .Where(d => File.Exists(Path.Combine(d, "stage.json"))).Select(d => Path.GetFileName(d)!).Order()];

    /// <summary>Compile le client puis ouvre la partie ; rend un message d'échec, ou une chaîne vide.</summary>
    /// <param name="hidden">Sans image ni périphérique (contrôle de l'outil) : aucune force n'atteint un volant.</param>
    /// <param name="started">Reçoit la partie lancée.</param>
    public static async Task<string> Start(string vehicle, string stage, bool hidden = false, Action<Process>? started = null)
    {
        string? godot = Environment.GetEnvironmentVariable("RACINGGAME_GODOT") is { Length: > 0 } chosen ? chosen
            : Directory.Exists(Path.Combine(Project.Root, "Godot_exe")) ? Directory.GetFiles(Path.Combine(Project.Root, "Godot_exe"), "Godot_v*_mono_win64.exe").Order().LastOrDefault() : null;
        if (godot is null || !File.Exists(godot)) return "Godot introuvable : dossier Godot_exe ou variable RACINGGAME_GODOT.";
        using Process build = Process.Start(new ProcessStartInfo("dotnet", ["build", Client, "-c", "Debug", "-nologo", "-v", "q"]) { CreateNoWindow = true, RedirectStandardOutput = true })!;
        string output = await build.StandardOutput.ReadToEndAsync();
        await build.WaitForExitAsync();
        if (build.ExitCode != 0) return "Le jeu ne compile pas : " + (output.Split('\n').FirstOrDefault(l => l.Contains("error")) ?? $"code {build.ExitCode}").Trim();
        string request = Project.Output("session.json");
        Write(vehicle, stage, request);
        string[] arguments = hidden ? ["--headless", "--path", Client, "--", "--session", request, "--controls-simulator"] : ["--path", Client, "--", "--session", request];
        // Sortie du jeu sur disque plutôt que mêlée à celle du contrôle.
        if (Process.Start(new ProcessStartInfo(godot, hidden ? ["--log-file", Project.Output("jeu.log"), .. arguments] : arguments) { RedirectStandardOutput = hidden, RedirectStandardError = hidden }) is not { } game)
            return "Le jeu ne démarre pas.";
        if (hidden)
        {
            game.BeginOutputReadLine();
            game.BeginErrorReadLine();
        }
        started?.Invoke(game);
        return "";
    }

    public static void Write(string vehicle, string stage, string path)
    {
        SessionRequest last = OptionCatalog.Open(new DirectoryHostContent(Client, Project.UserData, HostEngine.Godot)).BuildRequest();
        (last with { VehicleId = vehicle, StageId = stage, ReplayPath = null, LiveryId = null, Opponents = [], RaceLaps = 0, Multiplayer = MultiplayerMode.None, Ghost = false }).Save(path);
    }
}
