using System.Numerics;
using RacingGame.Audio;
using RacingGame.Frontend.Scene;
using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Sky;
using RacingGame.Host.Presentation;
using RacingGame.Host.Report;
using RacingGame.Host.Wildlife;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host.Features;

/// <summary>Modules de présentation de l'hôte, dans l'ordre d'exécution du <c>Tick</c> (pneus et adversaires avant la surface et les effets, météo avant la surface et les adversaires).</summary>
internal static class HostFeatures
{
    internal static readonly HostFeatureEntry[] All =
    [
        new("tyres", CreateTyres, [nameof(FrameView.Tyres)], new("content/vehicles/*/vehicle.json", "src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.Tyres.cs", "gomme : format, interpolation, adhérence et publication", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 15, 0.01),
        new("opponents", CreateOpponents, [nameof(FrameView.Opponents), nameof(FrameView.OpponentCount), nameof(FrameView.OpponentExtras)], new("aucune", "src/clients/RacingGame.Client.Godot/RacingGameRoot.cs", "hôte : adversaires IA roulent", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 20, 0.02),
        new("spray", CreateSpray, [nameof(FrameView.SprayCars), nameof(FrameView.SprayPuffs), nameof(FrameView.SprayPuffCount), nameof(FrameView.WindscreenSprayKgPerM2PerS)], new("aucune", "src/clients/RacingGame.Client.Godot/Gameplay/SprayView.cs", "eau sur la piste : zéro allocation de Step et du passage des roues", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 10, 0.01),
        new("weather", CreateWeather, [nameof(FrameView.Weather)], new("aucune", "src/clients/RacingGame.Client.Godot/Gameplay/CloudField.cs", "météo : échelle d'intensité, interpolation, préréglages, Random, validation, zéro allocation", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 10, 0.01),
        new("surface", _ => new SurfacePublisher(), [nameof(FrameView.Surface)], new("content/surfaces", "src/clients/RacingGame.Client.Godot/Vehicle/VehicleSurfaceState.cs", "surfaces : catalogue, bornes et matériaux", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("hud", CreateHud, [nameof(FrameView.Hud)], new("aucune", "src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs", "replay tv : hôte", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 25, 0.02),
        new("dashboard", CreateDashboard, [nameof(FrameView.DashScreen)], new("content/vehicles/*/vehicle.json", "src/clients/RacingGame.Client.Godot/Vehicle/VehicleView.Dashboard.cs", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 55, 0.04),
        new("camera", CreateCamera, [nameof(FrameView.Camera), nameof(FrameView.Photo)], new("aucune", "src/clients/RacingGame.Client.Godot/Gameplay/ChaseCamera.cs", "frontend : caméra", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("weather-fx", CreateWeatherFx, [nameof(FrameView.WeatherFx)], new("aucune", "src/clients/RacingGame.Client.Godot/Gameplay/CloudField.cs", "frontend : météo et gomme", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("effects", CreateEffects, [nameof(FrameView.Effects)], new("aucune", "src/clients/RacingGame.Client.Godot/Track/GroundFieldTextures.cs", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 10, 0.01),
        new("sky", CreateSky, [nameof(FrameView.Sky)], new("content/sky", "src/clients/RacingGame.Client.Godot/Assembly/WorldEnvironmentBuilder.cs", "vue du ciel : blocs FrameView.Sky et FrameView.Season", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 35, 0.01),
        new("seasons", CreateSeasons, [nameof(FrameView.Season)], new("content/sky", "src/clients/RacingGame.Client.Godot/RacingGameRoot.cs", "vue du ciel : blocs FrameView.Sky et FrameView.Season", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("lamps", CreateLamps, [nameof(FrameView.Lamps)], new("aucune", "src/clients/RacingGame.Client.Godot/Vehicle/VehicleView.cs", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("render-schedule", CreateRenderSchedule, [nameof(FrameView.RenderSchedule)], new("aucune", "src/clients/RacingGame.Client.Godot/Assembly/RenderScheduleState.cs", "planning de rafraîchissement : alternance des rétroviseurs et de la sonde", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("effects-textures", CreateEffectsTextures, [], new("aucune", "dérogation : sans bloc, textures déposées dans HostBuffers", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("particles", CreateParticles, [], new("aucune", "dérogation : sans bloc, particules publiées par HostBuffers (ParticleSpawns)", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 10, 0.01),
        new("verge", CreateVerge, [], new("content/vegetation", "dérogation : sans bloc, bas-côtés publiés par HostBuffers", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("scatter", CreateScatter, [nameof(FrameView.Scatter)], new("content/stages", "src/clients/RacingGame.Client.Godot/Track/RoadScatter.cs", "fonctionnalités : désactivées", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 785, 0.02),
        new("birds", CreateBirds, [nameof(FrameView.BirdCount)], new("content/wildlife", "src/clients/RacingGame.Client.Godot/RacingGameRoot.cs", "oiseaux : hôte", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 20, 0.01),
        new("wake", _ => new WakePublisher(), [nameof(FrameView.Wake)], new("aucune", "src/clients/RacingGame.Client.Godot/Gameplay/WakeField.cs", "aérodynamique : sillage, coût de ComputeWakes avec 32 voitures", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("driver", CreateDriver, [nameof(FrameView.Driver), nameof(FrameView.WindowNet), nameof(FrameView.View), nameof(FrameView.Keychain)], new("content/vehicles/*/vehicle.json", "src/clients/RacingGame.Client.Godot/Vehicle/VehicleDriverMotion.cs", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("wipers", CreateWipers, [nameof(FrameView.Wipers)], new("content/vehicles/*/vehicle.json", "src/clients/RacingGame.Client.Godot/Vehicle/VehicleWiper.cs", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#pare-brise--gouttes-simulées"), 5, 0.01),
        new("ghost", CreateGhost, [nameof(FrameView.Ghost), nameof(FrameView.GhostVisible)], new("aucune", "src/clients/RacingGame.Client.Godot/RacingGameRoot.cs", "fantôme : interpolation entre deux échantillons", "src/RacingGame.Host/README.md#présentation-hostpresentation"), 5, 0.01),
        new("report", CreateReport, [], new("aucune", "dérogation : sans bloc, capture demandée par HostEvents (ReportCapture)", "signalement : essai marqué puis rejoué jusqu'au pas signalé, état identique au bit", "docs/replay.md#signalements-en-jeu"), 5, 0.01),
        new("windscreen", context => new WindscreenFeature(context.BodyMotion), [], new("aucune", "dérogation : sans bloc, gouttes publiées par HostBuffers", "hôte : vue rejouée identique", "src/RacingGame.Host/README.md#pare-brise--gouttes-simulées"), 5, 0.01),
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

    /// <summary>Bouton « signaler » : client Godot seulement, éteint pendant un rejeu.</summary>
    private static IHostFeature? CreateReport(HostFeatureContext context)
    {
        HostOptions options = context.Options;
        if (options.ReplayPath is not null || options.Content.Engine != HostEngine.Godot) return null;
        Action<string>? log = context.Log;
        IVoiceRecorder? voice = options.VoiceRecorderFactory?.Invoke()
            ?? (options.Audio == HostAudio.Fmod ? new Audio.Fmod.FmodVoiceRecorder(log) : null);
        return new ReportFeature(options.ReportDirectory ?? Path.Combine(HostPaths.UserDataRoot(), "retours"), voice, options.ReportCaptureSeconds, log);
    }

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

    /// <summary>Éteint hors contre-la-montre : adversaires, tours de course, rejeu ou option <c>session.ghost</c> fausse.</summary>
    private static IHostFeature? CreateGhost(HostFeatureContext context)
    {
        HostOptions options = context.Options;
        if (!options.Ghost || options.RaceLaps > 0 || options.ReplayPath is not null || context.OpponentSpecs.Count > 0) return null;
        return new GhostLap(options.Content.UserDataDirectory, options.VehicleId, context.StageId, context.VehicleSha, context.StageSha, context.Log);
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
        // Composé seulement pour une course : en partie libre ou en rejeu, rien à composer ni à effacer à chaque image.
        RaceHud = context.Options.RaceLaps > 0 && context.Options.ReplayPath is null ? new RaceHudComposer(context.Info.Opponents, context.StepsPerSecond) : null,
        StandingsEnabled = context.StandingsHudEnabled,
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

    private static IHostFeature CreateRenderSchedule(HostFeatureContext context) =>
        new RenderScheduleFeature(context.EffectiveRender(HostRenderSetting.MirrorCadence), context.EffectiveRender(HostRenderSetting.GodotBodyReflectionRefresh), context.Options.Content.Engine);
}
