using System.Text.Json;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Réglages du launcher : moteur choisi et un <see cref="EngineLaunchSettings"/> par moteur.</summary>
public sealed class LauncherSettings
{
    public HostEngine Engine { get; set; } = HostEngine.Godot;
    public Dictionary<HostEngine, EngineLaunchSettings> Engines { get; set; } = [];

    private static string FilePath => Path.Combine(LauncherHost.Services.UserDataRoot(), "launcher", "launcher-settings.json");

    public static LauncherSettings Load()
    {
        LauncherSettings settings;
        try
        {
            settings = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(FilePath)) ?? new()
                : new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            settings = new();
        }
        string? root = LauncherHost.Services.FindRepositoryRoot(AppContext.BaseDirectory);
        settings.Restore(HostEngine.Godot, DevelopmentGodot(root), root);
        settings.Restore(HostEngine.Unreal, DevelopmentUnreal(root), root);
        return settings;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public EngineLaunchSettings For(HostEngine engine) =>
        Engines.TryGetValue(engine, out EngineLaunchSettings? s) ? s : new EngineLaunchSettings(engine, "", "", "");

    private void Restore(HostEngine engine, EngineLaunchSettings defaults, string? root) =>
        Engines[engine] = Engines.TryGetValue(engine, out EngineLaunchSettings? stored) ? LauncherHost.Services.Reconcile(stored, defaults, root) : defaults;

    /// <summary>Défauts de développement ; racine introuvable : champs vides.</summary>
    private static EngineLaunchSettings DevelopmentGodot(string? root)
    {
        if (root is null) return new EngineLaunchSettings(HostEngine.Godot, "", "", "");
        string client = Path.Combine(root, "src", "clients", "RacingGame.Client.Godot");
        return new EngineLaunchSettings(HostEngine.Godot,
            Path.Combine(root, "Godot_exe", "Godot_v4.7.2-stable_mono_win64_console.exe"),
            "--path \"" + client + "\" --fullscreen -- --session {session} --link {link}", Path.Combine(root, "content"));
    }

    /// <summary>Défaut de développement du moteur Unreal ; racine introuvable : champs vides ; éditeur introuvable : exécutable vide.</summary>
    private static EngineLaunchSettings DevelopmentUnreal(string? root)
    {
        if (root is null) return new EngineLaunchSettings(HostEngine.Unreal, "", "", "");
        return new EngineLaunchSettings(HostEngine.Unreal, LauncherHost.Services.FindUnrealEditor() ?? "",
            "\"" + Path.Combine(root, "src", "clients", "RacingGame.Client.Unreal", "RacingGame.uproject") + "\" -game -session={session} -link={link}",
            Path.Combine(root, "content"));
    }
}
