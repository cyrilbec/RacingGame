using Godot;
using RacingGame.Audio.Fmod;
using RacingGame.Client.Assembly;
using RacingGame.Client.Controls;
using RacingGame.Client.ControlsUi;
using RacingGame.Client.Gameplay;
using RacingGame.Client.Track;
using RacingGame.Client.Vehicle;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Session;
using RacingGame.Session.Driving;
using RacingGame.Session.Replay;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client;

/// <summary>
/// Builds the driving scene around a <see cref="GameHost"/> (data, solver, audio, commands, threads) and applies its
/// <see cref="FrameView"/> and <see cref="HostBuffers"/> to the Godot nodes.
/// </summary>
public partial class RacingGameRoot : Node3D
{
    [Export(PropertyHint.File, "*.json")] public string VehiclePackagePath { get; set; } = "";
    [Export] public string StagePackageId { get; set; } = "";

    public Func<SimulationSetup, IVehicleSimulation>? SimulationFactory { get; set; }
    public IDriverCommandSource? DriverCommandSource { get; set; }
    /// <summary>
    /// Replay to play back instead of driving: the vehicle, stage, frequency and initial state come from the file and its
    /// commands replace the devices (see <see cref="ReplayController"/>). Set before <see cref="EnterWithPackages"/>.
    /// </summary>
    internal ReplayPlayback? Replay { get; set; }

    /// <summary>Fuel load chosen at the menu (kg); null keeps the manifest's default (half tank).</summary>
    public float? FuelLoadKg { get; set; }
    /// <summary>Driver mass chosen at the menu (kg); null keeps the manifest's driver.</summary>
    public float? DriverMassKg { get; set; }
    public float RubberLevel { get; set; }
    /// <summary>Weather, initial track water and tire compound chosen at the menu; a replay brings its own.</summary>
    internal ReplayConditions Conditions { get; set; } = ReplayConditions.Dry;

    private GameHost? _host;
    private ControlsHost? _controls;
    private FrameView _view;
    private VehicleView? _car;
    private Node3D? _stageVisual;
    private ChaseCamera _camera = null!;
    private uint _presentedAttempt;
    private MinimalHud _hud = null!;
    private ForceFeedbackPanel? _ffbPanel;
    private ReplayController? _replayController;
    private SkidMarkRenderer? _skidMarks;
    private RubberOverlay? _overlay;
    private WeatherLook? _weatherLook;
    private RainParticles? _rain;
    private Vector3 _lastCameraPosition;
    private bool _hasCameraPosition;
    private float _steeringLockRad;

