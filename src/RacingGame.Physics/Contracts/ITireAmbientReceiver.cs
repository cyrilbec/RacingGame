namespace RacingGame.Physics.Contracts;

/// <summary>Solveur qui lit l'air et la route de la météo pour la thermique du pneu (mode nouveau seulement ; sans effet sur une voiture historique).</summary>
public interface ITireAmbientReceiver
{
    void SetTireAmbient(float airC, float roadC);
}
