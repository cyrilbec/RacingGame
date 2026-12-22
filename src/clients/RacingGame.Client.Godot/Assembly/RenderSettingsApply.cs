using System.Text;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>Réglages graphiques fins (plan 82) : valeurs lues une fois par `ClientHost.Services.Render.RenderSetting`, `Auto` = préréglage inchangé.</summary>
internal static class RenderSettingsApply
{
    private static readonly int[] Cache = Enumerable.Repeat(int.MinValue, (int)Enum.GetValues<HostRenderSetting>().Max() + 1).ToArray();

    /// <summary>Valeur du réglage, ou `HostRenderSettingValues.Auto`.</summary>
    internal static int Value(HostRenderSetting setting)
    {
        int index = (int)setting;
        if ((uint)index >= Cache.Length) return HostRenderSettingValues.Auto;
        if (Cache[index] == int.MinValue)
        {
            int v = ClientHost.Services.Render.RenderSetting(setting);
            Cache[index] = v < 0 ? HostRenderSettingValues.Auto : v;
        }
        return Cache[index];
    }

    private static readonly Dictionary<HostRenderSetting, int> DecidedCache = [];

    /// <summary>Valeur décidée par l'hôte (choix du joueur ou préréglage), lue une fois ; repli neutre si l'hôte ne décide pas.</summary>
    internal static int Decided(HostRenderSetting setting)
    {
        if (DecidedCache.TryGetValue(setting, out int cached)) return cached;
        int v = ClientHost.Services.Render.EffectiveRenderSetting(setting);
        if (v < 0) v = setting switch
        {
            HostRenderSetting.ResolutionScale => 100,
            HostRenderSetting.GodotUpscaler => 2,
            HostRenderSetting.SunShadowCascades => 4,
            HostRenderSetting.SunShadowDistance => 325,
            HostRenderSetting.GodotMirrorResolution => 100,
            _ => 0,
        };
        DecidedCache[setting] = v;
        return v;
    }

    private static readonly Dictionary<HostRenderSetting, int> PublishedCache = [];

    /// <summary>Valeur publiée par l'hôte (choix fin, sinon valeur du niveau du décor), lue une fois ; `Auto` si l'hôte ne décide pas (préréglage du client).</summary>
    internal static int Published(HostRenderSetting setting)
    {
        if (PublishedCache.TryGetValue(setting, out int cached)) return cached;
        int v = ClientHost.Services.Render.EffectiveRenderSetting(setting);
        if (v < 0) v = HostRenderSettingValues.Auto;
        PublishedCache[setting] = v;
        return v;
    }

    /// <summary>Applique les valeurs décidées : échelle (pour cent), mode (0 bilinéaire, 1 FSR 1, 2 FSR 2), plafond, cascades (1, 2, 4) et distance des ombres du soleil.</summary>
    internal static void ApplyDecided(Viewport viewport, DirectionalLight3D sun, int scale, int upscaler, int maxFps, int cascades, int distance, bool applyFrameLimit)
    {
        viewport.Scaling3DScale = scale / 100f;
        viewport.Scaling3DMode = Pick(upscaler, [
            Viewport.Scaling3DModeEnum.Bilinear, Viewport.Scaling3DModeEnum.Fsr, Viewport.Scaling3DModeEnum.Fsr2]);
        if (applyFrameLimit) Engine.MaxFps = maxFps;
        sun.DirectionalShadowMode = cascades switch
        {
            1 => DirectionalLight3D.ShadowMode.Orthogonal,
            2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
            _ => DirectionalLight3D.ShadowMode.Parallel4Splits,
        };
        sun.DirectionalShadowMaxDistance = distance;
    }

    /// <summary>Valeur en pour cent : `v`, ou 100 si `Auto`.</summary>
    internal static int Percent(HostRenderSetting setting)
    {
        int v = setting is HostRenderSetting.VegetationDistance or HostRenderSetting.GrassDensity ? Published(setting) : Value(setting);
        return v == HostRenderSettingValues.Auto ? 100 : v;
    }

    /// <summary>Résolution du champ de hauteur d'atterrissage des grains : null = aucun (collision coupée), préréglage = 512.</summary>
    internal static GpuParticlesCollisionHeightField3D.ResolutionEnum? LandingResolution => Value(HostRenderSetting.ParticleCollision) switch
    {
        0 => null,
        1 => GpuParticlesCollisionHeightField3D.ResolutionEnum.Resolution256,
        _ => GpuParticlesCollisionHeightField3D.ResolutionEnum.Resolution512
    };

    /// <summary>Fondu de proximité des matériaux de particules : actif sauf si le réglage le coupe (`Auto` = actif).</summary>
    internal static bool SoftFade => Value(HostRenderSetting.ParticleSoftFade) != 0;

    /// <summary>Overlay « Performances graphiques » : affiché seulement si le réglage vaut `1` (`Auto` et `0` = masqué).</summary>
    internal static bool PerfOverlay => Value(HostRenderSetting.PerfOverlay) == 1;

