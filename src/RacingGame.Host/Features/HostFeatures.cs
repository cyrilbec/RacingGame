using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Sky;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host.Features;

/// <summary>Modules de présentation de l'hôte, dans l'ordre d'exécution du <c>Tick</c> (pneus et adversaires avant la surface et les effets, météo avant la surface et les adversaires).</summary>
internal static class HostFeatures
{
    private const string ToComplete = "à compléter";

    private static FeatureRegistry Provisional => new(ToComplete, ToComplete, ToComplete, ToComplete);

    internal static readonly HostFeatureEntry[] All =
    [
        new("tyres", CreateTyres, [nameof(FrameView.Tyres)], Provisional),
        new("opponents", CreateOpponents, [nameof(FrameView.Opponents), nameof(FrameView.OpponentCount), nameof(FrameView.OpponentExtras)], Provisional),
        new("spray", CreateSpray, [nameof(FrameView.SprayCars), nameof(FrameView.SprayPuffs), nameof(FrameView.SprayPuffCount), nameof(FrameView.WindscreenSprayKgPerM2PerS)], Provisional),
        new("weather", CreateWeather, [nameof(FrameView.Weather)], Provisional),
        new("surface", _ => new SurfacePublisher(), [nameof(FrameView.Surface)], Provisional),
        new("hud", CreateHud, [nameof(FrameView.Hud)], Provisional),
        new("dashboard", CreateDashboard, [nameof(FrameView.DashScreen)], Provisional),
        new("weather-fx", _ => new WeatherFxPublisher(), [nameof(FrameView.WeatherFx)], Provisional),
        new("effects", CreateEffects, [nameof(FrameView.Effects)], Provisional),
        new("sky", CreateSky, [nameof(FrameView.Sky)], Provisional),
        new("seasons", CreateSeasons, [nameof(FrameView.Season)], Provisional),
        new("lamps", CreateLamps, [nameof(FrameView.Lamps)], Provisional),
    ];

    /// <summary>Crée les modules dans l'ordre de <see cref="All"/> ; une fabrique qui rend null laisse la fonctionnalité éteinte.</summary>
    internal static IHostFeature[] Build(HostFeatureContext context)
    {
        foreach (HostFeatureEntry entry in All)
            if (entry.Create(context) is { } feature) context.Add(feature);
        return context.Created();
    }

    private static IHostFeature? CreateTyres(HostFeatureContext context) =>
        context.Info.Vehicle.Visual.TireDeformation is { } tire
            ? new TyresPublisher(new TireDeformationVisualSettings(tire.RadialGain, tire.LateralGain, tire.LongitudinalGain,
                tire.BulgeFactor, tire.InfluenceAngleDegrees * MathF.PI / 180f, tire.MaxDeflectionFraction, tire.SmoothingSeconds))
            : null;

    private static IHostFeature CreateOpponents(HostFeatureContext context)
    {
        OpponentPublisher opponents = new();
        opponents.Configure(context.OpponentSpecs);
        return opponents;
    }

    private static IHostFeature CreateSpray(HostFeatureContext context) => new SprayPublisher(context.Specs, context.OpponentSpecs);

    private static IHostFeature CreateWeather(HostFeatureContext context) => new WeatherPublisher { Sources = context.WeatherSources };

    private static IHostFeature CreateHud(HostFeatureContext context) => new HudPublisher
    {
        FuelDensityKgPerLiter = context.FuelDensityKgPerLiter,
        ReplayDurationSeconds = context.ReplayDurationSeconds,
        ReplayVerdictMessage = context.Options.ReplayVerdictMessage,
    };

    private static IHostFeature CreateDashboard(HostFeatureContext context)
    {
        DashboardPublisher dashboard = new() { FuelDensityKgPerLiter = context.FuelDensityKgPerLiter };
        dashboard.ConfigureLights(DashboardLightsConversion.From(context.Definition.DashboardLights));
        (DashExpandedScreen? mainScreen, DashExpandedScreen? lapTimerScreen) = DashboardScreenLayout.Expand(context.Definition);
        dashboard.Configure(mainScreen, lapTimerScreen, context.DashboardLimits);
        return dashboard;
    }

    private static IHostFeature CreateEffects(HostFeatureContext context)
    {
        EffectsPublisher effects = new();
        effects.ConfigureDensity(context.EffectiveRender(HostRenderSetting.ParticleDensity));
        return effects;
    }

    /// <summary>Le ciel alimente la météo (échelle de brouillard) et les effets météo (voile du soleil) : sources croisées branchées ici.</summary>
    private static IHostFeature CreateSky(HostFeatureContext context)
    {
        SkyPublisher sky = new();
        sky.Configure(context.Site, context.Settings.Time, context.Settings.Time.Rate, SeasonData.LoadClimate(context.Store, context.StageId),
            context.StageId, (uint)context.Settings.Weather.Seed);
        if (context.Get<WeatherPublisher>() is { } weather) weather.FogScaleSource = () => sky.FogScale;
        if (context.Get<WeatherFxPublisher>() is { } weatherFx) weatherFx.SunHazeSource = () => sky.SunHaze;
        return sky;
    }

    private static IHostFeature CreateSeasons(HostFeatureContext context)
    {
        SeasonPublisher seasons = new();
        seasons.Configure(context.Site, SeasonData.LoadSiteSeason(context.Store, context.StageId), SeasonData.LoadSpeciesIds(context.Store),
            SeasonData.LoadPhenology(context.Store),
            context.Settings.Time.Season == HostSeasonMode.Date && context.Settings.IsRenderEffectEnabled(HostRenderEffect.Seasons));
        if (context.Get<SkyPublisher>() is { } sky) seasons.DayNumberSource = () => sky.LocalDayNumber;
        return seasons;
    }

    private static IHostFeature CreateLamps(HostFeatureContext context)
    {
        LampsPublisher lamps = new();
        lamps.Configure(context.Settings.Time.Headlights, context.EffectiveRender(HostRenderSetting.OpponentLights));
        return lamps;
    }
}
