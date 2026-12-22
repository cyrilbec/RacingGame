namespace RacingGame.Host;

/// <summary>
/// Niveau unique du décor de bord de piste (<see cref="HostRenderSetting.SceneryLevel"/>) : formule unique, tenue par le cœur, qui donne
/// la valeur de chaque réglage fin concerné. Complet = <see cref="HostRenderSettingValues.Auto"/> (le préréglage de qualité décide).
/// Un choix enregistré pour le réglage fin prime sur le niveau (voir <see cref="HostSettings.EffectiveRenderSetting"/>).
/// </summary>
internal static class SceneryLevels
{
    public const int Minimal = 0, Reduced = 1, Complete = 2;

    /// <summary>Réglages fins pilotés par le niveau.</summary>
    public static IReadOnlyList<HostRenderSetting> Settings { get; } =
    [
        HostRenderSetting.VegetationDistance, HostRenderSetting.GrassDensity, HostRenderSetting.GodotSceneryDetail,
        HostRenderSetting.GodotSceneryDistance, HostRenderSetting.TracksideScatter, HostRenderSetting.TracksideDistance,
        HostRenderSetting.TracksideShadows, HostRenderSetting.TracksideFarLimit,
    ];

    public static bool Drives(HostRenderSetting setting) => Settings.Contains(setting);

    /// <summary>Valeur du réglage fin pour ce niveau ; <see cref="HostRenderSettingValues.Auto"/> si Complet, hors niveau ou réglage non piloté.</summary>
    public static int Value(int level, HostRenderSetting setting)
    {
        if (level is not (Minimal or Reduced)) return HostRenderSettingValues.Auto;
        bool minimal = level == Minimal;
        return setting switch
        {
            HostRenderSetting.VegetationDistance => minimal ? 50 : 75,
            HostRenderSetting.GrassDensity => minimal ? 25 : 50,
            HostRenderSetting.GodotSceneryDetail => minimal ? 12 : 25,
            HostRenderSetting.GodotSceneryDistance => minimal ? 100 : 400,
            HostRenderSetting.TracksideScatter => minimal ? 0 : 50,
            HostRenderSetting.TracksideDistance => minimal ? 30 : 60,
            HostRenderSetting.TracksideShadows => minimal ? 0 : 1,
            HostRenderSetting.TracksideFarLimit => minimal ? 150 : 250,
            _ => HostRenderSettingValues.Auto,
        };
    }
}