    private static T Pick<T>(int v, T[] table) => table[Math.Clamp(v, 0, table.Length - 1)];

    /// <summary>Valeur du réglage, ou celle du préréglage courant (`byQuality` : Bas, Moyen, Haut, Ultra) si `Auto`.</summary>
    internal static int Effective(HostRenderSetting setting, int[] byQuality)
    {
        int v = setting is HostRenderSetting.GodotSceneryDetail or HostRenderSetting.GodotSceneryDistance or HostRenderSetting.TracksideScatter
            or HostRenderSetting.TracksideDistance or HostRenderSetting.TracksideShadows or HostRenderSetting.TracksideFarLimit
            ? Published(setting) : Value(setting);
        return v == HostRenderSettingValues.Auto ? byQuality[Math.Clamp((int)RenderQualitySettings.Current, 0, byQuality.Length - 1)] : v;
    }

    internal static readonly int[] DepthOfFieldPreset = [0, 1, 2, 2];
    private static readonly FogQuality Fog = new();


    private static readonly LookGrade Grade = new();

    internal static global::Godot.Environment CreateMirrorEnvironment(global::Godot.Environment source)
    {
        var env = (global::Godot.Environment)source.Duplicate();
        env.SsaoEnabled = MirrorEffect(HostRenderSetting.GodotMirrorSsao, source.SsaoEnabled);
        env.SsilEnabled = MirrorEffect(HostRenderSetting.GodotMirrorSsil, source.SsilEnabled);
        env.SsrEnabled = MirrorEffect(HostRenderSetting.GodotMirrorSsr, source.SsrEnabled);
        env.SdfgiEnabled = MirrorEffect(HostRenderSetting.GodotMirrorSdfgi, source.SdfgiEnabled);
        env.GlowEnabled = MirrorEffect(HostRenderSetting.GodotMirrorGlow, source.GlowEnabled);
        env.VolumetricFogEnabled = MirrorEffect(HostRenderSetting.GodotMirrorVolumetricFog, source.VolumetricFogEnabled);
        return env;
    }

    private static bool MirrorEffect(HostRenderSetting setting, bool mainView) => Value(setting) switch
    {
        1 => true,
        2 => mainView,
        _ => false,
    };

