using RacingGame.Host;
using RacingGame.Host.Loader;

namespace RacingGame.Launcher;

/// <summary>Racine de composition chargée depuis le dossier de l'exécutable : le launcher n'en garde que ses services.</summary>
internal static class LauncherHost
{
    private static ILauncherServices? s_services;

    internal static ILauncherServices Services => s_services ??= ((ILauncherFactory)HostFactoryLoader.Load(AppContext.BaseDirectory, "RacingGame.Composition")).Launcher;
}
