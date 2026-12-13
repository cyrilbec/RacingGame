using System.Numerics;
using RacingGame.Frontend.Scene;
using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Sky;
using RacingGame.Host.Presentation;
using RacingGame.Host.Wildlife;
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
        new("tyres", CreateTyres, [nameof(FrameView.Tyres)], Provisional, 15, 0.01),
        new("opponents", CreateOpponents, [nameof(FrameView.Opponents), nameof(FrameView.OpponentCount), nameof(FrameView.OpponentExtras)], Provisional, 20, 0.02),
        new("spray", CreateSpray, [nameof(FrameView.SprayCars), nameof(FrameView.SprayPuffs), nameof(FrameView.SprayPuffCount), nameof(FrameView.WindscreenSprayKgPerM2PerS)], Provisional, 10, 0.01),
        new("weather", CreateWeather, [nameof(FrameView.Weather)], Provisional, 10, 0.01),
        new("surface", _ => new SurfacePublisher(), [nameof(FrameView.Surface)], Provisional, 5, 0.01),
        new("hud", CreateHud, [nameof(FrameView.Hud)], Provisional, 25, 0.02),
        new("dashboard", CreateDashboard, [nameof(FrameView.DashScreen)], Provisional, 55, 0.04),
        new("camera", CreateCamera, [nameof(FrameView.Camera), nameof(FrameView.Photo)], Provisional, 5, 0.01),
        new("weather-fx", CreateWeatherFx, [nameof(FrameView.WeatherFx)], Provisional, 5, 0.01),
        new("effects", CreateEffects, [nameof(FrameView.Effects)], Provisional, 10, 0.01),
        new("sky", CreateSky, [nameof(FrameView.Sky)], Provisional, 35, 0.01),
        new("seasons", CreateSeasons, [nameof(FrameView.Season)], Provisional, 5, 0.01),
        new("lamps", CreateLamps, [nameof(FrameView.Lamps)], Provisional, 5, 0.01),
        new("effects-textures", CreateEffectsTextures, [], Provisional, 5, 0.01),
        new("particles", CreateParticles, [], Provisional, 10, 0.01),
        new("verge", CreateVerge, [], Provisional, 5, 0.01),
        new("scatter", CreateScatter, [nameof(FrameView.Scatter)], Provisional, 785, 0.02),
        new("birds", CreateBirds, [nameof(FrameView.BirdCount)], Provisional, 20, 0.01),
        new("wake", _ => new WakePublisher(), [nameof(FrameView.Wake)], Provisional, 5, 0.01),
        new("driver", CreateDriver, [nameof(FrameView.Driver), nameof(FrameView.WindowNet), nameof(FrameView.View), nameof(FrameView.Keychain)], Provisional, 5, 0.01),
        new("wipers", CreateWipers, [nameof(FrameView.Wipers)], Provisional, 5, 0.01),
        new("windscreen", context => new WindscreenFeature(context.BodyMotion), [], Provisional, 5, 0.01),
    ];

    /// <summary>Écrivains hors modules : champs de premier niveau écrits par <c>FrameViewBuilder.Fill</c> (« constructeur ») et par le <c>Tick</c> de l'hôte (« hôte »).</summary>
    internal static readonly CoreWriter[] CoreWriters =
    [
        new("constructeur",
        [
            nameof(FrameView.Version), nameof(FrameView.AttemptId), nameof(FrameView.Tick), nameof(FrameView.SimulatedSeconds), nameof(FrameView.Body),
            nameof(FrameView.Wheels), nameof(FrameView.Dynamics), nameof(FrameView.Dashboard), nameof(FrameView.Stage), nameof(FrameView.Damage),
            nameof(FrameView.Inputs), nameof(FrameView.Ground), nameof(FrameView.Health), nameof(FrameView.Powertrain),
        ]),
        new("hôte",
        [
            nameof(FrameView.Replay), nameof(FrameView.BodyAnchors), nameof(FrameView.PauseState), nameof(FrameView.ResumeCountdown),
            nameof(FrameView.SteeringLockRad), nameof(FrameView.TracksideObjectCount), nameof(FrameView.TelemetryPanelVisible),
            nameof(FrameView.Transmission), nameof(FrameView.GearDiagnostic), nameof(FrameView.Ffb),
        ]),
    ];

    /// <summary>Crée les modules dans l'ordre de <see cref="All"/> ; une fabrique qui rend null laisse la fonctionnalité éteinte.</summary>
    internal static IHostFeature[] Build(HostFeatureContext context)
    {
        foreach (HostFeatureEntry entry in All)
            if (entry.Create(context) is { } feature) context.Add(feature);
        return context.Created();
    }

    /// <summary>Toujours composé : seul écrivain du bloc des pneus ; sans déformation visuelle, il le remplit sans les formes.</summary>
    private static IHostFeature CreateTyres(HostFeatureContext context) =>
        new TyresPublisher(context.Info.Vehicle.Visual.TireDeformation is { } tire
            ? new TireDeformationVisualSettings(tire.RadialGain, tire.LateralGain, tire.LongitudinalGain,
                tire.BulgeFactor, tire.InfluenceAngleDegrees * MathF.PI / 180f, tire.MaxDeflectionFraction, tire.SmoothingSeconds)
            : null);

    /// <summary>Toujours composé : écrit aussi la brume de chaleur, qui ne dépend pas de l'état d'eau.</summary>
    private static IHostFeature CreateWeatherFx(HostFeatureContext context) => new WeatherFxPublisher { Shelters = context.Info.StageScene?.Underpasses };

    private static IHostFeature CreateWipers(HostFeatureContext context) =>
        new WipersFeature(context.Definition, context.Options.WiperGeometryProvider, () => context.Get<WindscreenFeature>()?.Buffer);

    /// <summary>Éteint sans adversaire : <c>OpponentCount</c> à 0, blocs à <c>default</c>.</summary>
    private static IHostFeature? CreateOpponents(HostFeatureContext context)
    {
        if (context.OpponentSpecs.Count == 0) return null;
        OpponentPublisher opponents = new();
        opponents.Configure(context.OpponentSpecs);
        return opponents;
    }

    /// <summary>Éteint sans état d'eau : blocs à <c>default</c>.</summary>
    private static IHostFeature? CreateSpray(HostFeatureContext context) =>
        context.Composed.Water is null ? null : new SprayPublisher(context.Specs, context.OpponentSpecs);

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
        dashboard.ConfigureRehearsal(context.Definition);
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

    private static IHostFeature? CreateEffectsTextures(HostFeatureContext context) =>
        context.Get<EffectsPublisher>() is { } effects ? new EffectsTexturesFeature(effects, context.Buffers) : null;

    private static IHostFeature CreateParticles(HostFeatureContext context)
    {
        ParticlePublisher particles = new(context.Buffers);
        particles.ConfigureTrackside(context.Info.TracksideObjects.Count);
        particles.Configure(0, context.Info.Vehicle.Dynamics.FrontWheelRadiusMeters, context.Info.Vehicle.Dynamics.WheelRadiusMeters);
        particles.ConfigureSprayRange(context.EffectiveRender(HostRenderSetting.SprayRange));
        IReadOnlyList<VehicleInfo> opponents = context.Info.Opponents;
        for (int i = 0; i < opponents.Count && i + 1 < FrameView.MaxSprayCars; i++)
        {
            VehicleDynamicsInfo d = opponents[i].Dynamics;
            particles.Configure(i + 1, d.FrontWheelRadiusMeters, d.WheelRadiusMeters);
            // Centres de roue dans le repère de la caisse (ISO) : mêmes formules que VehicleSpecs.GetWheelOffset.
            particles.ConfigureWheelOffsets(i + 1, [WheelOffset(d, true, true), WheelOffset(d, true, false), WheelOffset(d, false, true), WheelOffset(d, false, false)]);
        }
        return particles;
    }

    private static Vector3 WheelOffset(VehicleDynamicsInfo d, bool front, bool left)
    {
        float half = (front ? d.FrontTrackMeters : d.RearTrackMeters) * 0.5f;
        return new(front ? d.FrontAxleOffsetMeters : d.RearAxleOffsetMeters, (left ? half : -half) - d.CenterOfMassLateralOffsetMeters,
            (front ? d.FrontWheelRadiusMeters : d.WheelRadiusMeters) - d.CenterOfMassHeightMeters);
    }

    /// <summary>Bas-côtés : seulement pour les circuits de style d'herbe 2 (comme le client Godot).</summary>
    private static IHostFeature? CreateVerge(HostFeatureContext context)
    {
        if (GrassLayout.ReadStyle(context.Store, context.StageId) != 2) return null;
        VergePublisher verge = new();
        verge.Configure(context.Stage.Terrain.Triangles, context.Coordinates);
        context.Buffers.Verge = verge;
        return verge;
    }

    /// <summary>Éteint à rayon nul (effet « Billes et débris » désactivé) : <c>Scatter</c> à <c>default</c>.</summary>
    private static IHostFeature? CreateScatter(HostFeatureContext context)
    {
        if (context.ScatterRadiusMeters() <= 0f) return null;
        ScatterPublisher scatter = new(context.ScatterRadiusMeters);
        scatter.Configure(context.Info.Stage, context.Coordinates, context.Buffers.RubberTexture.Length);
        scatter.Attach(context.Buffers);
        context.Buffers.Scatter = scatter;
        return scatter;
    }

    private static IHostFeature CreateCamera(HostFeatureContext context)
    {
        CameraDirector director = new() { Enabled = context.Options.ReplayCameras, CycleView = context.CycleCameraView, SuspendedWhen = () => context.Photo.Active };
        director.ConfigureRoad(context.Info.Stage.RoadFrameAt, context.Info.Stage.RoadLengthMeters, context.Info.Stage.StartStation, context.Coordinates, context.GroundHeightIso);
        return new CameraFeature(context.Camera, director, context.Photo);
    }

    private static IHostFeature? CreateBirds(HostFeatureContext context) =>
        context.BirdDefinition is { } birds
            ? new BirdPublisher(new BirdWorld(birds, context.BirdDensity), birds, context.Composed.Session.WildlifeTraffic!, context.Buffers, context.WeatherSources, context.ViewerIsoPosition)
            : null;

    private static IHostFeature CreateDriver(HostFeatureContext context) => new DriverPublisher(context.Definition.Visual.Keychain, context.UserSettings);

    /// <summary>Éteint quand l'effet de rendu « Saisons » l'est : <c>Season</c> à <c>default</c>.</summary>
    private static IHostFeature? CreateSeasons(HostFeatureContext context)
    {
        if (!context.Settings.IsRenderEffectEnabled(HostRenderEffect.Seasons)) return null;
        SeasonPublisher seasons = new();
        seasons.Configure(context.Site, SeasonData.LoadSiteSeason(context.Store, context.StageId), SeasonData.LoadSpeciesIds(context.Store),
            SeasonData.LoadPhenology(context.Store),
            context.Settings.Time.Season == HostSeasonMode.Date);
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