    internal static void Apply(Viewport viewport, WeatherLook look)
    {
        global::Godot.Environment env = look.Environment;
        StringBuilder log = new("RG_RENDER_SETTINGS");
        foreach (HostRenderSetting setting in Enum.GetValues<HostRenderSetting>())
        {
            int v = Value(setting);
            bool auto = v == HostRenderSettingValues.Auto;
            switch (setting)
            {
                case HostRenderSetting.ResolutionScale:
                    ApplyDecided(viewport, look.Sun, Decided(HostRenderSetting.ResolutionScale), Decided(HostRenderSetting.GodotUpscaler),
                        Decided(HostRenderSetting.FrameRateLimit), Decided(HostRenderSetting.SunShadowCascades), Decided(HostRenderSetting.SunShadowDistance),
                        DisplayServer.GetName() != "headless");
                    break;
                case HostRenderSetting.ShadowQuality:
                    if (auto) break; // taille de l'atlas : GodotShadowAtlasSize
                    RenderingServer.DirectionalSoftShadowFilterSetQuality(Pick(v, [
                        RenderingServer.ShadowQuality.SoftVeryLow, RenderingServer.ShadowQuality.SoftLow,
                        RenderingServer.ShadowQuality.SoftMedium, RenderingServer.ShadowQuality.SoftHigh]));
                    break;
                case HostRenderSetting.GlobalIllumination:
                    if (auto) break;
                    env.SdfgiEnabled = v > 0 && RenderQualitySettings.Has(RenderFeature.Sdfgi);
                    if (v > 0) env.SdfgiCascades = Pick(v, [4, 4, 6, 8]);
                    break;
                case HostRenderSetting.ReflectionQuality:
                    if (!auto) env.SsrMaxSteps = Pick(v, [16, 32, 64, 128]);
                    break;
                case HostRenderSetting.VegetationDistance:
                case HostRenderSetting.GrassDensity:
                    break; // lus là où la valeur sert (Percent)
                case HostRenderSetting.GrassVariation: break; // lu à la création des brins (Look.GrassVariation)
                case HostRenderSetting.PerfOverlay: break; // lu par PerfOverlay à la création (RacingGameRoot)
                case HostRenderSetting.WallFoot: break; // lu à la pose des rubans (RoadRibbons, types 6 et 7)
                case HostRenderSetting.GodotMirrorRefresh:
                case HostRenderSetting.GodotMirrorResolution:
                case HostRenderSetting.GodotMirrorDistance:
                case HostRenderSetting.GodotMirrorSsao:
                case HostRenderSetting.GodotMirrorSsil:
                case HostRenderSetting.GodotMirrorSsr:
                case HostRenderSetting.GodotMirrorSdfgi:
                case HostRenderSetting.GodotMirrorGlow:
                case HostRenderSetting.GodotMirrorVolumetricFog:
                    break; // lus à la création des rétroviseurs et de leur environnement
                case HostRenderSetting.GodotBodyReflectionDistance:
                case HostRenderSetting.GodotBodyReflectionDetail:
                    break; // lus par la sonde de carrosserie (RenderQualitySettings.BodyProbe*)
                case HostRenderSetting.GodotVegetationSector:
                    break; // lu à la pose des arbres (VegetationField)
                case HostRenderSetting.GodotSceneryDetail:
                case HostRenderSetting.GodotSceneryDistance:
                    break; // lus au chargement du circuit (StageMaterials.ApplyScenery)
                case HostRenderSetting.TracksideScatter:
                case HostRenderSetting.TracksideDistance:
                case HostRenderSetting.TracksideShadows:
                case HostRenderSetting.TracksideFarLimit:
                    break; // lus à la pose du bord de piste (TracksideField.Build)
                case HostRenderSetting.MirrorContent:
                    break; // lu par VehicleMirrors (masque de visée des caméras)
                case HostRenderSetting.MirrorShadows:
                    break; // sans effet sous Godot : pas de coupure d'ombre par vue (plan 130, prompt 05)
                case HostRenderSetting.StaticShadows:
                    break; // lu par le chargement du décor (plan 130 ou 131)
                case HostRenderSetting.SunShadowCascades:
                case HostRenderSetting.SunShadowDistance:
                    break; // appliqués par ApplyDecided
                case HostRenderSetting.GodotOcclusionCulling:
                    viewport.UseOcclusionCulling = RenderQualitySettings.OcclusionCulling;
                    break;
                case HostRenderSetting.ParticleCollision:
                case HostRenderSetting.ParticleSoftFade:
                    break; // lus à la création des émetteurs (LandingResolution, SoftFade)
                case HostRenderSetting.FrameRateLimit:
                    break; // appliqué par ApplyDecided
                case HostRenderSetting.VerticalSync:
                    if (!auto) DisplayServer.WindowSetVsyncMode(v == 1 ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
                    break;
                case HostRenderSetting.GodotShadowAtlasSize:
                    if (!auto) RenderingServer.DirectionalShadowAtlasSetSize(v, false); // après StageLook : le choix du joueur prime
                    break;
                case HostRenderSetting.GodotShadowDistance:
                case HostRenderSetting.GodotUpscaler:
                    break; // décidés par l'hôte, appliqués par ApplyDecided
                case HostRenderSetting.GodotAntiAliasing:
                    if (auto) break;
                    viewport.Msaa3D = Viewport.Msaa.Disabled;
                    viewport.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
                    viewport.UseTaa = false;
                    switch (v)
                    {
                        case 1: viewport.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Fxaa; break;
                        case 2: viewport.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa; break;
                        case 3: viewport.Msaa3D = Viewport.Msaa.Msaa2X; break;
                        case 4: viewport.Msaa3D = Viewport.Msaa.Msaa4X; break;
                        case 5: viewport.UseTaa = true; break;
                    }
                    break;
                case HostRenderSetting.LensEffects:
                    LensEffects.Apply(viewport, Effective(setting, [0, 1, 1, 2]));
                    break;
                case HostRenderSetting.DepthOfField:
                    break; // lue à chaque image par DepthOfFieldView (DepthOfFieldPreset)
                case HostRenderSetting.VolumetricFogQuality:
                    Fog.ApplyQuality(Effective(setting, [0, 1, 2, 3]));
                    break;
                case HostRenderSetting.LightShafts:
                    Fog.ApplyShafts(env, look.Sun, Effective(setting, [0, 1, 1, 1]), env.VolumetricFogEnabled);
                    break;
                case HostRenderSetting.SkyRealtime:
                    break; // lu à chaque pas du ciel par SkyDriver (Auto = actif)
                case HostRenderSetting.ExhaustHaze:
                    break; // lu à la création du véhicule (ExhaustHaze.Set)
                case HostRenderSetting.ColorLut:
                    Grade.Apply(env, !RenderQualitySettings.Has(RenderFeature.ColorGrade) ? 0 : auto ? 1 : v); // Auto = Diffusion (préréglages : 1 partout)
                    break;
                case HostRenderSetting.GodotDlss:
                case HostRenderSetting.GodotReflex:
                case HostRenderSetting.GodotFrameGeneration:
                    break; // appliqués ensemble après la boucle (NvidiaUpscaling)
                default:
                    continue; // Unreal* ou appliqué par l'hôte
            }
            log.Append(' ').Append(setting).Append('=').Append(auto ? "auto" : v.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        NvidiaUpscaling.Apply();
        GD.Print(log.ToString());
    }
}
