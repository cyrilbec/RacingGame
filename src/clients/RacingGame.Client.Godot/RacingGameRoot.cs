using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Client.Godot.Controls;
using RacingGame.Client.Godot.Gameplay;
using RacingGame.Client.Godot.Track;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot;

/// <summary>
/// Builds the driving scene around a <see cref="GameHost"/> (data, solver, audio, commands, threads) and applies its
/// <see cref="FrameView"/> and <see cref="HostBuffers"/> to the Godot nodes.
/// </summary>
public partial class RacingGameRoot : Node3D
{
    [Export(PropertyHint.File, "*.json")] public string VehiclePackagePath { get; set; } = "";
    [Export] public string StagePackageId { get; set; } = "";

    /// <summary>
    /// Replay to play back instead of driving: the vehicle, stage, frequency and initial state come from the file and its
    /// commands replace the devices (see <see cref="ReplayController"/>). Set before <see cref="EnterWithPackages"/>.
    /// </summary>
    internal ReplayPlayback? Replay { get; set; }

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
    private SessionRequest? _request;
    private GameHost? _host;
    private ControlsHost? _controls;
    private FrameView _view;
    private VehicleView? _car;
    private OpponentVehicleView?[] _opponents = [];
    private Node3D? _stageVisual;
    private ChaseCamera _camera = null!;
    private uint _presentedAttempt;
    private MinimalHud _hud = null!;
    private FfbTelemetryHud? _ffbPanel;
    private ReplayController? _replayController;
    private SkidMarkRenderer? _skidMarks;
    private RoadReflectionProbes? _reflectionProbes;
    private RubberOverlay? _overlay;
    private RoadStateTextures? _roadState;
    private WeatherLook? _weatherLook;
    private CloudField? _cloudField;
    private readonly WindField _windField = new();
    private readonly WakeField _wakeField = new();
    private PostChain? _postChain;
    private RainParticles? _rain;
    private SprayView? _spray;
    private Vector3 _lastCameraPosition;
    private bool _hasCameraPosition;
    private float _steeringLockRad;

    internal Error EnterWithPackages(SceneTree tree, string manifestPath, string stageId, float? fuelLoadKg = null, float? driverMassKg = null)
    {
        VehiclePackagePath = manifestPath;
        StagePackageId = stageId;
        FuelLoad = fuelLoadKg;
        DriverMass = driverMassKg;
        Prepare(ControlsHost.Get(tree.Root));
        Error result = tree.ChangeSceneToNode(this);
        if (result != Error.Ok) Release();
        return result;
    }

