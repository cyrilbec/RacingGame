using System.Runtime.Loader;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>
/// Charge la racine de composition par son nom (chaîne de configuration, jamais un type référencé) depuis le dossier de l'assembly du client,
/// dans le contexte qui a chargé le contrat (même identité de type), et instancie l'unique implémentation de <see cref="IHostFactory"/>.
/// </summary>
internal static class HostComposerLoader
{
    private const string CompositionAssembly = "RacingGame.Composition";

    internal static IHostFactory Load()
    {
        AssemblyLoadContext context = AssemblyLoadContext.GetLoadContext(typeof(IHostFactory).Assembly) ?? AssemblyLoadContext.Default;
        string directory = Path.GetDirectoryName(typeof(HostComposerLoader).Assembly.Location) ?? AppContext.BaseDirectory;
        System.Reflection.Assembly assembly = context.LoadFromAssemblyPath(Path.Combine(directory, CompositionAssembly + ".dll"));
        Type[] types = [.. assembly.GetTypes().Where(t => !t.IsAbstract && typeof(IHostFactory).IsAssignableFrom(t))];
        if (types.Length != 1) throw new InvalidOperationException($"{types.Length} fabrique(s) dans {CompositionAssembly} (attendu 1).");
        return (IHostFactory)Activator.CreateInstance(types[0])!;
    }
}
