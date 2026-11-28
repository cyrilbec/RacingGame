namespace RacingGame.Session;

/// <summary>Supported fixed rates shared by simulation and force feedback.</summary>
/// <remarks>
/// Above 1 000 Hz the solver still advances at a fixed step (1/2 000 s at 2 000 Hz) but the realtime loop groups
/// <see cref="SubStepsPerBatch"/> steps behind one 1 ms deadline: Windows cannot wake a thread every 250 µs reliably.
/// The force feedback output is decimated to one value per batch.
/// </remarks>
public readonly record struct SimulationRate
{
    /// <summary>Game default, read only by the client configuration and the replay fallback.</summary>
    public const int DefaultFrequencyHz = 2000;
    /// <summary>Reference rate of scenarios, AI and <c>default(SimulationRate)</c>.</summary>
    public const int ReferenceFrequencyHz = 400;
    /// <summary>Highest rate at which a deadline wakes the loop for each step.</summary>
    public const int MaxDeadlineHz = 1000;
    public static ReadOnlySpan<int> SupportedFrequenciesHz => [400, 800, 1000, 2000];
    /// <summary>Rates the player can choose; every supported rate is offered.</summary>
    public static ReadOnlySpan<int> SelectableFrequenciesHz => [400, 800, 1000, 2000];
    public int FrequencyHz { get; }
    public double StepSeconds => 1d / FrequencyHz;
    public float StepDeltaSeconds => (float)StepSeconds;
    /// <summary>Solver steps executed per loop deadline: 1 up to 1 000 Hz and 2 at 2 000 Hz.</summary>
    public int SubStepsPerBatch => FrequencyHz > MaxDeadlineHz ? FrequencyHz / MaxDeadlineHz : 1;
    /// <summary>Rate of loop deadlines, publications and force feedback outputs, in hertz.</summary>
    public int BatchFrequencyHz => FrequencyHz / SubStepsPerBatch;

    public SimulationRate(int frequencyHz)
    {
        if (frequencyHz is not (400 or 800 or 1000 or 2000))
            throw new ArgumentOutOfRangeException(nameof(frequencyHz), "Supported rates are 400, 800, 1000 and 2000 Hz.");
        FrequencyHz = frequencyHz;
    }
}
