using Godot;
using RacingGame.Client.Assembly;
using RacingGame.Frontend.Settings;
using RacingGame.Session;

namespace RacingGame.Client.Gameplay;

/// <summary>Cadences et options de threads du client, lues et écrites dans <c>simulation-settings.json</c>.</summary>
internal static class SimulationConfiguration
{
    public static SimulationRate Load() => new(Read().FrequencyHz);

    /// <summary>Thread options: high priority (default true), affinity core (default none) and max catch-up batches (default 4).</summary>
    public static RealtimeLoopOptions LoadLoopOptions()
    {
        SimulationSettings settings = Read();
        return new(settings.HighPriority, settings.AffinityCore, settings.MaxCatchUpBatches);
    }

    public static ForceFeedbackRate LoadForceFeedbackRate() => new(Read().ForceFeedbackHz);

    public static Error Save(ForceFeedbackRate rate) => Update(settings => settings with { ForceFeedbackHz = rate.FrequencyHz });

    public static Error Save(SimulationRate rate) => Update(settings => settings with { FrequencyHz = rate.FrequencyHz });

    private static SimulationSettings Read() => SimulationSettings.Load(LegacySettingsImporter.SettingsDirectory);

    private static Error Update(Func<SimulationSettings, SimulationSettings> change) =>
        change(Read()).Save(LegacySettingsImporter.SettingsDirectory) ? Error.Ok : Error.Failed;
}
