namespace RacingGame.Session;

/// <summary>
/// Attente d'une échéance sur une horloge injectée. Les boucles temps réel lisent le temps sur un <see cref="TimeProvider"/> :
/// <see cref="TimeProvider.System"/> (Stopwatch) en jeu, attente par minuterie haute résolution. Une horloge virtuelle de contrôle
/// dérive de <see cref="TimeProvider"/> et implémente cette interface : l'échéance est servie quand le contrôle fait avancer le
/// temps, sans attente réelle, si bien que le verdict ne dépend ni de la charge ni de la vitesse de la machine.
/// </summary>
public interface IDeadlineWaiter
{
    /// <summary>Rend la main quand <see cref="TimeProvider.GetTimestamp"/> atteint <paramref name="deadline"/>.</summary>
    void WaitUntil(long deadline);
}
