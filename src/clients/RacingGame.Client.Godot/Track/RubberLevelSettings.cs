using Godot;
using RacingGame.Client.Godot.Assembly;

namespace RacingGame.Client.Godot.Track;

/// <summary>Persists the selected track rubber state independently for each stage (<c>rubber-levels.json</c>, through the host).</summary>
internal static class RubberLevelSettings
{
    public static float Get(string stageId) => LegacySettingsImporter.Settings.RubberLevel(stageId);

    public static void Set(string stageId, float level)
    {
        if (!LegacySettingsImporter.Settings.SetRubberLevel(stageId, level)) GD.PushWarning("Impossible d'enregistrer l'état de piste.");
    }
}
