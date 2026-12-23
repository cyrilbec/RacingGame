using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Cadences et mesures de la boucle temps réel affichées par le HUD de télémétrie FFB (version 7).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct FfbView
{
    public int SimulationHz, FeedbackHz, EffectiveFeedbackHz;
    /// <summary>0 simulation arrêtée, 1 mesure en cours, 2 fenêtre complète (les valeurs ci-dessous sont valides).</summary>
    public byte LoopState;
    public int RequestedHz;
    public float AchievedHz, AchievedBatchHz, AverageCalculationMs, MaxCalculationMs, AverageLatenessMs, MaxLatenessMs;
    public float PublishToSendAverageMs, PublishToSendMaxMs;
    public int OverBudgetBatches, CatchUpBatches, DroppedBatches;
    // Latence logicielle du volant, en ms, sur la dernière seconde (0 : pas de mesure). Lecture du périphérique jusqu'à la fin du pas physique,
    // jusqu'à l'envoi du couple, jusqu'à la construction de l'image. L'écran et l'actionneur du volant ne sont pas compris.
    public float WheelToPhysicsAverageMs, WheelToPhysicsP99Ms, WheelToPhysicsMaxMs;
    public float WheelToTorqueAverageMs, WheelToTorqueP99Ms, WheelToTorqueMaxMs;
    public float WheelToImageAverageMs, WheelToImageP99Ms, WheelToImageMaxMs;
}
