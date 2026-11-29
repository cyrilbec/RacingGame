namespace RacingGame.Frontend.Settings;

/// <summary>État de gomme de la piste choisi pour chaque spéciale (<c>rubber-levels.json</c>), de 0 à 1.</summary>
public sealed record RubberLevelSettingsStore
{
    public const string FileName = "rubber-levels.json";

    public static RubberLevelSettingsStore Default { get; } = new();

    public Dictionary<string, float> Levels { get; init; } = new();

    public float Get(string stageId) => Levels.TryGetValue(stageId, out float level) ? level : 0f;

    /// <summary>Copie avec le niveau de la spéciale, borné à 0–1.</summary>
    public RubberLevelSettingsStore WithLevel(string stageId, float level)
    {
        Dictionary<string, float> levels = new(Levels) { [stageId] = Math.Clamp(level, 0f, 1f) };
        return new() { Levels = levels };
    }

    public static RubberLevelSettingsStore Load(string directory) =>
        SettingsFile.Read(directory, FileName, FrontendJsonContext.Default.RubberLevelSettingsStore) ?? Default;

    public bool Save(string directory) =>
        SettingsFile.Write(directory, FileName, this, FrontendJsonContext.Default.RubberLevelSettingsStore);
}
