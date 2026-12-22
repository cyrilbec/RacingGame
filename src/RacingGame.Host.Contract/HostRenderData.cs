namespace RacingGame.Host;

/// <summary>Qualité de rendu (jumelle de <c>RenderQualitySettings</c> : Bas, Moyen, Haut, Ultra).</summary>
public enum HostRenderQuality : byte { Low = 0, Medium = 1, High = 2, Ultra = 3 }

/// <summary>Effets graphiques désactivables ; la valeur est le rang du bit, jamais réordonnée.</summary>
public enum HostRenderEffect
{
    AlphaHash = 0, AutoExposure = 1, VolumetricClouds = 2, CloudShadows = 3, Sdfgi = 4, VolumetricFog = 5,
    MotionBlur = 6, HeatHaze = 7, Scatter = 8, RoadProbes = 9, SurfaceFamilies = 10, FarShadows = 11,
    ColorGrade = 12, FilmFinish = 13, Ssao = 14, Ssil = 15, Ssr = 16, WindTrees = 17,
    WindBranches = 18, WindGrass = 19, WindImpostors = 20, WindWake = 21, Seasons = 22,
}

/// <summary>
/// Réglages graphiques fins ; la valeur est le rang, jamais réordonnée. Préfixe <c>Godot</c> ou <c>Unreal</c> : réservé à ce
/// moteur ; sinon commun à tous.
/// </summary>
public enum HostRenderSetting
{
    ResolutionScale = 0, ShadowQuality = 1, GlobalIllumination = 2, ReflectionQuality = 3, VegetationDistance = 4,
    GrassDensity = 5, ParticleDensity = 6, FrameRateLimit = 7, VerticalSync = 8, GodotShadowDistance = 9,
    GodotUpscaler = 10, GodotAntiAliasing = 11, UnrealAntiAliasing = 12, UnrealDlss = 13, UnrealFrameGeneration = 14,
    UnrealHardwareRayTracing = 15, UnrealVirtualShadowMaps = 16, UnrealTextureQuality = 17, UnrealPostProcessQuality = 18,
    SprayRange = 19, EmitterCapacity = 20, ParticleCollision = 21, ParticleLighting = 22, ParticleSoftFade = 23,
    UnrealRayReconstruction = 24, UnrealReflectionLighting = 25, UnrealReflectionBounces = 26, UnrealTranslucentReflections = 27,
    ColorLut = 28, LensEffects = 29, UnrealBloomMethod = 30, DepthOfField = 31, VolumetricFogQuality = 32, LightShafts = 33,
    ExhaustHaze = 34, UnrealVolumetricParticles = 35,
    UnrealScannedSurfaces = 36,
    // 37 UnrealNaniteDisplacement et 38 UnrealDisplacementDetail : réservés, sonde S5 négative (plan 86).
    TracksideScatter = 39, UnrealLeafTransmission = 40, GrassVariation = 41,
    HeadlightShadows = 42, OpponentLights = 43, TrackLights = 44, PerfOverlay = 45,
    // 46 : bandes de pied de mur et de base de mur (plan 94).
    WallFoot = 46,
    UnrealReflex = 47, UnrealDynamicResolution = 48, UnrealMegaLights = 49, UnrealHdr = 50,
    // 51 : ciel en temps réel, recapture à chaque pas publié (plan 90).
    SkyRealtime = 51,
    // 52 à 70 : tout ce que la qualité décidait sans réglage dédié.
    UnrealViewDistanceQuality = 52, UnrealAntiAliasingQuality = 53, UnrealEffectsQuality = 54,
    UnrealFoliageQuality = 55, UnrealShadingQuality = 56, UnrealLandscapeQuality = 57,
    UnrealLumenDetail = 58, UnrealReflectionMethod = 59, UnrealCloudDetail = 60,
    UnrealCloudShadowDetail = 61, UnrealHeatMirage = 62, UnrealVignette = 63,
    UnrealMotionBlurAmount = 64, UnrealRainRipples = 65, UnrealRoadRainEffects = 66,
    UnrealRainDrops = 67, UnrealMistPuffs = 68, UnrealMirrorQuality = 69,
    UnrealMaterialQuality = 70,
    GodotMirrorRefresh = 71, GodotMirrorResolution = 72, GodotMirrorDistance = 73,
    GodotMirrorSsao = 74, GodotMirrorSsil = 75, GodotMirrorSsr = 76,
    GodotMirrorSdfgi = 77, GodotMirrorGlow = 78, GodotMirrorVolumetricFog = 79,
    UnrealMirrorRefresh = 80, UnrealMirrorResolution = 81, UnrealMirrorDistance = 82,
    UnrealMirrorSsao = 83, UnrealMirrorReflections = 84, UnrealMirrorGlobalIllumination = 85,
    UnrealMirrorGlow = 86, UnrealMirrorVolumetricFog = 87,
    // 90 à 94 : coût du rendu Godot sans effet visible (reflet de carrosserie, secteurs d'arbres, occulteurs).
    GodotBodyReflectionRefresh = 90, GodotBodyReflectionDistance = 91, GodotBodyReflectionDetail = 92,
    GodotVegetationSector = 93, GodotOcclusionCulling = 94,
    // 95 à 99 : fumée des pneus sous Unreal.
    UnrealSmokePersistence = 95, UnrealSmokeShading = 96, UnrealSmokeMotion = 97, UnrealSmokeEmission = 98, UnrealSmokeDetail = 99,
    UnrealTreeWindDistance = 100, UnrealTreeShadowWind = 101, UnrealInstanceUpdate = 102,
    // 103 : taille de l'atlas des ombres du soleil, en pixels (2048, 4096, 8192), indépendante de ShadowQuality.
    GodotShadowAtlasSize = 103,
    // 104 à 106 : NVIDIA sous Godot (addon latency_upscaling).
    GodotDlss = 104, GodotReflex = 105, GodotFrameGeneration = 106,
    // 107 : accentuation du tonemapper (r.Tonemapper.Sharpen = valeur / 100) ; 108 : modèle du DLSS (r.NGX.DLSS.Preset).
    UnrealSharpness = 107, UnrealDlssModel = 108,
    // 109 et 110 : décor du GLB du circuit sous Godot, finesse (% du détail, biais de niveau de détail) et distance des petits objets (m, 0 = illimitée).
    GodotSceneryDetail = 109, GodotSceneryDistance = 110,
    // 111 à 116 : planning et ombres de la campagne perf-affichage (plan 128). Cadence des rétroviseurs (1 à chaque image, 2 une sur 2,
    // 3 une sur 3), contenu et ombres des rétroviseurs, ombres des objets fixes, cascades et distance des ombres du soleil.
    // 117 à 120 réservés au plan 132, 121 au plan 133.
    MirrorCadence = 111, MirrorContent = 112, MirrorShadows = 113, StaticShadows = 114, SunShadowCascades = 115, SunShadowDistance = 116,
    // 122 : niveau unique du décor de bord de piste (0 Minimal, 1 Réduit, 2 Complet ; Complet par défaut). L'hôte en déduit les réglages fins
    // (végétation, herbe, finesse et distance du décor Godot, cailloux et distance des petits objets de bord de piste) quand ils n'ont pas de
    // choix propre : les clients lisent ces réglages fins par EffectiveRenderSetting, jamais le niveau. 123 : distance des petits objets de
    // bord de piste (m ; Unreal : fin d'affichage du pied de mur, Auto 60 ; Godot : distances de détail du bord de piste rapportées à 90 m).
    // 39 et 123 s'appelaient UnrealTracksideScatter et UnrealTracksideDistance avant de servir aux deux moteurs (anciens noms relus par HostSettings).
    // 124 : ombres des objets de bord de piste (0 coupées, 1 proches seulement, 2 toutes ; Auto = toutes). Godot : seul le palier de détail
    // proche porte une ombre en 1 ; Unreal : pas d'ombre par distance sur un composant, 1 vaut 2.
    // 125 : limite d'affichage (m) des objets de bord de piste hors pied de mur (pneus, rails, colonnes des piles), 0 sans limite ;
    // Auto : 400, sans limite en Ultra.
    SceneryLevel = 122, TracksideDistance = 123, TracksideShadows = 124, TracksideFarLimit = 125,
}

/// <summary>Valeurs communes des réglages graphiques fins.</summary>
public static class HostRenderSettingValues
{
    /// <summary>Le préréglage de qualité décide.</summary>
    public const int Auto = -1;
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
    /// <summary>Valeur choisie pour un réglage fin, ou <see cref="HostRenderSettingValues.Auto"/>.</summary>
    [NativeExport("rg_host_render_setting")]
    int RenderSetting(HostRenderSetting setting);
    /// <summary>
    /// Valeur à appliquer, décidée par l'hôte : le choix enregistré, sinon le préréglage de la qualité pour ce moteur ;
    /// <see cref="HostRenderSettingValues.Auto"/> si l'hôte ne décide pas ce réglage ou s'il est propre à l'autre moteur. Sous Godot,
    /// <see cref="HostRenderSetting.SunShadowDistance"/> rend la valeur finale (<see cref="HostRenderSetting.GodotShadowDistance"/> choisi prime).
    /// </summary>
    [NativeExport("rg_host_render_setting_effective")]
    int EffectiveRenderSetting(HostRenderSetting setting);
}
