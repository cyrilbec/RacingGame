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
}
