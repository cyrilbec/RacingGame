namespace RacingGame.Physics.Contracts;

/// <summary>Solveur qui lit l'air et la route de la météo pour la thermique du pneu (mode nouveau seulement ; sans effet sur une voiture historique).</summary>
public interface ITireAmbientReceiver
{
    void SetTireAmbient(float airC, float roadC);

    /// <summary>
    /// Pose la phase de la sous-cadence thermique (contrat C2) : la voiture d'indice de grille <paramref name="gridIndex"/> (0 pour le joueur)
    /// part avec <c>gridIndex mod N</c> ticks de session déjà accumulés, <c>N = ceil(4 ms × playerHz)</c> (4 à 1 000 Hz). Les voitures n'intègrent
    /// ainsi pas toutes au même tick. À appeler à la composition, avant le premier pas ; <c>Reset</c> la rétablit.
    /// </summary>
    void SetTireSubRatePhase(int gridIndex, int playerHz);
}
