using Godot;

namespace RacingGame.Client;

internal enum RenderQuality { Bas = 0, Moyen = 1, Haut = 2, Ultra = 3 }

/// <summary>Une valeur par ligne booléenne de la table de contrat-qualite.md (plan 37).</summary>
internal enum RenderFeature
{
    AlphaHash, AutoExposure, VolumetricClouds, CloudShadows, Sdfgi, VolumetricFog, MotionBlur, HeatHaze,
    Scatter, RoadProbes, SurfaceFamilies, FoliageWind, FarShadows, ColorGrade, FilmFinish
}

/// <summary>Préréglage de qualité graphique : `--quality` (prioritaire), sinon user://render_quality.cfg, sinon Haut. Client seul.</summary>
internal static class RenderQualitySettings
{
    private const string FilePath = "user://render_quality.cfg";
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
        ConfigFile file = new();
        if (file.Load(FilePath) == Error.Ok && TryParse(file.GetValue("render", "quality", "").AsString(), out RenderQuality saved)) return saved;
        return RenderQuality.Haut;
    }

    internal static void Save(RenderQuality quality)
    {
        ConfigFile file = new();
        file.SetValue("render", "quality", quality.ToString());
        file.Save(FilePath);
    }

    /// <summary>Lignes booléennes de la table déjà remplies (prompt 03) ; les autres restent à faux jusqu'à leur prompt.</summary>
    internal static bool Has(RenderFeature feature) => feature switch
    {
        RenderFeature.AlphaHash or RenderFeature.AutoExposure => Current != RenderQuality.Bas,
        _ => false
    };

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

        Godot.Environment env = look.Environment;
        env.SsaoEnabled = true;
        env.SsilEnabled = q >= RenderQuality.Haut;
        env.SsrEnabled = !bas;
        env.SsrMaxSteps = q switch { RenderQuality.Moyen => 32, RenderQuality.Ultra => 128, _ => 64 };
    }
}
