using System.Reflection;
using System.Runtime.Loader;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>
/// Charge la racine de composition par son nom (chaîne de configuration, jamais un type référencé) depuis le dossier de l'exécutable,
/// instancie l'unique <see cref="IHostFactory"/> et n'en garde que les services du launcher. Les dépendances de l'hôte sont résolues
/// dans ce même dossier ; le contrat reste celui de l'exécutable (même identité de type).
/// </summary>
internal static class LauncherHost
{
    private const string CompositionAssembly = "RacingGame.Composition";
    private static ILauncherServices? s_services;

    internal static ILauncherServices Services => s_services ??= Load();

    private static ILauncherServices Load()
    {
        string directory = AppContext.BaseDirectory;
        AssemblyLoadContext.Default.Resolving += (_, name) =>
        {
            string path = Path.Combine(directory, name.Name + ".dll");
            return name.Name is not null && File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
        };
        Assembly assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(directory, CompositionAssembly + ".dll"));
        Type[] types = [.. assembly.GetTypes().Where(t => !t.IsAbstract && typeof(IHostFactory).IsAssignableFrom(t))];
        if (types.Length != 1) throw new InvalidOperationException($"{types.Length} fabrique(s) dans {CompositionAssembly} (attendu 1).");
        return ((IHostFactory)Activator.CreateInstance(types[0])!).Launcher;
    }
}
