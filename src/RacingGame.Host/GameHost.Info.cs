namespace RacingGame.Host;

// Données de chargement du client (contrat-chargement.md) : construites une fois après Compose, valables jusqu'à Dispose.
public sealed partial class GameHost
{
    private SessionInfo? _info;

    /// <summary>Données de chargement de la session ; valable après <see cref="Compose"/>.</summary>
    public SessionInfo Info => _info ?? throw new InvalidOperationException("Call Compose or Start first.");
}
