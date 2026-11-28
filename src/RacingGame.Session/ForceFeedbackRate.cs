namespace RacingGame.Session;

/// <summary>Rate at which the force feedback is sent to the wheel base, chosen by the player.</summary>
/// <remarks>
/// The physics publishes one steering sample per batch (<see cref="SimulationRate.BatchFrequencyHz"/>); a lower rate reads
/// the mean of the batches published since the previous read. <c>default</c> is 1 000 Hz.
/// </remarks>
public readonly record struct ForceFeedbackRate
{
    public const int DefaultFrequencyHz = 1000;
    public static ReadOnlySpan<int> SupportedFrequenciesHz => [360, 500, 1000];

    private readonly int _frequencyHz;

    public ForceFeedbackRate(int frequencyHz)
    {
        if (frequencyHz is not (360 or 500 or 1000))
            throw new ArgumentOutOfRangeException(nameof(frequencyHz), "Supported force feedback rates are 360, 500 and 1000 Hz.");
        _frequencyHz = frequencyHz;
    }

    public int FrequencyHz => _frequencyHz == 0 ? DefaultFrequencyHz : _frequencyHz;

    /// <summary>The rate actually reached: never above the physics batch rate.</summary>
    public int EffectiveFrequencyHz(SimulationRate physics) => Math.Min(FrequencyHz, physics.BatchFrequencyHz);

    /// <summary>True when every physics batch is sent, so the current per-batch path applies.</summary>
    public bool FollowsBatches(SimulationRate physics) => EffectiveFrequencyHz(physics) == physics.BatchFrequencyHz;
}
