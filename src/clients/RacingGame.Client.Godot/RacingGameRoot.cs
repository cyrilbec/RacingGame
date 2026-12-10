using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Client.Godot.Controls;
using RacingGame.Client.Godot.Gameplay;
using RacingGame.Client.Godot.Track;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Client.Godot.Wildlife;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot;

/// <summary>
/// Builds the driving scene around a <see cref="IGameSession"/> (data, solver, audio, commands, threads) and applies its
/// <see cref="FrameView"/> and <see cref="IHostBuffers"/> to the Godot nodes.
/// </summary>
public partial class RacingGameRoot : Node3D
{
    [Export(PropertyHint.File, "*.json")] public string VehiclePackagePath { get; set; } = "";
    [Export] public string StagePackageId { get; set; } = "";

    /// <summary>
    /// Replay to play back instead of driving: the vehicle, stage, frequency and initial state come from the file and its
    /// commands replace the devices (see <see cref="ReplayController"/>). Request resolved by the host, null when driving.
    /// </summary>
    private SessionStart? _replay;

    /// <summary>Fuel load chosen at the menu (kg); null keeps the manifest's default (half tank).</summary>
    internal float? FuelLoad { get; set; }
    /// <summary>Driver mass chosen at the menu (kg); null keeps the manifest's driver.</summary>
    internal float? DriverMass { get; set; }
    /// <summary>Godot cannot expose a nullable float to scripts: <see cref="FuelLoad"/> as read by the verification scripts (NaN = manifest default).</summary>
    public float FuelLoadKg => FuelLoad ?? float.NaN;
    /// <summary>See <see cref="FuelLoadKg"/>, for <see cref="DriverMass"/>.</summary>
    public float DriverMassKg => DriverMass ?? float.NaN;
    public float RubberLevel { get; set; }
    /// <summary>Weather, initial track water and tire compound chosen at the menu; a replay brings its own.</summary>
    internal HostConditions Conditions { get; set; } = HostConditions.Dry;

    /// <summary>Requête de session du démarrage sans menu (<c>--session</c> ou dernière partie) ; nulle pour un rejeu ou un démarrage par code.</summary>
    private SessionStart? _request;
    private IGameSession? _host;
    /// <summary>Vrai une fois la partie assemblée et démarrée.</summary>
    private bool _started;
    private ControlsHost? _controls;
    private FrameView _view;
    private VehicleView? _car;
    private OpponentVehicleView?[] _opponents = [];
    private Node3D? _stageVisual;
    private ChaseCamera _camera = null!;
    private uint _presentedAttempt;
    private MinimalHud _hud = null!;
    private readonly PhotoModeView _photo = new() { Name = "PhotoModeView" };
    private FfbTelemetryHud? _ffbPanel;
    private ReplayController? _replayController;
    private SkidMarkRenderer? _skidMarks;
    private RoadReflectionProbes? _reflectionProbes;
    private RubberOverlay? _overlay;
    private RoadStateTextures? _roadState;
    private RoadScatter? _roadScatter;
    private GroundFieldTextures? _groundFields;
    private WeatherLook? _weatherLook;
    private readonly DepthOfFieldView _depthOfField = new();
    private SkyDriver? _skyDriver;
    private NightLights? _nightLights;
    private CloudField? _cloudField;
    private BirdField? _birdField;
    private readonly WindField _windField = new();
    private readonly WakeField _wakeField = new();
    private PostChain? _postChain;
    private RainParticles? _rain;
    private SprayView? _spray;

