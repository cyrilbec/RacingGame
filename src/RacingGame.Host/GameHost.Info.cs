namespace RacingGame.Host;

// Données de chargement du client : construites une fois après Compose, valables jusqu'à Dispose.
public sealed partial class GameHost
{
    private SessionInfo? _info;

    /// <summary>Essuie-glaces joués hors boucle pour les outils de vérification du client ; null si le véhicule n'en déclare pas.</summary>
    IWiperRehearsal? IGameSession.CreateWiperRehearsal(WiperGeometry geometry) => CreateWiperRehearsal(geometry);

    public WiperRehearsal? CreateWiperRehearsal(WiperGeometry geometry) =>
        _definition.Visual.Wipers is { } wipers ? new WiperRehearsal(VehicleConfigurationInfo.ResolveSpecs(wipers, geometry)) : null;

    /// <summary>Données de chargement de la session ; valable après <see cref="Compose"/>.</summary>
    public SessionInfo Info => _info ?? throw new InvalidOperationException("Call Compose or Start first.");
}
