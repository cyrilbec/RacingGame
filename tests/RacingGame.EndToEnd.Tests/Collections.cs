using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Collection des tests qui lancent un processus, ouvrent un tube nommé ou composent l'hôte natif : jamais en parallèle avec un autre test.</summary>
[CollectionDefinition("Processus", DisableParallelization = true)]
public sealed class ProcessusCollection;

/// <summary>Installe la fabrique de l'hôte natif une fois par assemblage (ce que fait la racine de composition en jeu).</summary>
public sealed class HoteNatifFixture
{
    public HoteNatifFixture() => RacingGame.Host.Native.NativeHostFactory.Install(new RacingGame.Host.HostFactory());
}
