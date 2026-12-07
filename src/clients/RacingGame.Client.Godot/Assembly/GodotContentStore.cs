using Godot;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>Contenu du projet Godot : seul endroit qui préfixe "res://" les chemins de contenu.</summary>
internal static class GodotContentStore
{
    public static string ResPath(string path) => "res://" + path;

    /// <summary>
    /// Dossier de contenu nommé à l'hôte (données hors ressources du moteur) : dossier du projet Godot ; <c>content</c> à côté de
    /// l'exécutable une fois exporté.
    /// </summary>
    public static string ContentRoot => ClientHost.Factory.Startup.ResolveContentRoot(null) is { } root && OS.HasFeature("template")
        ? root
        : ProjectSettings.GlobalizePath("res://");
}
