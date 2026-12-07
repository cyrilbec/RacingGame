namespace RacingGame.Host;

/// <summary>Qualité de rendu (jumelle de <c>RenderQualitySettings</c> : Bas, Moyen, Haut, Ultra).</summary>
public enum HostRenderQuality : byte { Low = 0, Medium = 1, High = 2, Ultra = 3 }

/// <summary>Effets graphiques désactivables ; la valeur est le rang du bit, jamais réordonnée.</summary>
public enum HostRenderEffect
{
    AlphaHash = 0, AutoExposure = 1, VolumetricClouds = 2, CloudShadows = 3, Sdfgi = 4, VolumetricFog = 5,
    MotionBlur = 6, HeatHaze = 7, Scatter = 8, RoadProbes = 9, SurfaceFamilies = 10, FarShadows = 11,
    ColorGrade = 12, FilmFinish = 13, Ssao = 14, Ssil = 15, Ssr = 16, WindTrees = 17,
    WindBranches = 18, WindGrass = 19, WindImpostors = 20, WindWake = 21,
}

/// <summary>Mode d'affichage : plein écran sans bordure, jamais exclusif.</summary>
public enum HostDisplayMode : byte { Windowed = 0, Fullscreen = 1 }

/// <summary>Réglages de rendu lus par un client (render-settings.json du dossier utilisateur) ; l'écriture passe par le launcher.</summary>
public interface IHostRenderSettings
{
    [NativeExport("rg_host_render_quality")]
    HostRenderQuality RenderQuality { get; }
    [NativeExport("rg_host_display_mode")]
    HostDisplayMode DisplayMode { get; }
    /// <summary>Masque des effets graphiques actifs (bit = <see cref="HostRenderEffect"/>), indépendant du préréglage.</summary>
    [NativeExport("rg_host_render_effects")]
    int RenderEffects { get; }
    [NativeExport("rg_host_render_effects")]
    bool IsRenderEffectEnabled(HostRenderEffect effect);
}
