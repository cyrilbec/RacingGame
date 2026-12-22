using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

internal enum RenderQuality { Bas = 0, Moyen = 1, Haut = 2, Ultra = 3 }

/// <summary>Effets graphiques activables (masque IHostRenderSettings.RenderEffects, `--fx-off`).</summary>
internal enum RenderFeature
{
    AlphaHash, AutoExposure, VolumetricClouds, CloudShadows, Sdfgi, VolumetricFog, MotionBlur, HeatHaze,
    Scatter, RoadProbes, SurfaceFamilies, FarShadows, ColorGrade, FilmFinish,
    Ssao, Ssil, Ssr, WindTrees, WindBranches, WindGrass, WindImpostors, WindWake, Seasons
}

/// <summary>Préréglage de qualité graphique : `--quality` (prioritaire), sinon render-settings.json (publié par l'hôte), sinon Haut. Client seul.</summary>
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
        return (RenderQuality)(int)ClientHost.Services.Render.RenderQuality;
    }

    private static int? _mask;

    /// <summary>Masque des effets actifs : ceux publiés par l'hôte, moins les effets coupés par `--fx-off nom1,nom2`.</summary>
    private static int Mask => _mask ??= LoadMask();

    private static int LoadMask()
    {
        int mask = ClientHost.Services.Render.RenderEffects;
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] != "--fx-off") continue;
            foreach (string name in args[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (Enum.TryParse(name, true, out HostRenderEffect e) && Enum.IsDefined(e)) mask &= ~(1 << (int)e);
        }
        return mask;
    }

    private static bool On(HostRenderEffect e) => (Mask & (1 << (int)e)) != 0;

    /// <summary>Effet actif : son bit l'est, quel que soit le préréglage (qui ne règle que l'intensité).</summary>
    internal static bool Has(RenderFeature feature) => feature switch
    {
        RenderFeature.AlphaHash => On(HostRenderEffect.AlphaHash),
        RenderFeature.AutoExposure => On(HostRenderEffect.AutoExposure),
        RenderFeature.VolumetricClouds => On(HostRenderEffect.VolumetricClouds),
        RenderFeature.CloudShadows => On(HostRenderEffect.CloudShadows),
        RenderFeature.Sdfgi => On(HostRenderEffect.Sdfgi),
        RenderFeature.VolumetricFog => On(HostRenderEffect.VolumetricFog),
        RenderFeature.MotionBlur => On(HostRenderEffect.MotionBlur),
        RenderFeature.HeatHaze => On(HostRenderEffect.HeatHaze),
        RenderFeature.Scatter => On(HostRenderEffect.Scatter),
        RenderFeature.RoadProbes => On(HostRenderEffect.RoadProbes),
        RenderFeature.SurfaceFamilies => On(HostRenderEffect.SurfaceFamilies),
        RenderFeature.FarShadows => On(HostRenderEffect.FarShadows),
        RenderFeature.ColorGrade => On(HostRenderEffect.ColorGrade),
        RenderFeature.FilmFinish => On(HostRenderEffect.FilmFinish),
        RenderFeature.Ssao => On(HostRenderEffect.Ssao),
        RenderFeature.Ssil => On(HostRenderEffect.Ssil),
        RenderFeature.Ssr => On(HostRenderEffect.Ssr),
        RenderFeature.WindTrees => On(HostRenderEffect.WindTrees),
        RenderFeature.WindBranches => On(HostRenderEffect.WindBranches),
        RenderFeature.WindGrass => On(HostRenderEffect.WindGrass),
        RenderFeature.WindImpostors => On(HostRenderEffect.WindImpostors),
        RenderFeature.WindWake => On(HostRenderEffect.WindWake),
        RenderFeature.Seasons => On(HostRenderEffect.Seasons),
        _ => false
    };

    /// <summary>Pas de marche des nuages : 0 si l'effet est coupé, plancher Bas/Moyen sinon.</summary>
    internal static int CloudSteps => !Has(RenderFeature.VolumetricClouds) ? 0 : Current switch { RenderQuality.Bas => 16, RenderQuality.Moyen => 20, RenderQuality.Haut => 24, _ => 64 };

    /// <summary>Échantillons du flou de mouvement : 0 si coupé.</summary>
    internal static int MotionBlurSamples => !Has(RenderFeature.MotionBlur) ? 0 : Current switch { RenderQuality.Bas => 8, RenderQuality.Moyen => 10, RenderQuality.Haut => 12, _ => 16 };

    /// <summary>Rayon (m) des billes et débris instanciés : 0 si coupé.</summary>
    internal static float ScatterRadius => !Has(RenderFeature.Scatter) ? 0f : Current switch { RenderQuality.Bas => 10f, RenderQuality.Moyen => 15f, RenderQuality.Haut => 30f, _ => 45f };

    /// <summary>Écart (m) entre sondes de reflet de piste : 0 si coupé.</summary>
    internal static float ReflectionProbeSpacing => !Has(RenderFeature.RoadProbes) ? 0f : Current switch { RenderQuality.Bas => 150f, RenderQuality.Moyen => 120f, RenderQuality.Haut => 100f, _ => 60f };

    /// <summary>Pas de marche de l'ombre lointaine vers le soleil : 0 si coupé.</summary>
    internal static int FarShadowSteps => !Has(RenderFeature.FarShadows) ? 0 : Current switch { RenderQuality.Bas => 16, RenderQuality.Moyen => 20, RenderQuality.Haut => 24, _ => 48 };

    /// <summary>Pas de marche vers le soleil dans les nuages : 0 si les nuages sont coupés.</summary>
    internal static int CloudLightSteps => !Has(RenderFeature.VolumetricClouds) ? 0 : Current switch { RenderQuality.Bas => 3, RenderQuality.Moyen => 4, RenderQuality.Haut => 4, _ => 8 };

    /// <summary>
    /// Distances (m) de changement de niveau des arbres 3D : LOD0, LOD1, LOD2, imposteur. L'imposteur n'a pas de limite :
    /// un arbre caché au loin apparaîtrait en fondu tramé à l'horizon, ce qui scintille en roulant.
    /// </summary>
    internal static float[] VegetationLodDistances => ScaleFinite(Current switch
    {
        RenderQuality.Bas => [0f, 60f, 150f, float.PositiveInfinity],
        RenderQuality.Moyen => [25f, 90f, 200f, float.PositiveInfinity],
        RenderQuality.Ultra => [60f, 160f, 350f, float.PositiveInfinity],
        _ => [40f, 110f, 250f, float.PositiveInfinity]
    }, RenderSettingsApply.Percent(HostRenderSetting.VegetationDistance) / 100f);

    private static float[] ScaleFinite(float[] distances, float factor)
    {
        for (int i = 0; i < distances.Length; i++)
            if (float.IsFinite(distances[i])) distances[i] *= factor;
        return distances;
    }

    /// <summary>Dernier niveau (0 à 2) des arbres 3D qui projette une ombre.</summary>
    internal static int VegetationShadowLod => Current == RenderQuality.Ultra ? 2 : 1;

    /// <summary>Portée (m) du cube de reflet de la carrosserie.</summary>
    internal static float BodyProbeDistance => RenderSettingsApply.Effective(HostRenderSetting.GodotBodyReflectionDistance, [150, 150, 150, 200]);

    /// <summary>Seuil (pixels) de simplification des maillages dessinés dans le cube de reflet de la carrosserie.</summary>
    internal static float BodyProbeLodThreshold => RenderSettingsApply.Effective(HostRenderSetting.GodotBodyReflectionDetail, [4, 4, 4, 2]);

    /// <summary>Côté (m) des secteurs qui groupent les arbres : 0 = un seul groupe par essence pour tout le circuit.</summary>
    internal static float VegetationSectorMeters => RenderSettingsApply.Effective(HostRenderSetting.GodotVegetationSector, [256, 256, 256, 256]);

    /// <summary>Finesse du décor du GLB du circuit : biais de niveau de détail (1 = défaut de Godot ; plus bas, simplifié plus tôt).</summary>
    internal static float SceneryLodBias => RenderSettingsApply.Effective(HostRenderSetting.GodotSceneryDetail, [100, 100, 100, 100]) / 100f;

    /// <summary>Distance (m) au-delà de laquelle les petits objets du décor ne sont plus dessinés ; 0 = illimitée.</summary>
    internal static float SceneryDistance => RenderSettingsApply.Effective(HostRenderSetting.GodotSceneryDistance, [0, 0, 0, 0]);

    /// <summary>
    /// Bord de piste (<see cref="Track.TracksideField"/>) : facteur des distances de niveau de détail, 1 en Auto, sinon distance choisie
    /// (<see cref="HostRenderSetting.TracksideDistance"/>) rapportée à <see cref="SceneConstants.TracksideFarLodMeters"/>.
    /// </summary>
    internal static float TracksideDistanceScale =>
        RenderSettingsApply.Effective(HostRenderSetting.TracksideDistance, [0, 0, 0, 0]) is var meters && meters > 0 ? meters / SceneConstants.TracksideFarLodMeters : 1f;

    /// <summary>Limite d'affichage (m) du bord de piste hors pied de mur (<see cref="HostRenderSetting.TracksideFarLimit"/>, décidée par l'hôte) ; 0 sans limite.</summary>
    internal static float TracksideFarLimit => Math.Max(0, RenderSettingsApply.Published(HostRenderSetting.TracksideFarLimit));

    /// <summary>Ombres du bord de piste (<see cref="HostRenderSetting.TracksideShadows"/>) : 0 coupées, 1 palier de détail proche seulement, 2 toutes (Auto).</summary>
    internal static int TracksideShadows => Math.Clamp(RenderSettingsApply.Effective(HostRenderSetting.TracksideShadows, [2, 2, 2, 2]), 0, 2);

    /// <summary>Part (0 à 1) des petits objets de pied de mur (wf_*) gardés (<see cref="HostRenderSetting.TracksideScatter"/>) ; 150 % : tous, comme 100 %.</summary>
    internal static float TracksideScatterFraction =>
        Math.Clamp(RenderSettingsApply.Effective(HostRenderSetting.TracksideScatter, [100, 100, 100, 100]) / 100f, 0f, 1f);

    /// <summary>Masquage des objets cachés derrière le décor (occulteurs de <see cref="Track.StageOccluders"/>).</summary>
    internal static bool OcclusionCulling => RenderSettingsApply.Effective(HostRenderSetting.GodotOcclusionCulling, [1, 1, 1, 1]) == 1;

    /// <summary>Règle le viewport, l'environnement et le soleil. Haut = valeurs de project.godot et de WorldEnvironmentBuilder.</summary>
    internal static void Apply(Viewport viewport, WeatherLook look)
    {
        RenderQuality q = Current;
        bool bas = q == RenderQuality.Bas;
        // Bas : FXAA, pas de MSAA (la cible MSAA refuse les images de stockage des effets du compositeur, PostChain).
        viewport.Msaa3D = Viewport.Msaa.Disabled;
        viewport.ScreenSpaceAA = bas ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;

        RenderingServer.DirectionalShadowAtlasSetSize(q == RenderQuality.Ultra ? 8192 : 4096, false); // défaut de GodotShadowAtlasSize (copié par RenderSettingTable)

        global::Godot.Environment env = look.Environment;
        env.SsaoEnabled = Has(RenderFeature.Ssao);
        env.SsilEnabled = Has(RenderFeature.Ssil);
        env.SsrEnabled = Has(RenderFeature.Ssr);
        env.SsrMaxSteps = q switch { RenderQuality.Moyen => 32, RenderQuality.Ultra => 128, _ => 64 };
        WorldEnvironmentBuilder.ApplySky(env);
        StageLook.Apply(env);
        RenderSettingsApply.Apply(viewport, look);
    }
}