    internal Error EnterWithPackages(SceneTree tree, string manifestPath, string stageId, float? fuelLoadKg = null, float? driverMassKg = null)
    {
        VehiclePackagePath = manifestPath;
        StagePackageId = stageId;
        FuelLoadKg = fuelLoadKg;
        DriverMassKg = driverMassKg;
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
        _host = GameHost.Create(new HostOptions
        {
            Content = GodotContentStore.Instance,
            VehicleId = VehiclePackagePath.GetBaseDir().GetFile(),
            StageId = StagePackageId,
            Controls = controls.Service,
            AudioBackendContextFactory = context => new FmodCoreAudioBackend(context.Profile, context.Banks, context.Warn),
            DriverOverride = DriverCommandSource,
            SimulationFactory = SimulationFactory,
            ReplayPath = Replay?.FilePath,
            ReplayStartsPaused = Replay?.Verdict.Kind == ReplayVerdictKind.Avertissement,
            FuelLoadKg = FuelLoadKg,
            DriverMassKg = DriverMassKg,
            RubberLevel = RubberLevel,
            Conditions = Conditions,
            WiperSpecsProvider = () => _car?.ResolveWiperSpecs(),
            Log = Log
        });
        try
        {
            _host.Compose();
            _stageVisual = StageCatalog.LoadVisual(_host.Info.Stage.Id);
            _car = VehicleAssembler.CreateView(VehiclePackagePath, _host.Info.Vehicle, _host);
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
        if (_stageVisual is { } stage && !stage.IsInsideTree()) stage.Free();
        _car = null;
        _stageVisual = null;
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
            if (_host is null) Prepare(ControlsHost.Get(this));
        }
        catch (Exception exception)
        {
            GD.PushError($"Cannot load stage or vehicle package: {exception.GetBaseException().Message}");
            GetTree().Quit(1);
            return;
        }

        GameHost host = _host!;
        VehicleView car = _car!;
        ControlsHost controls = _controls!;
        WeatherLook look = WorldEnvironmentBuilder.Add(this);
        AddChild(_stageVisual!);
        StageInfo stageInfo = host.Info.Stage;
        if (stageInfo.Rubber is not null || stageInfo.Water is not null)
        {
            _overlay = new RubberOverlay(stageInfo);
            AddChild(_overlay);
        }
        host.SetWeatherBase(look.Dry);
        AddChild(look);
        _weatherLook = look;
        _rain = new RainParticles();
        AddChild(_rain);
        _skidMarks = new SkidMarkRenderer();
        AddChild(_skidMarks);

        VehicleInfo vehicle = host.Info.Vehicle;
        _steeringLockRad = vehicle.Dynamics.SteeringRatio * vehicle.Dynamics.MaxRoadWheelAngleRad;
        car.Bind(vehicle);
        AddChild(car);
        car.GlobalTransform = new Transform3D(
            new Basis(new Quaternion(vehicle.Spawn.Rotation.X, vehicle.Spawn.Rotation.Y, vehicle.Spawn.Rotation.Z, vehicle.Spawn.Rotation.W)),
            new Vector3(vehicle.Spawn.Position.X, vehicle.Spawn.Position.Y, vehicle.Spawn.Position.Z));

        _camera = new ChaseCamera(host.Commands) { Name = "ChaseCamera" };
        AddChild(_camera);
        _hud = new MinimalHud { Name = "MinimalHud" };
        _hud.OptionsRequested += OpenControls;
        AddChild(_hud);
        _ffbPanel = new ForceFeedbackPanel { Name = "ForceFeedbackPanel" };
        _ffbPanel.Bind(controls);
        AddChild(_ffbPanel);
        _camera.InputBlocked = () => controls.IsEditing || _ffbPanel.HasOpenPanel;
        host.Controls.Cockpit.CameraSettingsChanged += ApplyCameraSettings;

        // The wiper is built by VehicleView._Ready (car in the tree): the host asks for its specs when it starts, before the loop.
        host.Commands.SetAnchors(ReadAnchors());
        host.Start();
        ApplyCameraSettings();
        _hud.PresentInputs(0f, 0f, 0f, 0f, 0f, controls.Service.InputHudVisible);
        if (Replay is { } playback)
        {
            GD.Print($"Replay playback: {playback.File.Header.VehicleId} on {playback.File.Header.StageId} " +
                $"({playback.File.StepCount} steps at {playback.File.Header.PhysicsHz} Hz, {playback.Verdict.Kind})");
            _replayController = new ReplayController(host, playback);
            AddChild(_replayController);
        }
    }

