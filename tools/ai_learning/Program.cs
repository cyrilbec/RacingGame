using System.Diagnostics;

namespace AiLearning;

internal static class Program
{
    /// <summary>
    /// Sans option : la fenêtre. <c>--check &lt;dossier&gt; [--query "?…"] [--script "…"] [--seconds n]</c> : ouvre la fenêtre hors écran, y exécute le script,
    /// en écrit une image et les erreurs de la page, puis se ferme.
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (FindRoot() is not { } root)
        {
            MessageBox.Show("Dépôt du jeu introuvable : lancer l'atelier depuis le dépôt.", "Atelier IA");
            return 2;
        }
        string? check = Option(args, "--check");
        using Workshop window = new(root, Option(args, "--query") ?? "", check, Option(args, "--script"), int.TryParse(Option(args, "--seconds"), out int seconds) ? seconds : 9);
        Application.Run(window);
        return window.Failed ? 1 : 0;
    }

    private static string? Option(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static string? FindRoot()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (DirectoryInfo? directory = new(start); directory is not null; directory = directory.Parent)
                if (Directory.Exists(Path.Combine(directory.FullName, "content", "stages")) && Directory.Exists(Path.Combine(directory.FullName, "src", "RacingGame.DevTools"))) return directory.FullName;
        return null;
    }
}
