using Godot;
using RacingGame.Session;

namespace RacingGame.Client.Gameplay;

internal static class SimulationConfiguration
{
    private const string Path = "user://simulation.cfg";
    public static SimulationRate Load()
    {
        using ConfigFile config = new();
        if (config.Load(Path) != Error.Ok) return new(SimulationRate.DefaultFrequencyHz);
        Variant value = config.GetValue("simulation", "frequency_hz", SimulationRate.DefaultFrequencyHz);
        try
        {
            if (value.VariantType != Variant.Type.Int) return new(SimulationRate.DefaultFrequencyHz);
            int hz = (int)value.AsInt64();
            if (!SimulationRate.SupportedFrequenciesHz.Contains(hz)) throw new ArgumentOutOfRangeException(nameof(hz));
            return new(hz);
        }
        catch (ArgumentOutOfRangeException)
        {
            GD.PushWarning($"Supported simulation rates are 400, 800, 1000 and 2000 Hz. Using {SimulationRate.DefaultFrequencyHz} Hz.");
            return new(SimulationRate.DefaultFrequencyHz);
        }
    }
    /// <summary>Thread options from <c>[simulation]</c>: <c>high_priority</c> (default true), <c>affinity_core</c> (default none)
    /// and <c>max_catch_up_batches</c> (default 4).</summary>
    public static RealtimeLoopOptions LoadLoopOptions()
    {
        using ConfigFile config = new();
        RealtimeLoopOptions defaults = new();
        if (config.Load(Path) != Error.Ok) return defaults;
        Variant core = config.GetValue("simulation", "affinity_core", -1);
        Variant catchUp = config.GetValue("simulation", "max_catch_up_batches", defaults.MaxCatchUpBatches);
        Variant priority = config.GetValue("simulation", "high_priority", defaults.HighPriority);
        return new(priority.VariantType == Variant.Type.Bool ? priority.AsBool() : defaults.HighPriority,
            core.VariantType == Variant.Type.Int && core.AsInt64() >= 0 ? (int)core.AsInt64() : null,
            catchUp.VariantType == Variant.Type.Int ? (int)Math.Clamp(catchUp.AsInt64(), 0L, 50L) : defaults.MaxCatchUpBatches);
    }

    public static ForceFeedbackRate LoadForceFeedbackRate()
    {
        using ConfigFile config = new();
        if (config.Load(Path) != Error.Ok) return new(ForceFeedbackRate.DefaultFrequencyHz);
        Variant value = config.GetValue("force_feedback", "frequency_hz", ForceFeedbackRate.DefaultFrequencyHz);
        long hz = value.VariantType == Variant.Type.Int ? value.AsInt64() : -1;
        if (hz is 360 or 500 or 1000) return new((int)hz);
        GD.PushWarning($"Supported force feedback rates are 360, 500 and 1000 Hz. Using {ForceFeedbackRate.DefaultFrequencyHz} Hz.");
        return new(ForceFeedbackRate.DefaultFrequencyHz);
    }

    public static Error Save(ForceFeedbackRate rate)
    {
        using ConfigFile config = new();
        config.Load(Path);
        config.SetValue("force_feedback", "frequency_hz", rate.FrequencyHz);
        return config.Save(Path);
    }

    public static Error Save(SimulationRate rate)
    {
        using ConfigFile config = new();
        config.Load(Path); // keep the thread options already saved
        config.SetValue("simulation", "frequency_hz", rate.FrequencyHz);
        return config.Save(Path);
    }
}
