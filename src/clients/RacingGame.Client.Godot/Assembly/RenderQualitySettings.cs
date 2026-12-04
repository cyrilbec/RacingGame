using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

internal enum RenderQuality { Bas = 0, Moyen = 1, Haut = 2, Ultra = 3 }

/// <summary>Une valeur par ligne booléenne de la table de contrat-qualite.md (plan 37).</summary>
internal enum RenderFeature
{
    AlphaHash, AutoExposure, VolumetricClouds, CloudShadows, Sdfgi, VolumetricFog, MotionBlur, HeatHaze,
    Scatter, RoadProbes, SurfaceFamilies, FoliageWind, FarShadows, ColorGrade, FilmFinish
}

/// <summary>Préréglage de qualité graphique : `--quality` (prioritaire), sinon render-settings.json (HostSettings.RenderQuality), sinon Haut. Client seul.</summary>
internal static class RenderQualitySettings
{
    private static RenderQuality? _current;

    internal static IReadOnlyList<RenderQuality> All { get; } = [RenderQuality.Bas, RenderQuality.Moyen, RenderQuality.Haut, RenderQuality.Ultra];

    internal static RenderQuality Current
    {
        get => _current ??= Load();
        set => _current = value;
    }

    internal static bool TryParse(string? name, out RenderQuality quality) => Enum.TryParse(name, true, out quality) && Enum.IsDefined(quality);

    private static RenderQuality Load()
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "--quality" && TryParse(args[i + 1], out RenderQuality fromArgs)) return fromArgs;
        return (RenderQuality)(int)LegacySettingsImporter.Settings.RenderQuality;
    }

    internal static void Save(RenderQuality quality) => LegacySettingsImporter.Settings.SetRenderQuality((HostRenderQuality)(int)quality);

    /// <summary>Lignes booléennes de la table déjà remplies (prompt 03) ; les autres restent à faux jusqu'à leur prompt.</summary>
    internal static bool Has(RenderFeature feature) => feature switch
    {
        RenderFeature.AlphaHash or RenderFeature.AutoExposure => Current != RenderQuality.Bas,
        RenderFeature.VolumetricClouds => Current >= RenderQuality.Haut,
        RenderFeature.CloudShadows => Current >= RenderQuality.Moyen,
        RenderFeature.Sdfgi => Current >= RenderQuality.Ultra,
        RenderFeature.VolumetricFog => Current >= RenderQuality.Haut,
        RenderFeature.MotionBlur => Current >= RenderQuality.Haut,
        RenderFeature.HeatHaze => Current >= RenderQuality.Haut,
        RenderFeature.Scatter => Current >= RenderQuality.Moyen,
        RenderFeature.RoadProbes => Current >= RenderQuality.Haut,
        RenderFeature.SurfaceFamilies => Current == RenderQuality.Ultra,
        RenderFeature.FoliageWind => Current == RenderQuality.Ultra,
        RenderFeature.FarShadows => Current >= RenderQuality.Haut,
        RenderFeature.ColorGrade => true,
        RenderFeature.FilmFinish => Current >= RenderQuality.Haut,
        _ => false
    };

    /// <summary>Pas de marche des nuages (ligne « Ciel » de la table) : 0 sans nuages volumétriques.</summary>
    internal static int CloudSteps => Current switch { RenderQuality.Haut => 24, RenderQuality.Ultra => 64, _ => 0 };

    /// <summary>Échantillons du flou de mouvement (ligne « Flou de mouvement » de la table) : 0 sans flou.</summary>
    internal static int MotionBlurSamples => Current switch { RenderQuality.Haut => 12, RenderQuality.Ultra => 16, _ => 0 };

    /// <summary>Rayon (m) des billes et débris instanciés (ligne « Billes et débris » de la table) : 0 sans grains.</summary>
    internal static float ScatterRadius => Current switch { RenderQuality.Moyen => 15f, RenderQuality.Haut => 30f, RenderQuality.Ultra => 45f, _ => 0f };

    /// <summary>Écart (m) entre sondes de reflet de piste (ligne « Sondes de reflet » de la table) : 0 sans sondes.</summary>
    internal static float ReflectionProbeSpacing => Current switch { RenderQuality.Haut => 100f, RenderQuality.Ultra => 60f, _ => 0f };

    /// <summary>Pas de marche de l'ombre lointaine vers le soleil (ligne « Ombres lointaines » de la table) : 0 sans ombre lointaine.</summary>
    internal static int FarShadowSteps => Current switch { RenderQuality.Haut => 24, RenderQuality.Ultra => 48, _ => 0 };

    /// <summary>Pas de marche vers le soleil dans les nuages.</summary>
    internal static int CloudLightSteps => Current switch { RenderQuality.Haut => 4, RenderQuality.Ultra => 8, _ => 0 };

    /// <summary>
    /// Distances (m) de changement de niveau des arbres 3D : LOD0, LOD1, LOD2, imposteur. L'imposteur n'a pas de limite :
    /// un arbre caché au loin apparaîtrait en fondu tramé à l'horizon, ce qui scintille en roulant.
    /// </summary>
    internal static float[] VegetationLodDistances => Current switch
    {
        RenderQuality.Bas => [0f, 60f, 150f, float.PositiveInfinity],
        RenderQuality.Moyen => [25f, 90f, 200f, float.PositiveInfinity],
        RenderQuality.Ultra => [60f, 160f, 350f, float.PositiveInfinity],
        _ => [40f, 110f, 250f, float.PositiveInfinity]
    };

    /// <summary>Dernier niveau (0 à 2) des arbres 3D qui projette une ombre.</summary>
    internal static int VegetationShadowLod => Current == RenderQuality.Bas ? 1 : 2;

    /// <summary>Règle le viewport, l'environnement et le soleil. Haut = valeurs du plan 36 (project.godot et WorldEnvironmentBuilder).</summary>
    internal static void Apply(Viewport viewport, WeatherLook look)
    {
        RenderQuality q = Current;
        bool bas = q == RenderQuality.Bas;
        viewport.Scaling3DMode = bas ? Viewport.Scaling3DModeEnum.Bilinear : Viewport.Scaling3DModeEnum.Fsr2;
        viewport.Scaling3DScale = 1f;
        viewport.Msaa3D = bas ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;

        RenderingServer.DirectionalShadowAtlasSetSize(bas ? 4096 : 8192, false);
        look.Sun.DirectionalShadowMaxDistance = q switch { RenderQuality.Bas => 200f, RenderQuality.Ultra => 500f, _ => 325f };

        global::Godot.Environment env = look.Environment;
        env.SsaoEnabled = true;
        env.SsilEnabled = q >= RenderQuality.Haut;
        env.SsrEnabled = !bas;
        env.SsrMaxSteps = q switch { RenderQuality.Moyen => 32, RenderQuality.Ultra => 128, _ => 64 };
        WorldEnvironmentBuilder.ApplySky(env);
    }
}
