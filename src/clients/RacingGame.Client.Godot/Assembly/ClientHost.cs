using RacingGame.Host;
using RacingGame.Host.Loader;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>
/// Détenteur des services de l'hôte du client : la fabrique est chargée au premier accès, les services sont ouverts une fois au démarrage
/// (<see cref="Open"/>), avec la source de contenu du client. Les clients de l'hôte ne passent que par le contrat.
/// </summary>
internal static class ClientHost
{
    private static IHostFactory? s_factory;
    private static IHostServices? s_services;

    internal static IHostFactory Factory => s_factory ??= HostFactoryLoader.Load(CompositionDirectory, "RacingGame.Composition");

    // La composition est copiée à côté de l'assembly du client (cible CopyHostComposition).
    private static string CompositionDirectory => Path.GetDirectoryName(typeof(ClientHost).Assembly.Location) ?? AppContext.BaseDirectory;

    /// <summary>Services ouverts ; le premier appel de <see cref="Open"/> les crée.</summary>
    internal static IHostServices Services => s_services ?? Open();

    internal static IPresentationServices Presentation => Factory.Presentation;

    internal static IHostServices Open()
    {
        if (s_services is not null) return s_services;
        GodotContentStore content = GodotContentStore.Instance;
        HostLaunch launch = new(HostEngine.Godot, "", content.UserDataDirectory, 0, HostAudio.Fmod, false, true, null, content);
        return s_services = Factory.Open(in launch);
    }

    /// <summary>Reconfigure le lancement (fenêtre, simulateur de commandes, tube du launcher) : ferme les services puis les rouvre.</summary>
    internal static IHostServices Reopen(in HostLaunch launch)
    {
        s_services?.Dispose();
        return s_services = Factory.Open(in launch);
    }
}
