namespace RacingGame.Host.Native;

/// <summary>
/// Fabrique de l'hôte reçue de la racine de composition (<c>RacingGame.Composition.Native</c>) : l'adaptateur ne construit aucun type de l'hôte.
/// Installée une fois au chargement de la bibliothèque ; remplaçable seulement par la vérification (<see cref="Injection"/>).
/// </summary>
internal static class NativeHostFactory
{
    private static IHostFactory? s_factory;

    /// <summary>Vérification : fabrique décorée et horloge des appuis des hôtes créés ensuite, exports compris ; nulle en jeu.</summary>
    internal static (IHostFactory Factory, TimeProvider Clock)? Injection { get; set; }

    internal static TimeProvider Clock => Injection?.Clock ?? TimeProvider.System;

    internal static IHostFactory Current => Injection?.Factory
        ?? s_factory
        ?? throw new InvalidOperationException("aucune fabrique d'hôte installée (racine de composition absente).");

    /// <summary>Installe la fabrique (premier appel seulement).</summary>
    internal static void Install(IHostFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        s_factory ??= factory;
    }
}
