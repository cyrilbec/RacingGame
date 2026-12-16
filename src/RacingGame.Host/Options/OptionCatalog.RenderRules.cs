namespace RacingGame.Host;

// Dépendances entre réglages de rendu, telles que le client Unreal les applique (RacingRenderQuality.cpp, RacingLookLight.cpp,
// RacingLookOptics.cpp, RacingPerf.cpp) et le client Godot (NvidiaUpscaling.cs, addon latency_upscaling).
public sealed partial class OptionCatalog
{
    /// <summary>Pourquoi le réglage ne peut pas avoir d'effet avec les autres choix actuels ; vide s'il en a un.</summary>
    private string NoEffectReason(HostRenderSetting setting)
    {
        if (setting == HostRenderSetting.StaticShadows) return NoPrecomputedShadows;
        if (_content.Engine == HostEngine.Godot) return GodotNoEffectReason(setting);
        if (_content.Engine != HostEngine.Unreal) return "";
        return setting switch
        {
            HostRenderSetting.UnrealDlss when Current(HostRenderSetting.UnrealAntiAliasing) is 0 or 1 =>
                "Sans effet : il faut l'anticrénelage TAA ou TSR",
            HostRenderSetting.UnrealRayReconstruction or HostRenderSetting.UnrealDlssModel
                when Current(HostRenderSetting.UnrealDlss) == 0 => "Sans effet : DLSS coupé",
            HostRenderSetting.UnrealReflectionLighting when _settings.RenderQuality == HostRenderQuality.Low => "Sans effet en qualité Bas",
            HostRenderSetting.UnrealReflectionLighting or HostRenderSetting.UnrealReflectionBounces
                when Current(HostRenderSetting.UnrealHardwareRayTracing) == 0 => "Sans effet : lancer de rayons matériel coupé",
            HostRenderSetting.UnrealReflectionLighting or HostRenderSetting.UnrealReflectionBounces
                or HostRenderSetting.UnrealTranslucentReflections
                when Current(HostRenderSetting.UnrealReflectionMethod) == 0 => "Sans effet : reflets en méthode Écran",
            HostRenderSetting.UnrealReflex when Current(HostRenderSetting.UnrealFrameGeneration) >= 2 =>
                "Toujours actif avec la génération d'images",
            HostRenderSetting.VolumetricFogQuality or HostRenderSetting.LightShafts => Needs(HostRenderEffect.VolumetricFog),
            HostRenderSetting.UnrealCloudDetail => Needs(HostRenderEffect.VolumetricClouds),
            HostRenderSetting.UnrealCloudShadowDetail => Needs(HostRenderEffect.VolumetricClouds) is { Length: > 0 } clouds
                ? clouds : Needs(HostRenderEffect.CloudShadows),
            HostRenderSetting.UnrealHeatMirage => Needs(HostRenderEffect.HeatHaze),
            HostRenderSetting.UnrealVignette => Needs(HostRenderEffect.FilmFinish),
            HostRenderSetting.UnrealMotionBlurAmount => Needs(HostRenderEffect.MotionBlur),
            HostRenderSetting.GrassDensity => Needs(HostRenderEffect.Scatter),
            _ => "",
        };
    }

    private string GodotNoEffectReason(HostRenderSetting setting) => setting switch
    {
        HostRenderSetting.ResolutionScale or HostRenderSetting.GodotUpscaler when Current(HostRenderSetting.GodotDlss) > 0 =>
            "Sans effet : le DLSS choisit la résolution",
        HostRenderSetting.GodotAntiAliasing when Current(HostRenderSetting.GodotDlss) > 0 && Current(HostRenderSetting.GodotAntiAliasing) == 5 =>
            "Sans effet : le DLSS remplace le TAA",
        // « Préréglage » laisse la synchronisation verticale du projet, active.
        HostRenderSetting.GodotFrameGeneration when Current(HostRenderSetting.VerticalSync) != 0 =>
            "Sans effet : il faut couper la synchronisation verticale",
        HostRenderSetting.GodotReflex when Current(HostRenderSetting.GodotFrameGeneration) >= 2 =>
            "Toujours actif avec la génération d'images",
        // Plan 130 retire la ligne si la coupure d'ombre par caméra est prouvée faisable.
        HostRenderSetting.MirrorShadows => "Sans effet sous Godot : pas de coupure d'ombre par caméra",
        // La priorité est décidée par l'hôte (EffectiveRenderSetting).
        HostRenderSetting.SunShadowDistance when _settings.RenderSetting(HostRenderSetting.GodotShadowDistance) != HostRenderSettingValues.Auto =>
            "Sans effet : « Distance des ombres » (Godot) est fixée",
        _ => "",
    };

    // Plan 131 retire la ligne quand des ombres précalculées sont fournies.
    private const string NoPrecomputedShadows = "Sans effet : aucun précalcul d'ombres fourni";

    /// <summary>Valeur appliquée : le choix enregistré, sinon celle de la qualité.</summary>
    private int Current(HostRenderSetting setting) =>
        _settings.RenderSetting(setting) is var value && value != HostRenderSettingValues.Auto
            ? value : RenderSettingTable.PresetValue(setting, _settings.RenderQuality, _content.Engine);

    private string Needs(HostRenderEffect effect) => _settings.IsRenderEffectEnabled(effect)
        ? "" : $"Sans effet : « {EffectLabels.First(e => e.Item1 == effect).Item2} » décoché";
}