    /// <summary>Loads the data through the host, then the stage scene and the vehicle view (same order as before); nothing is in the tree yet.</summary>
    private void Prepare(ControlsHost controls)
    {
        _controls = controls;
        if (!VehiclePackagePath.StartsWith("res://", StringComparison.Ordinal) || !VehiclePackagePath.EndsWith("/vehicle.json", StringComparison.Ordinal))
            throw new InvalidDataException("Vehicle package must point to a JSON resource under res://.");
        bool headless = DisplayServer.GetName() == "headless";
        HostOptions options = new()
        {
            Content = GodotContentStore.Instance,
            VehicleId = VehiclePackagePath.GetBaseDir().GetFile(),
            StageId = StagePackageId,
            WindowHandle = headless ? 0 : (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, (int)DisplayServer.MainWindowId),
            IsKeyDown = ControlsHost.IsKeyDown,
            SimulatedControls = headless && OS.GetCmdlineUserArgs().Contains("--controls-simulator", StringComparer.Ordinal),
            OwnsUserData = true,
            Audio = HostAudio.Fmod,
            ReplayStartsPaused = Replay?.Info.Verdict == HostReplayVerdict.Avertissement,
            FuelLoadKg = FuelLoad,
            DriverMassKg = DriverMass,
            RubberLevel = RubberLevel,
            Conditions = Conditions,
            WiperGeometryProvider = () => _car?.ResolveWiperGeometry(),
            HoodMountProvider = () => _car is { } hoodCar ? CoordinateConverter.ToIsoPosition(hoodCar.HoodCameraPosition) : null,
            LinkName = ReadLinkName(),
            Log = Log
        };
        if (_request is { } request) options = request.ApplyTo(options);
        // --replay et --opponents l'emportent sur la requête.
        if (Replay is not null) options = options with { ReplayPath = Replay.FilePath };
        if (ReadOpponentIds() is { } listed) options = options with { Opponents = listed };
        _host = GameHost.Create(options);
        controls.Game = _host;
        try
        {
            _host.Compose();
            _host.SetFocused(headless || DisplayServer.WindowIsFocused());
            _stageVisual = StageCatalog.LoadVisual(_host.Info.Stage.Id);
            _car = VehicleAssembler.CreateView(VehiclePackagePath, _host.Info.Vehicle, _host);
            string vehiclesDirectory = VehiclePackagePath.GetBaseDir().GetBaseDir();
            IReadOnlyList<VehicleInfo> opponents = _host.Info.Opponents;
            _opponents = new OpponentVehicleView[opponents.Count];
            for (int i = 0; i < opponents.Count; i++)
                _opponents[i] = OpponentVehicleView.Create(vehiclesDirectory.PathJoin(opponents[i].Id).PathJoin("vehicle.json"), opponents[i], i);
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

    public override void _Ready()
    {
        try
        {
            if (_host is null)
            {
                ApplyDisplayMode();
                ReadStartup();
                Prepare(ControlsHost.Get(this));
            }
        }
        catch (Exception exception)
        {
            ShowStartupError($"Impossible de démarrer la partie : {exception.GetBaseException().Message}");
            return;
        }

        GameHost host = _host!;
        VehicleView car = _car!;
        ControlsHost controls = _controls!;
        WeatherLook look = WorldEnvironmentBuilder.Add(this);
        _cloudField = new CloudField(look.Sun);
        RenderQualitySettings.Apply(GetViewport(), look);
        AddChild(_stageVisual!);
        StageInfo stageInfo = host.Info.Stage;
        if (RenderQualitySettings.ReflectionProbeSpacing > 0f)
        {
            _reflectionProbes = new RoadReflectionProbes(stageInfo, RenderQualitySettings.ReflectionProbeSpacing);
            AddChild(_reflectionProbes);
        }
        if (stageInfo.Rubber is not null || stageInfo.Water is not null)
        {
            _roadState = new RoadStateTextures(stageInfo);
            if (stageInfo.Rubber is not null && stageInfo.RubberTexture is not null) AddChild(new RoadScatter(stageInfo, _roadState));
            if (!_stageVisual!.HasMeta(StageMaterials.RoadStateMeta))
            {
                _overlay = new RubberOverlay(stageInfo, _roadState);
                AddChild(_overlay);
            }
        }
        host.SetWeatherBase(look.Dry);
        AddChild(look);
        _weatherLook = look;
        _rain = new RainParticles();
        AddChild(_rain);
        _spray = new SprayView();
        AddChild(_spray);
        _skidMarks = new SkidMarkRenderer();
        AddChild(_skidMarks);

        VehicleInfo vehicle = host.Info.Vehicle;
        _steeringLockRad = vehicle.Dynamics.SteeringRatio * vehicle.Dynamics.MaxRoadWheelAngleRad;
        car.Bind(vehicle);
        AddChild(car);
        car.GlobalTransform = new Transform3D(
            new Basis(new Quaternion(vehicle.Spawn.Rotation.X, vehicle.Spawn.Rotation.Y, vehicle.Spawn.Rotation.Z, vehicle.Spawn.Rotation.W)),
            new Vector3(vehicle.Spawn.Position.X, vehicle.Spawn.Position.Y, vehicle.Spawn.Position.Z));

        foreach (OpponentVehicleView? opponent in _opponents)
            if (opponent is not null) AddChild(opponent);
        _spray.Bind(car, _opponents);

        _camera = new ChaseCamera(host.Commands) { Name = "ChaseCamera" };
        AddChild(_camera);
        if (_cloudField is not null) _postChain = new PostChain(_camera, _cloudField, look.Sun);
        if (RenderQualitySettings.Has(RenderFeature.FilmFinish)) AddChild(new FilmFinish());
        _hud = new MinimalHud { Name = "MinimalHud" };
        AddChild(_hud);
        _ffbPanel = new FfbTelemetryHud { Name = "FfbTelemetryHud" };
        AddChild(_ffbPanel);
        controls.PointerBlocked = () => _ffbPanel.HasOpenPanel;
        host.Settings.VehicleChanged += ApplyCameraSettings;

        // The wiper is built by VehicleView._Ready (car in the tree): the host asks for its specs when it starts, before the loop.
        host.Commands.SetAnchors(ReadAnchors());
        host.Start();
        ApplyCameraSettings();
        _hud.PresentInputs(0f, 0f, 0f, 0f, 0f, false);
        if (Replay is { } playback)
        {
            GD.Print($"Replay playback: {playback.Info.VehicleId} on {playback.Info.StageId} " +
                $"({playback.Info.StepCount} steps at {playback.Info.PhysicsHz} Hz, {playback.Info.Verdict})");
            _replayController = new ReplayController(host, playback);
            AddChild(_replayController);
        }
    }

    /// <summary>Mode d'affichage des réglages (jamais le plein écran exclusif) ; sans effet sans fenêtre.</summary>
    private static void ApplyDisplayMode()
    {
        if (DisplayServer.GetName() == "headless") return;
        DisplayServer.WindowSetMode(LegacySettingsImporter.Settings.DisplayMode == HostDisplayMode.Fullscreen
            ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    /// <summary>
    /// Démarrage sans menu : <c>--replay</c> (prioritaire), sinon la requête de <c>--session</c>, sinon la dernière partie
    /// (<see cref="SessionRequest.LoadLast"/>). La requête d'un rejeu ne sert qu'à nommer le fichier.
    /// </summary>
    private void ReadStartup()
    {
        string[] args = OS.GetCmdlineUserArgs();
        string? replayPath = ReplayLauncher.RequestedPath(args);
        SessionRequest? request = null;
        if (replayPath is null)
        {
            request = SessionRequest.TryFromCommandLine(args, out string? path) && path is not null
                ? SessionRequest.Load(path)
                : SessionRequest.LoadLast(GodotContentStore.Instance);
        }

        if (replayPath is not null) UseReplay(replayPath);
        else Use(request!);
    }

    private void UseReplay(string replayPath)
    {
        if (!ReplayLauncher.TryPrepare(replayPath, out ReplayPlayback? playback, out string error) || playback is null)
            throw new InvalidDataException(error);
        Replay = playback;
        VehiclePackagePath = playback.ManifestPath;
        StagePackageId = playback.StageId;
    }

    private void Use(SessionRequest request)
    {
        if (request.ReplayPath is { } replayPath)
        {
            UseReplay(replayPath);
            return;
        }

        _request = request;
        VehiclePackagePath = $"res://vehicles/{request.VehicleId}/vehicle.json";
        StagePackageId = request.StageId;
        FuelLoad = request.FuelLoadKg;
        DriverMass = request.DriverMassKg;
        RubberLevel = request.RubberLevel;
        Conditions = request.Conditions;
    }

    /// <summary>Entre dans la scène de course avec une requête de session (scripts, <c>SessionSetup</c>) ; rend le message d'erreur, vide si la scène est entrée.</summary>
    internal string EnterWithRequest(SceneTree tree, SessionRequest request)
    {
        try
        {
            Use(request);
            Prepare(ControlsHost.Get(tree.Root));
            Error result = tree.ChangeSceneToNode(this);
            if (result == Error.Ok) return "";
            Release();
            return $"Impossible de démarrer la partie ({result}).";
        }
        catch (Exception exception)
        {
            return exception.GetBaseException().Message;
        }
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
        host.Settings.VehicleChanged -= ApplyCameraSettings;
        _roadState?.Clear();
        if (_controls is not null) _controls.Game = null;
        host.Dispose();
    }

    /// <summary>Verification API (tools/godot/verify_imola_stage.gd): asks for a new attempt, as the reset command does.</summary>
    public void QueueReset() => _host?.Commands.Send(HostAction.ResetAttempt);

    public override void _Process(double delta)
    {
        if (_host is not { } host || _car is not { } car) return;
        PrepareFrame(host, car);
        _view.Version = 0; // stays 0 unless the host fills the view with a new interpolated frame
        host.Tick(delta, ref _view);
        _skidMarks?.Drain(host.Buffers.SkidPoints);
        if (_ffbPanel is { } ffbPanel)
        {
            host.Commands.SetTelemetryVisible(ffbPanel.HubVisible);
            if (_view.Version != 0) ffbPanel.PresentTelemetry(in _view, host.Buffers);
        }
        if (_roadState is { } roadState)
        {
            if (_view.Version != 0 && host.Info.Stage.WaterTexture is not null) roadState.RainDensity01 = _view.Weather.HudIntensityPercent / 100f;
            roadState.Present(in _view, host.Buffers, delta);
        }
        while (host.Events.TryDequeueEvent(out HostEvent hostEvent)) RunEvent(in hostEvent, car);
        if (_view.Health.Faulted != 0) _hud?.ShowFault(string.Empty, _view.Health.FaultTick);
        _replayController?.Present(in _view);
        if (_view.Version == 0) return;
        _weatherLook?.Present(in _view.Weather.Look);
        _windField.Present(in _view.Weather);
        _wakeField.Present(in _view, RenderQualitySettings.Has(RenderFeature.WindWake));
        _cloudField?.Present(_view.Weather.CloudCover01, delta, _windField.Direction, _windField.MeanMps);
        _reflectionProbes?.Present(_view.Weather.CloudCover01, _view.Weather.Rain01, _camera.GlobalPosition);
        _postChain?.Present(_view.Weather.Rain01, HeatHaze01(in _view.Weather));
        PresentInputs();

        if (_view.AttemptId != _presentedAttempt)
        {
            _presentedAttempt = _view.AttemptId;
            car.ResetPresentation();
            _spray?.Reset();
        }
        car.Present(in _view, delta);
        PresentOpponents();
        _spray?.Present(in _view, _camera.GlobalPosition, delta);
        _camera.Apply(in _view, car.GlobalTransform);

        ref readonly DashboardView dashboard = ref _view.Dashboard;
        car.PresentDashboard(in dashboard, Time.GetTicksUsec() / 1e6);
        _hud?.PresentFuel(in dashboard, host.Info.Vehicle.Dynamics.FuelDensityKgPerLiter);
        ref readonly TyresView tyres = ref _view.Tyres;
        car.PresentDisplay(new DashboardScreenData(dashboard, _view.Stage,
            (tyres.Presence & 1) != 0 ? tyres.TemperatureC : null, (tyres.Presence & (1 << 1)) != 0 ? tyres.PressureBar : null,
            (tyres.Presence & (1 << 2)) != 0 ? tyres.Wear01 : null, (tyres.Presence & (1 << 3)) != 0 ? tyres.BrakeDiscTemperatureC : null,
            (tyres.Presence & (1 << 4)) != 0 ? tyres.OptimalTemperatureC : null, (tyres.Presence & (1 << 5)) != 0 ? tyres.FlatSpotDepthMm : null),
            Time.GetTicksUsec() / 1e6, _camera.ShowsInterior);
        PresentRain(in _view.Weather, _view.WindscreenSprayKgPerM2PerS, car, delta);
        car.PresentMirrors(_camera.GlobalPosition, _camera.ShowsInterior && !_camera.IsLookingBack,
            car.InteriorCameraPosition is { } seatEye
                ? seatEye + new Vector3(0f, _camera.SeatUpMeters, -_camera.SeatForwardMeters) : null);
        PresentHud(delta);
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
            _opponents[i]?.Present(in opponent);
        }
    }

    /// <summary>Engine-side inputs of the host for the next frame: anchors and head motion of the vehicle model, free-camera input, listener.</summary>
    private void PrepareFrame(GameHost host, VehicleView car)
    {
        HostCommands commands = host.Commands;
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
        return new AnchorsCommand(CoordinateConverter.ToIsoPosition(car.HoodCameraPosition),
            car.InteriorCameraPosition is { } seat ? CoordinateConverter.ToIsoPosition(seat) : null,
            CoordinateConverter.ToIsoPosition(car.RearCameraPosition),
            mirrors is { } m ? CoordinateConverter.ToIsoPosition(m.Left) : null,
            mirrors is { } n ? CoordinateConverter.ToIsoPosition(n.Right) : null,
            CoordinateConverter.ToIsoPosition(car.HeadOffset), angles.X, angles.Z);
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
                switch ((HostAction)e.Action)
                {
                    case HostAction.ToggleTelemetryPanel: _ffbPanel?.ToggleHub(); break;
                    case HostAction.DashboardPageNext: car.StepDisplayPage(1); break;
                    case HostAction.DashboardPagePrevious: car.StepDisplayPage(-1); break;
                }
                break;
        }
    }

    private void OnCockpitMessage(string message) => _car?.NotifyDisplay(message, Time.GetTicksUsec() / 1e6);

    private void ApplyCameraSettings()
    {
        if (_host is not { } host || _car is not { } car) return;
        UserSettingsView settings = host.Settings.Vehicle;
        car.ViewMotionScale = settings.ViewMotionPercent / 100f;
        host.Settings.CenterMirrorAdjustable = car.HasCenterReflectionMirror;
        car.SetMirrorAdjustments(
            (settings.MirrorLeftCustom == true, settings.MirrorLeft.YawDegrees, settings.MirrorLeft.PitchDegrees),
            (settings.MirrorRightCustom == true, settings.MirrorRight.YawDegrees, settings.MirrorRight.PitchDegrees),
            (settings.MirrorCenterCustom == true, settings.MirrorCenter.YawDegrees, settings.MirrorCenter.PitchDegrees));
    }
}
