using RacingGame.Session;

namespace RacingGame.Frontend.Settings;

/// <summary>Cadence de simulation, cadence de retour de force et options de threads (<c>simulation-settings.json</c>).</summary>
public sealed record SimulationSettings
{
    public const string FileName = "simulation-settings.json";
    private static readonly RealtimeLoopOptions s_loop = new();

    public static SimulationSettings Default { get; } = new();

    public int FrequencyHz { get; init; } = SimulationRate.DefaultFrequencyHz;
    /// <summary>Physique du bord de piste (<c>trackside_physics.json</c>) ; absente du fichier = activée.</summary>
    public bool TracksidePhysics { get; init; } = true;
    /// <summary>Barrières de pneus déformables (objets <c>tireBarrier</c> du manifeste) ; absente du fichier = activée.</summary>
    public bool TireBarriers { get; init; } = true;
    public int ForceFeedbackHz { get; init; } = ForceFeedbackRate.DefaultFrequencyHz;
    public bool HighPriority { get; init; } = s_loop.HighPriority;
    /// <summary>Cœur imposé au thread de simulation ; <c>null</c> sans affinité.</summary>
    public int? AffinityCore { get; init; }
    public int MaxCatchUpBatches { get; init; } = s_loop.MaxCatchUpBatches;

    /// <summary>Valeurs ramenées dans les plages acceptées : une fréquence non prise en charge reprend le défaut.</summary>
    public SimulationSettings Normalized() => this with
    {
        FrequencyHz = SimulationRate.SupportedFrequenciesHz.Contains(FrequencyHz) ? FrequencyHz : SimulationRate.DefaultFrequencyHz,
        ForceFeedbackHz = ForceFeedbackRate.SupportedFrequenciesHz.Contains(ForceFeedbackHz) ? ForceFeedbackHz : ForceFeedbackRate.DefaultFrequencyHz,
        AffinityCore = AffinityCore is >= 0 ? AffinityCore : null,
        MaxCatchUpBatches = Math.Clamp(MaxCatchUpBatches, 0, 50),
    };

    public static SimulationSettings Load(string directory) =>
        SettingsFile.Read(directory, FileName, FrontendJsonContext.Default.SimulationSettings)?.Normalized() ?? Default;

    public bool Save(string directory) =>
        SettingsFile.Write(directory, FileName, Normalized(), FrontendJsonContext.Default.SimulationSettings);
}
