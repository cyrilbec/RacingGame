using Godot;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>Contenu du projet Godot : seul endroit qui préfixe "res://" les chemins de contenu.</summary>
internal static class GodotContentStore
{
    public static string ResPath(string path) => "res://" + path;

    /// <summary>
    /// Dossier de contenu nommé à l'hôte (données hors ressources du moteur) : dossier du projet Godot ; <c>content</c> à côté de
    /// l'exécutable une fois exporté. Outils : <c>--content-root &lt;dossier&gt;</c> après <c>--</c> nomme une copie d'essai.
    /// </summary>
    public static string ContentRoot => TrialRoot ?? (ClientHost.Factory.Startup.ResolveContentRoot(null) is { } root && OS.HasFeature("template")
        ? root
        : ProjectSettings.GlobalizePath("res://"));

    private static readonly string? TrialRoot = Argument("--content-root");

    private static string? Argument(string name)
    {
        string[] arguments = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(arguments, name);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }
}