    /// <summary>
    /// Loads the data through the host, then the stage scene and the vehicle view (same order as before); only
    /// <paramref name="loading"/> is in the tree. Without it, nothing is awaited and the whole load completes in the call.
    /// </summary>
    private async Task Prepare(ControlsHost controls, LoadingScreen? loading)
    {
        _controls = controls;
        if (!VehiclePackagePath.StartsWith("res://", StringComparison.Ordinal) || !VehiclePackagePath.EndsWith("/vehicle.json", StringComparison.Ordinal))
            throw new InvalidDataException("Vehicle package must point to a JSON resource under res://.");
        bool headless = DisplayServer.GetName() == "headless";
        bool simulated = headless && OS.GetCmdlineUserArgs().Contains("--controls-simulator", StringComparer.Ordinal);
        nint window = headless ? 0 : (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, (int)DisplayServer.MainWindowId);
        HostLaunch launch = new(HostEngine.Godot, GodotContentStore.ContentRoot, null, window, HostAudio.Fmod, simulated, true,
            ReadLinkName());
        SessionStart start = new(VehiclePackagePath.GetBaseDir().GetFile(), StagePackageId,
            _replay?.ReplayPath, _replay?.ReplayStartsPaused ?? false, _replay?.ReplayVerdictMessage ?? "",
            ReplayCameras: OS.GetCmdlineUserArgs().Contains("--replay-cams", StringComparer.Ordinal),
            OfflineStep: OS.GetCmdlineUserArgs().Contains("--offline-step", StringComparer.Ordinal), FuelLoad, DriverMass, RubberLevel, Conditions,
            ReadOpponentIds() ?? _request?.Opponents);
        HostCallbacks callbacks = new(ControlsHost.IsKeyDown, Log, () => _car?.ResolveWiperGeometry());
        if (loading is not null) await loading.Step("Préparation de la session…", 0.0);
        _host = ClientHost.Reopen(in launch).CreateSession(in start, in callbacks);
        try
        {
            StageSceneInfo scene = _host.Info.StageScene ?? throw new InvalidDataException($"Description de la spéciale '{_host.Info.Stage.Id}' illisible.");
            string vehiclesDirectory = VehiclePackagePath.GetBaseDir().GetBaseDir();
            IReadOnlyList<VehicleInfo> opponents = _host.Info.Opponents;
            List<Resource> preloaded = [];
            if (loading is not null)
            {
                await loading.Step("Chargement du circuit…", 10.0);
                preloaded = await loading.Preload([GodotContentStore.ResPath(scene.VisualModel)], 10.0, 70.0);
                await loading.Step("Habillage du circuit…", 70.0);
            }
            _stageVisual = StageVisualLoader.Load(_host.Info.Stage.Id, scene.VisualModel, scene, _host);
            if (loading is not null)
            {
                await loading.Step("Chargement des voitures…", 85.0);
                string[] models = [.. opponents.Select(o => vehiclesDirectory.PathJoin(o.Id).PathJoin(o.Visual.Model))
                    .Prepend(VehiclePackagePath.GetBaseDir().PathJoin(_host.Info.Vehicle.Visual.Model)).Distinct()];
                preloaded.AddRange(await loading.Preload(models, 85.0, 95.0));
            }
            _car = VehicleAssembler.CreateView(VehiclePackagePath, _host.Info.Vehicle, _host);
            _opponents = new OpponentVehicleView[opponents.Count];
            for (int i = 0; i < opponents.Count; i++)
                _opponents[i] = OpponentVehicleView.Create(vehiclesDirectory.PathJoin(opponents[i].Id).PathJoin("vehicle.json"), opponents[i], i);
            GC.KeepAlive(preloaded);
            if (loading is not null) await loading.Step("Mise en piste…", 95.0);
            // Commandes et focus branchés après les attentes : rien n'atteint la session pendant le chargement.
            controls.Game = _host;
            _host.SetFocused(headless || DisplayServer.WindowIsFocused());
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>Frees what <see cref="Prepare"/> built and did not add to the tree, and the host.</summary>
    private void Release()
    {
        if (_car is { } car && !car.IsInsideTree()) car.Free();
        foreach (OpponentVehicleView? opponent in _opponents)
            if (opponent is not null && !opponent.IsInsideTree()) opponent.Free();
        _opponents = [];
        if (_stageVisual is { } stage && !stage.IsInsideTree()) stage.Free();
        _car = null;
        _stageVisual = null;
        if (_controls is not null) _controls.Game = null;
        _host?.Dispose();
        _host = null;
    }

    private static void Log(HostLogLevel level, string message)
    {
        switch (level)
        {
            case HostLogLevel.Info: GD.Print(message); break;
            case HostLogLevel.Warning: GD.PushWarning(message); break;
            default: GD.PushError(message); break;
        }
    }

    public override void _Ready() => _ = StartRace();

    /// <summary>
    /// Charge puis assemble la partie. Au lancement normal, sur plusieurs images derrière l'écran de chargement ; sans fenêtre
    /// ou sous un script d'outil (<c>--script</c>), d'un bloc pendant <see cref="_Ready"/> : la partie est prête au retour.
    /// </summary>
    private async Task StartRace()
    {
        LoadingScreen? loading = null;
        try
        {
            ApplyDisplayMode();
            ReadStartup();
            if (DisplayServer.GetName() != "headless" && !OS.GetCmdlineArgs().Any(a => a is "--script" or "-s"))
                loading = new LoadingScreen(this);
            await Prepare(ControlsHost.Get(this), loading);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception)
        {
            loading?.Close();
            ShowStartupError($"Impossible de démarrer la partie : {exception.GetBaseException().Message}");
            return;
        }

        try
        {
            Assemble();
            // Les premières images (compilation des shaders) restent cachées par l'écran.
            if (loading is not null)
            {
                await loading.Step("Mise en piste…", 100.0);
                loading.Close();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            // Une exception d'une tâche abandonnée serait muette.
            loading?.Close();
            GD.PushError(exception.ToString());
        }
    }

    /// <summary>Adds what <see cref="Prepare"/> built to the tree and starts the session.</summary>
    private void Assemble()
    {
        IGameSession host = _host!;
        VehicleView car = _car!;
        ControlsHost controls = _controls!;
        WeatherLook look = WorldEnvironmentBuilder.Add(this);
        _cloudField = new CloudField(look.Sun);
        RenderQualitySettings.Apply(GetViewport(), look);
        AddChild(_stageVisual!);
        _nightLights = NightLights.TryAttach(_stageVisual!, host.Info.StageScene?.NightLights);
        if (host.Info.StageScene is { } birdScene && BirdField.TryCreate(birdScene.Birds) is { } birdField) AddChild(_birdField = birdField);
        StageInfo stageInfo = host.Info.Stage;
        if (RenderQualitySettings.ReflectionProbeSpacing > 0f)
        {
            _reflectionProbes = new RoadReflectionProbes(stageInfo, RenderQualitySettings.ReflectionProbeSpacing);
            AddChild(_reflectionProbes);
        }
        if (stageInfo.Rubber is not null || stageInfo.Water is not null)
        {
            _roadState = new RoadStateTextures(stageInfo);
            if (stageInfo.Rubber is not null && stageInfo.RubberTexture is not null) AddChild(_roadScatter = new RoadScatter());
            if (!_stageVisual!.HasMeta(StageMaterials.RoadStateMeta))
            {
                _overlay = new RubberOverlay(stageInfo, _roadState);
                AddChild(_overlay);
            }
        }
        AddChild(look);
        _weatherLook = look;
        _skyDriver = new SkyDriver(look);
        _rain = new RainParticles();
        AddChild(_rain);
        ParticleLookView[] sprayLooks = new ParticleLookView[ParticleKinds.Count];
        host.ParticleLooks(sprayLooks);
        _spray = new SprayView(sprayLooks);
        AddChild(_spray);
        _skidMarks = new SkidMarkRenderer();
        AddChild(_skidMarks);

        VehicleInfo vehicle = host.Info.Vehicle;
        car.Bind(vehicle);
        AddChild(car);
        car.ConfigureMirrorEnvironment(look);
        car.GlobalTransform = new Transform3D(
            new Basis(new Quaternion(vehicle.Spawn.Rotation.X, vehicle.Spawn.Rotation.Y, vehicle.Spawn.Rotation.Z, vehicle.Spawn.Rotation.W)),
            new Vector3(vehicle.Spawn.Position.X, vehicle.Spawn.Position.Y, vehicle.Spawn.Position.Z));

        foreach (OpponentVehicleView? opponent in _opponents)
            if (opponent is not null) AddChild(opponent);

        _camera = new ChaseCamera(host.Commands) { Name = "ChaseCamera" };
        AddChild(_camera);
        if (_cloudField is not null) _postChain = new PostChain(_camera, _cloudField, look.Sun);
        if (RenderQualitySettings.Has(RenderFeature.FilmFinish)) AddChild(new FilmFinish());
        _hud = new MinimalHud { Name = "MinimalHud" };
        AddChild(_hud);
        AddChild(_photo);
        _ffbPanel = new FfbTelemetryHud { Name = "FfbTelemetryHud" };
        AddChild(_ffbPanel);
        if (RenderSettingsApply.PerfOverlay) AddChild(new PerfOverlay { Name = "PerfOverlay" });
        controls.PointerBlocked = () => _ffbPanel.HasOpenPanel;

        // The wiper is built by VehicleView._Ready (car in the tree): the host asks for its specs when it starts, before the loop.
        host.Commands.SetBodyBounds(_car!.BodyBounds.Min, _car.BodyBounds.Max);
        host.Commands.SetAnchors(ReadAnchors());
        // L'eau du pare-brise est simulée par l'hôte sur la vitre mesurée ici.
        if (_car.WindscreenFrame is { } windscreen) host.Commands.SetWindscreen(windscreen);
        host.Start();
        _started = true;
        _hud.PresentInputs(0f, 0f, 0f, 0f, 0f, false);
        if (_replay is { } playback)
        {
            GD.Print($"Replay playback: {playback.VehicleId} on {playback.StageId}");
            _replayController = new ReplayController(host, playback);
            AddChild(_replayController);
        }
    }

    /// <summary>Mode d'affichage des réglages (jamais le plein écran exclusif) ; sans effet sans fenêtre.</summary>
    private static void ApplyDisplayMode()
    {
        if (DisplayServer.GetName() == "headless") return;
        DisplayServer.WindowSetMode(ClientHost.Services.Render.DisplayMode == HostDisplayMode.Fullscreen
            ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    /// <summary>
    /// Démarrage sans menu : la requête résolue par l'hôte (<see cref="IHostStartup.LoadSessionRequest"/> : <c>--replay</c>, <c>--session</c>
    /// ou la dernière partie).
    /// </summary>
    private void ReadStartup() => Use(ClientHost.Factory.Startup.LoadSessionRequest(GodotContentStore.ContentRoot, null, HostEngine.Godot,
        OS.GetCmdlineUserArgs()));

    private void Use(SessionStart request)
    {
        VehiclePackagePath = $"res://vehicles/{request.VehicleId}/vehicle.json";
        StagePackageId = request.StageId;
        if (request.ReplayPath is not null)
        {
            // Charge, gomme et conditions viennent du fichier de rejeu.
            _replay = request;
            return;
        }

        _request = request;
        FuelLoad = request.FuelLoadKg;
        DriverMass = request.DriverMassKg;
        RubberLevel = request.RubberLevel;
        Conditions = request.Conditions ?? HostConditions.Dry;
    }

    /// <summary>Message d'erreur à l'écran, puis sortie après quelques secondes (immédiate sans fenêtre).</summary>
    private void ShowStartupError(string message)
    {
        GD.PushError(message);
        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit(1);
            return;
        }

        CanvasLayer layer = new() { Name = "StartupError" };
        Label label = new() { Text = message + "\n\nFermeture dans quelques secondes.", HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.AddThemeFontSizeOverride("font_size", 24);
        layer.AddChild(label);
        AddChild(layer);
        GetTree().CreateTimer(8.0).Timeout += () => GetTree().Quit(1);
    }

    public override void _ExitTree()
    {
        if (_host is not { } host) return;
        if (!_started)
        {
            // Quitté pendant le chargement : les nœuds construits ne sont pas encore dans l'arbre.
            Release();
            return;
        }
        _roadState?.Clear();
        if (_controls is not null) _controls.Game = null;
        host.Dispose();
    }

    /// <summary>Verification API (tools/godot/verify_sebring_stage.gd): asks for a new attempt, as the reset command does.</summary>
    public void QueueReset() => _host?.Commands.Send(HostAction.ResetAttempt);

    public override void _Process(double delta)
    {
        if (!_started || _host is not { } host || _car is not { } car) return;
        PrepareFrame(host, car);
        _view.Version = 0; // stays 0 unless the host fills the view with a new interpolated frame
        host.Tick(delta, ref _view);
        if (_skidMarks is { } skidMarks)
        {
            // The view publishes how many points of the buffer are valid for this frame (Ground.SkidPointCount).
            ReadOnlySpan<SkidPointView> skid = host.Buffers.SkidPoints;
            skidMarks.Drain(_view.Version != 0 && _view.Ground.SkidPointCount < (uint)skid.Length ? skid[..(int)_view.Ground.SkidPointCount] : skid);
        }
        if (_ffbPanel is { } ffbPanel)
        {
            ffbPanel.ShowPanel(_view.Version != 0 && _view.TelemetryPanelVisible != 0);
            if (_view.Version != 0) ffbPanel.PresentTelemetry(in _view, host.Buffers);
        }
        if (_roadState is { } roadState)
        {
            if (_view.Version != 0 && host.Info.Stage.WaterTexture is not null) roadState.RainDensity01 = _view.Weather.HudIntensityPercent / 100f;
            roadState.Present(in _view, host.Buffers, delta);
        }
        if (_view.Version != 0) _roadScatter?.Present(in _view, host.Buffers);
        if (_view.Version != 0) (_groundFields ??= new GroundFieldTextures()).Present(in _view, host.Buffers);
        while (host.Events.TryDequeueEvent(out HostEvent hostEvent)) RunEvent(in hostEvent, car);
        if (_view.Health.Faulted != 0) _hud?.ShowFault(string.Empty, _view.Health.FaultTick);
        _replayController?.Present(in _view);
        if (_view.Version == 0) return;
        TracksideField.Active?.Present(host.Buffers.TracksideObjects);
        if (_skyDriver?.Present(in _view.Sky, delta) == true) _reflectionProbes?.Recapture();
        _nightLights?.Present(in _view.Sky, _camera.GlobalPosition);
        RacingGame.Client.Godot.Look.SeasonLook.Present(in _view.Season);
        _weatherLook?.Present(in _view.Weather.Look);
        _windField.Present(in _view.Weather);
        _wakeField.Present(in _view, RenderQualitySettings.Has(RenderFeature.WindWake));
        _cloudField?.Present(in _view.WeatherFx);
        _birdField?.Present(host.Buffers.Birds[..(int)Math.Min(_view.BirdCount, (uint)host.Buffers.Birds.Length)]);
        _reflectionProbes?.Present(_view.Weather.CloudCover01, _view.Weather.Rain01, _camera.GlobalPosition);
        _postChain?.Present(_view.Weather.Rain01, HeatHaze01(in _view.WeatherFx));
        PresentInputs();

        if (_view.AttemptId != _presentedAttempt)
        {
            _presentedAttempt = _view.AttemptId;
            car.ResetPresentation();
            _spray?.Reset();
        }
        car.Present(in _view, delta, host.Buffers.ParticleSpawns);
        PresentOpponents();
        _spray?.Present(in _view, host.Buffers.ParticleSpawns, _camera.GlobalPosition);
        _camera.Apply(in _view, car.GlobalTransform);
        if (_weatherLook?.Attributes is { } attributes)
        {
            attributes.ExposureMultiplier = _view.Photo.Active != 0 ? Mathf.Pow(2f, _view.Photo.ExposureEv) : 1f;
            if (_view.Photo.Active != 0)
                _depthOfField.ConfigurePhoto(attributes, _view.Photo.FNumber, _view.Photo.NearSharpMeters, _view.Photo.FarSharpMeters);
            else _depthOfField.Configure(attributes, RenderSettingsApply.Effective(HostRenderSetting.DepthOfField, RenderSettingsApply.DepthOfFieldPreset),
                _view.Replay.Active != 0, _camera.ShowsInterior, _camera.GlobalPosition.DistanceTo(car.GlobalPosition));
        }

        ref readonly DashboardView dashboard = ref _view.Dashboard;
        car.PresentDashboard(in _view.DashScreen);
        _hud?.PresentFuel(in _view.Hud);
        car.PresentDisplay(in dashboard, in _view.DashScreen, Time.GetTicksUsec() / 1e6, _camera.ShowsInterior);
        PresentRain(car);
        car.PresentMirrors(_camera.GlobalPosition, _camera.ShowsInterior && !_camera.IsLookingBack,
            car.InteriorCameraPosition is { } seatEye
                ? seatEye + new Vector3(0f, _camera.SeatUpMeters, -_camera.SeatForwardMeters) : null);
        PresentHud(delta);
        _photo.Present(in _view.Photo, _hud);
    }

    /// <summary>Pipe name of <c>--link name</c> (Godot command line, after <c>--</c>, launcher link); null without the argument (standalone mode).</summary>
    private static string? ReadLinkName()
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--link") return i + 1 < args.Length ? args[i + 1] : null;
            if (args[i].StartsWith("--link=", StringComparison.Ordinal)) return args[i]["--link=".Length..];
        }
        return null;
    }

    /// <summary>Opponent ids of <c>--opponents id1,id2,…</c> (Godot command line, after <c>--</c>), 31 at most; null without the argument (the session request decides).</summary>
    private static string[]? ReadOpponentIds()
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            string? list = args[i] == "--opponents" ? (i + 1 < args.Length ? args[i + 1] : null)
                : args[i].StartsWith("--opponents=", StringComparison.Ordinal) ? args[i]["--opponents=".Length..] : null;
            if (list is null) continue;
            return [.. list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(OpponentViews.MaxOpponents)];
        }
        return null;
    }

    private void PresentOpponents()
    {
        int count = Math.Min((int)_view.OpponentCount, _opponents.Length);
        for (int i = 0; i < count; i++)
        {
            ref readonly OpponentView opponent = ref _view.Opponents[i];
            _opponents[i]?.Present(in opponent, in _view.OpponentExtras[i], _view.Lamps.OpponentFlags[i], in _view.Sky);
        }
    }

    /// <summary>Engine-side inputs of the host for the next frame: anchors and head motion of the vehicle model, free-camera input, listener.</summary>
    private void PrepareFrame(IGameSession host, VehicleView car)
    {
        IHostCommands commands = host.Commands;
        commands.SetAnchors(ReadAnchors());
        _camera.SendFreeInput();
        if (GetViewport().GetCamera3D() is { } active)
        {
            Basis basis = active.GlobalBasis.Orthonormalized();
            commands.SetViewer(new ViewerCommand(ToNumerics(active.GlobalPosition), ToNumerics(-basis.Z), ToNumerics(basis.Y)));
        }
    }

    private AnchorsCommand ReadAnchors()
    {
        VehicleView car = _car!;
        (Vector3 Left, Vector3 Right)? mirrors = car.SideMirrorCenters;
        Vector3 angles = car.HeadAngles;
        // Capot et arrière : l'hôte les déduit de SetBodyBounds (envoyée au démarrage) ; les valeurs ci-dessous ne servent pas.
        return new AnchorsCommand(CameraAnchors.Default.Hood,
            car.InteriorCameraPosition is { } seat ? CoordinateConverter.ToIsoPosition(seat) : null,
            CameraAnchors.Default.Rear,
            mirrors is { } m ? CoordinateConverter.ToIsoPosition(m.Left) : null,
            mirrors is { } n ? CoordinateConverter.ToIsoPosition(n.Right) : null,
            CoordinateConverter.ToIsoPosition(car.HeadOffset), angles.X, angles.Z, car.KeychainContacts);
    }

    private static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);

    private void RunEvent(in HostEvent e, VehicleView car)
    {
        switch ((HostEventKind)e.Kind)
        {
            case HostEventKind.QuitRequested: GetTree().Quit(); break;
            case HostEventKind.Notice: _hud?.ShowNotice(e.Text.Text()); break;
            case HostEventKind.Cockpit: OnCockpitMessage(e.Text.Text()); break;
            case HostEventKind.SimulationFault: _hud?.ShowFault(e.Text.Text(), _view.Health.FaultTick); break;
            case HostEventKind.Action:
                // Le panneau de télémétrie suit FrameView.TelemetryPanelVisible : l'événement ne sert pas à l'affichage.
                break;
        }
    }

    private void OnCockpitMessage(string message) => _car?.NotifyDisplay(message, Time.GetTicksUsec() / 1e6);

}
