using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>Fréquences proposées par les écrans de réglage, en hertz (jumelle de <c>SimulationRate</c> et <c>ForceFeedbackRate</c>).</summary>
public static class HostRates
{
    public static int DefaultSimulationHz => SimulationRate.DefaultFrequencyHz;
    public static int[] SelectableSimulationHz => SimulationRate.SelectableFrequenciesHz.ToArray();
    public static int DefaultFeedbackHz => ForceFeedbackRate.DefaultFrequencyHz;
    public static int[] SupportedFeedbackHz => ForceFeedbackRate.SupportedFrequenciesHz.ToArray();
}
