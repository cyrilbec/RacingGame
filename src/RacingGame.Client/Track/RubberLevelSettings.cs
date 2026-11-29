using Godot;
using RacingGame.Client.Assembly;
using RacingGame.Frontend.Settings;

namespace RacingGame.Client.Track;

/// <summary>Persists the selected track rubber state independently for each stage (<c>rubber-levels.json</c>).</summary>
internal static class RubberLevelSettings
{
    private static RubberLevelSettingsStore s_store = RubberLevelSettingsStore.Load(LegacySettingsImporter.SettingsDirectory);

    public static float Get(string stageId) => s_store.Get(stageId);

    public static void Set(string stageId, float level)
    {
        s_store = s_store.WithLevel(stageId, level);
        if (!s_store.Save(LegacySettingsImporter.SettingsDirectory)) GD.PushWarning("Impossible d'enregistrer l'état de piste.");
    }
}
