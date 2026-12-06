using System.Runtime.CompilerServices;
using RacingGame.Host.Native;

namespace RacingGame.Host;

/// <summary>Racine de composition native : donne à l'adaptateur la fabrique de l'hôte au chargement de la bibliothèque.</summary>
internal static class NativeComposition
{
#pragma warning disable CA2255 // racine de composition : le chargement de la DLL native est le point d entree
    [ModuleInitializer]
    internal static void Install() => NativeHostFactory.Install(new HostFactory());
#pragma warning restore CA2255
}
