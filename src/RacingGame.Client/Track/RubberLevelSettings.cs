using Godot;

namespace RacingGame.Client.Track;

/// <summary>Persists the selected track rubber state independently for each stage.</summary>
internal static class RubberLevelSettings
{
    private const string Path = "user://rubber-levels.cfg";
    private static readonly ConfigFile s_file = Load();

    public static float Get(string stageId) => (float)s_file.GetValue("stages", stageId, 0f);

    public static void Set(string stageId, float level)
    {
        s_file.SetValue("stages", stageId, Math.Clamp(level, 0f, 1f));
        Error result = s_file.Save(Path);
        if (result != Error.Ok) GD.PushWarning($"Impossible d'enregistrer l'état de piste : {result}.");
    }

    private static ConfigFile Load()
    {
        ConfigFile file = new();
        Error result = file.Load(Path);
        if (result is not (Error.Ok or Error.FileNotFound))
            GD.PushWarning($"Réglages d'état de piste ignorés : {result}.");
        return file;
    }
}
