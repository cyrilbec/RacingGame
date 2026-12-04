namespace RacingGame.Host;

public sealed partial class GameHost
{
    /// <summary>Relève les périphériques et prépare les commandes ; le moteur l'appelle à chaque image avant <see cref="Tick"/>.</summary>
    public void UpdateControls(double deltaSeconds) => _controls?.Update(deltaSeconds);

    /// <summary>Écrit les réglages en attente (fermeture de la fenêtre).</summary>
    public void FlushControls() => _controls?.Flush();

    /// <summary>API de vérification (scripts) : applique une action de cockpit par son nom ; rend le refus, vide si appliquée.</summary>
    public string AdjustCockpitNamed(string action) =>
        Controls.Cockpit.AdjustCockpit(Enum.Parse<RacingGame.Controls.ControlActionKind>(action)) ?? "";

    /// <summary>API de vérification (scripts) : applique une action de siège par son nom.</summary>
    public void AdjustSeatNamed(string action) =>
        Controls.Cockpit.AdjustSeat(Enum.Parse<RacingGame.Controls.ControlActionKind>(action));

    /// <summary>API de vérification (scripts) : copie le profil actif sous un autre nom ; rend le message d'erreur ou null.</summary>
    public string? DuplicateActiveProfileNamed(string name) => Controls.DuplicateActiveProfileNamed(name);
}