    public override void _ExitTree()
    {
        if (_host is not { } host) return;
        host.Controls.Cockpit.CameraSettingsChanged -= ApplyCameraSettings;
        host.Dispose();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_controls is not { IsEditing: false } ||
            @event is not InputEventKey { PhysicalKeycode: Key.Escape, Pressed: true, Echo: false })
            return;
        if (_ffbPanel is { HasOpenPanel: true }) _ffbPanel.ClosePanels();
        else OpenControls();
        GetViewport().SetInputAsHandled();
    }

    private void OpenControls()
    {
        if (_controls is not { IsEditing: false } controls || _host is null) return;
        _ffbPanel?.ClosePanels();
        ControlsScreen.Open(this, controls, _host.Info.Vehicle.Dynamics.ForwardGearCount, _host.Commands.Send);
    }

    /// <summary>Verification API (tools/verify_imola_stage.gd): asks for a new attempt, as the reset command does.</summary>
    public void QueueReset() => _host?.Commands.Send(HostAction.ResetAttempt);

    public override void _Process(double delta)
    {
        if (_host is not { } host || _car is not { } car) return;
        PrepareFrame(host, car);
        _view.Version = 0; // stays 0 unless the host fills the view with a new interpolated frame
        host.Tick(delta, ref _view);
        _skidMarks?.Drain(host.Buffers.SkidPoints);
        if (_overlay is { } overlay)
        {
            if (_view.Version != 0 && host.Info.Stage.WaterTexture is not null) overlay.RainDensity01 = _view.Weather.HudIntensityPercent / 100f;
            overlay.Present(in _view, host.Buffers, delta);
        }
        while (host.Events.TryDequeueEvent(out HostEvent hostEvent)) RunEvent(in hostEvent, car);
        _replayController?.Present(in _view);
        if (_view.Version == 0) return;
        _weatherLook?.Present(in _view.Weather.Look);
        PresentInputs();

        if (_view.AttemptId != _presentedAttempt)
        {
            _presentedAttempt = _view.AttemptId;
            car.ResetPresentation();
        }
        car.Present(in _view, delta);
        _camera.Apply(in _view, car.GlobalTransform);

        ref readonly DashboardView dashboard = ref _view.Dashboard;
        car.PresentDashboard(in dashboard, Time.GetTicksUsec() / 1e6);
        _hud.PresentFuel(in dashboard, host.Info.Vehicle.Dynamics.FuelDensityKgPerLiter);
        ref readonly TyresView tyres = ref _view.Tyres;
        car.PresentDisplay(new DashboardScreenData(dashboard, _view.Stage,
            (tyres.Presence & 1) != 0 ? tyres.TemperatureC : null, (tyres.Presence & (1 << 1)) != 0 ? tyres.PressureBar : null,
            (tyres.Presence & (1 << 2)) != 0 ? tyres.Wear01 : null, (tyres.Presence & (1 << 3)) != 0 ? tyres.BrakeDiscTemperatureC : null,
            (tyres.Presence & (1 << 4)) != 0 ? tyres.OptimalTemperatureC : null, (tyres.Presence & (1 << 5)) != 0 ? tyres.FlatSpotDepthMm : null),
            Time.GetTicksUsec() / 1e6, _camera.ShowsInterior);
        PresentRain(in _view.Weather, car, delta);
        car.PresentMirrors(_camera.GlobalPosition, _camera.ShowsInterior && !_camera.IsLookingBack,
            car.InteriorCameraPosition is { } seatEye
                ? seatEye + new Vector3(0f, _camera.SeatUpMeters, -_camera.SeatForwardMeters) : null);
        PresentHud(delta);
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
            case HostEventKind.Notice: _hud?.ShowNotice(e.Text.Text()); break;
            case HostEventKind.Cockpit: OnCockpitMessage(e.Text.Text()); break;
            case HostEventKind.Action:
                switch ((HostAction)e.Action)
                {
                    case HostAction.ToggleTelemetryPanel: _ffbPanel?.ToggleHub(); break;
                    case HostAction.ToggleFfbPanel: _ffbPanel?.ToggleWheel(); break;
                    case HostAction.DashboardPageNext: car.StepDisplayPage(1); break;
                    case HostAction.DashboardPagePrevious: car.StepDisplayPage(-1); break;
                }
                break;
        }
    }

    private void OnCockpitMessage(string message) => _car?.NotifyDisplay(message, Time.GetTicksUsec() / 1e6);

    private void ApplyCameraSettings()
    {
        if (_controls is null || _car is not { } car) return;
        RacingGame.Controls.VehicleUserSettings settings = _controls.Cockpit.Current;
        car.ViewMotionScale = settings.ViewMotionPercent / 100f;
        _controls.Cockpit.CenterMirrorAdjustable = car.HasCenterReflectionMirror;
        car.SetMirrorAdjustments(
            (settings.MirrorLeftCustom == true, settings.MirrorLeft.YawDegrees, settings.MirrorLeft.PitchDegrees),
            (settings.MirrorRightCustom == true, settings.MirrorRight.YawDegrees, settings.MirrorRight.PitchDegrees),
            (settings.MirrorCenterCustom == true, settings.MirrorCenter.YawDegrees, settings.MirrorCenter.PitchDegrees));
    }
}
