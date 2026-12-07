using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Loader;

namespace RacingGame.Host.Loader;

/// <summary>
/// Charge une racine de composition par son nom (chaîne de configuration, jamais un type référencé), dans le contexte qui a chargé le
/// contrat (même identité de type), et instancie son unique <see cref="IHostFactory"/>. Les dépendances absentes de ce contexte sont
/// résolues dans le même dossier. À appeler une fois par processus (l'appelant garde la fabrique).
/// </summary>
public static class HostFactoryLoader
{
    /// <exception cref="InvalidOperationException">La racine ne contient pas exactement une fabrique.</exception>
    /// <exception cref="FileNotFoundException">Racine absente du dossier.</exception>
    [RequiresUnreferencedCode("La racine de composition est chargée par nom : incompatible avec l'élagage.")]
    public static IHostFactory Load(string directory, string compositionAssembly)
    {
        AssemblyLoadContext context = AssemblyLoadContext.GetLoadContext(typeof(IHostFactory).Assembly) ?? AssemblyLoadContext.Default;
        context.Resolving += (loading, name) =>
        {
            string path = Path.Combine(directory, name.Name + ".dll");
            return name.Name is not null && File.Exists(path) ? loading.LoadFromAssemblyPath(path) : null;
        };
        Assembly assembly = context.LoadFromAssemblyPath(Path.Combine(directory, compositionAssembly + ".dll"));
        Type[] types = [.. assembly.GetTypes().Where(t => !t.IsAbstract && typeof(IHostFactory).IsAssignableFrom(t))];
        if (types.Length != 1) throw new InvalidOperationException($"{types.Length} fabrique(s) dans {compositionAssembly} (attendu 1).");
        return (IHostFactory)Activator.CreateInstance(types[0])!;
    }
}
