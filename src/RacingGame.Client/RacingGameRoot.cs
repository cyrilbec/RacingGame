using Godot;
using RacingGame.Client.Controls;
using RacingGame.Client.ControlsUi;
using RacingGame.Client.Gameplay;
using RacingGame.Client.Track;
using RacingGame.Client.Vehicle;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Dashboard;
using RacingGame.Session;
using RacingGame.Session.Driving;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;
using RacingGame.Audio;
using RacingGame.Audio.Fmod;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client;

/// <summary>Builds the driving scene and connects rendering, input, track query, and the vehicle solver.</summary>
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

    private PhysicsRunner? _runner;
    private SkidMarkRenderer? _skidMarks;
    private SkidMarkQueue? _skidMarkQueue;
    private VehicleView _car = null!;
    private ChaseCamera _camera = null!;
    private WeatherLook? _weatherLook;
    private RacingGame.Physics.Track.TrackWaterState? _water;
    private ReplayConditions _hudConditions;
    private RainParticles? _rain;
    private float? _forcedRain01;
    private Vector3 _lastCameraPosition;
    private bool _hasCameraPosition;
    private MinimalHud _hud = null!;
    private ControlsHost? _controls;
    private ForceFeedbackPanel? _ffbPanel;
    private ReplayController? _replayController;
    private string _vehicleId = "";
    private float _fuelDensityKgPerLiter = 0.745f;
    private RacingGame.Physics.Contracts.CockpitSpecs? _cockpitSpecs;
    private float _defaultFrontBrakePercent;
    private int _forwardGears;
    private float _steeringRatio = 1f;
    private float _steeringLockRad;
    private int? _engagedGear;
    private long _displayedAttempt = -1;
    private VehiclePresentationInterpolator _interpolator = new();
    private (VehicleConfiguration Configuration, VehicleSpecs Specs, VehicleView Car)? _preparedVehicle;

    private (StageSetup Setup, Node3D Visual)? _preparedStage;
    private AudioRuntime? _audio;
    private Vector3 _lastListenerPosition;
    private bool _hasListenerPosition;
    private AudioProfile _audioProfile = new();

    /// <summary>Fuel load chosen at the menu (kg); null keeps the manifest's default (half tank).</summary>
    public float? FuelLoadKg { get; set; }
    /// <summary>Driver mass chosen at the menu (kg); null keeps the manifest's driver.</summary>
    public float? DriverMassKg { get; set; }
    public float RubberLevel { get; set; }
    /// <summary>Weather, initial track water and tire compound chosen at the menu; a replay brings its own.</summary>
    internal ReplayConditions Conditions { get; set; } = ReplayConditions.Dry;
    private ReplayConditions ActiveConditions => Replay is { } replay ? ReplayConditionsCodec.Read(replay.File.Header) : Conditions;

    internal Error EnterWithPackages(SceneTree tree, string manifestPath, string stageId, float? fuelLoadKg = null, float? driverMassKg = null)
    {
        VehiclePackagePath = manifestPath;
        StagePackageId = stageId;
        FuelLoadKg = fuelLoadKg;
        DriverMassKg = driverMassKg;
        var stage = LoadStage();
        try
        {
            _preparedVehicle = LoadVehicle();
            _preparedStage = stage;
        }
        catch
        {
            stage.Visual.Free();
            throw;
        }

        Error result = tree.ChangeSceneToNode(this);
        if (result != Error.Ok)
        {
            _preparedVehicle?.Car.Free();
            stage.Visual.Free();
            _preparedVehicle = null;
            _preparedStage = null;
        }
        return result;
    }

    public override void _Ready()
    {
        RacingGame.Client.Assembly.LegacySettingsImporter.Run(); // migration des .cfg avant toute lecture de réglage
        (VehicleConfiguration Configuration, VehicleSpecs Specs, VehicleView Car) vehicle;
        (StageSetup Setup, Node3D Visual) preparedStage;
        try
        {
            preparedStage = _preparedStage ?? LoadStage();
            try
            {
                vehicle = _preparedVehicle ?? LoadVehicle();
            }
            catch
            {
                preparedStage.Visual.Free();
                throw;
            }
        }
        catch (Exception exception)
        {
            GD.PushError($"Cannot load stage or vehicle package: {exception.GetBaseException().Message}");
            GetTree().Quit(1);
            return;
        }

        _preparedVehicle = null;
        var (configuration, specs, car) = vehicle;
        _preparedStage = null;
        StageSetup stage = preparedStage.Setup;
        _controls = ControlsHost.Get(this);
        SimulationRate rate = Replay is { } replayRate ? new SimulationRate(replayRate.File.Header.PhysicsHz) : _controls.SimulationRate;
        ComposedSession composed;
        try
        {
            composed = SessionComposer.Compose(new(configuration, specs, stage, rate, Replay?.File,
                DriverCommandSource, SimulationFactory, _audioProfile.CabinVibration?.HighPassHz, RubberLevel,
                _controls.Cockpit.Current.DamageMode));
            GD.Print($"Vehicle solver: {composed.Solver.GetType().FullName}");
        }
        catch (Exception exception)
        {
            GD.PushError($"Cannot create the vehicle solver: {exception.GetBaseException().Message}");
            car.Free();
            preparedStage.Visual.Free();
            GetTree().Quit(1);
            return;
        }

        var (session, solver, spawn, staticSagMeters, driver, replaySource, _, _) = composed;
        IAudioBackend audioBackend;
        try
        {
            audioBackend = new FmodCoreAudioBackend(_audioProfile, StudioBankLocator.Load(_audioProfile, VehiclePackagePath),
                message => GD.PushWarning(message));
        }
        catch (Exception exception)
        {
            GD.PushWarning($"FMOD Core audio is unavailable; continuing silently: {exception.GetBaseException().Message}");
            audioBackend = new NullAudioBackend();
        }
        _audio = new AudioRuntime(audioBackend, _audioProfile);
        _interpolator = new(rate);
        _forwardGears = configuration.Gearbox.ForwardRatios.Count;
        PhysicsRunner runner = new() { Name = "PhysicsRunner" };
        session.ConfigureSkidMarks(new SkidMarkSettings());
        _skidMarkQueue = session.SkidMarks;
        runner.Configure(session, spawn);

        WeatherLook look = WorldEnvironmentBuilder.Add(this);
        AddChild(preparedStage.Visual);
        if (composed.Rubber is not null || composed.Water is not null) AddChild(new RubberOverlay(stage, composed.Rubber, composed.Water));
        look.Bind(composed.Water);
        _water = composed.Water;
        _hudConditions = ActiveConditions;
        AddChild(look);
        _weatherLook = look;
        _rain = new RainParticles();
        AddChild(_rain);
        _skidMarks = new SkidMarkRenderer();
        AddChild(_skidMarks);

        _steeringRatio = specs.SteeringRatio;
        _steeringLockRad = specs.SteeringRatio * specs.EffectiveMaximumRoadWheelAngleRadians;
        _car = car;
        _car.Bind(in specs, staticSagMeters);
        AddChild(_car);
        _car.GlobalTransform = new Transform3D(new Basis(CoordinateConverter.ToGodotRotation(spawn.Orientation)),
            CoordinateConverter.ToGodotPosition(spawn.PositionMeters));
        // The wiper is built by VehicleView._Ready: resolve its specs only once the car is in the tree (before the runner starts).
        if (_car.ResolveWiperSpecs() is { } wiperSpecs)
        {
            session.ConfigureWipers(wiperSpecs, _audioProfile.Wipers is not null);
            _audio.ConfigureWipers([wiperSpecs.MotorBodyMeters, .. wiperSpecs.Blades.Select(blade => blade.PivotBodyMeters)]);
        }

        _camera = new ChaseCamera { Name = "ChaseCamera" };
        AddChild(_camera);

        _hud = new MinimalHud { Name = "MinimalHud" };
        _hud.OptionsRequested += OpenControls;
        AddChild(_hud);
        _ffbPanel = new ForceFeedbackPanel { Name = "ForceFeedbackPanel" };
        _ffbPanel.Bind(_controls);
        AddChild(_ffbPanel);
        _runner = runner;
        // Force feedback stays off during a replay: nothing is driven, so the wheel must not receive the recorded car's torque.
        _controls.Attach(runner.Loop, driver, runner.QueueReset, _camera.ToggleView, _ffbPanel.ToggleHub,
            _ffbPanel.ToggleWheel, () => _displayedAttempt == runner.RequestedAttempt ? _engagedGear : null, _camera.ToggleFreeCamera,
            forceFeedback: Replay is null);
        _camera.Track = stage.Terrain;
        _camera.InputBlocked = () => _controls.IsEditing || _ffbPanel.HasOpenPanel;
        _camera.FreeCameraNotice += _hud.ShowNotice;
        if (Replay is null) _controls.InputHudUpdated += _hud.PresentInputs;
        _controls.Cockpit.VehicleId = _vehicleId;
        _controls.Cockpit.ConfigureCockpit(_cockpitSpecs, _defaultFrontBrakePercent);
        _controls.Cockpit.CockpitChanged += OnCockpitChanged;
        _controls.DashboardPageRequested += _car.StepDisplayPage;
        _controls.Cockpit.CameraSettingsChanged += ApplyCameraSettings;
        _controls.Cockpit.CameraFeedback += _hud.ShowNotice;
        ApplyCameraSettings();
        _hud.PresentInputs(0f, 0f, 0f, 0f, 0f, _controls.InputHudVisible);
        AddChild(runner);
        if (Replay is { } playback)
        {
            GD.Print($"Replay playback: {playback.File.Header.VehicleId} on {playback.File.Header.StageId} " +
                $"({playback.File.StepCount} steps at {playback.File.Header.PhysicsHz} Hz, {playback.Verdict.Kind})");
            _replayController = new ReplayController(runner.Loop, playback, runner.QueueReset, () => _controls.IsEditing, _hud.ShowNotice);
            AddChild(_replayController);
        }
    }

    public override void _ExitTree()
    {
        _audio?.Dispose();
        _audio = null;
        if (_controls is { } controls)
        {
            if (Replay is null) controls.InputHudUpdated -= _hud.PresentInputs;
            controls.Cockpit.CameraSettingsChanged -= ApplyCameraSettings;
            controls.Cockpit.CameraFeedback -= _hud.ShowNotice;
            _camera.FreeCameraNotice -= _hud.ShowNotice;
            controls.Cockpit.CockpitChanged -= OnCockpitChanged;
            if (_car is not null) controls.DashboardPageRequested -= _car.StepDisplayPage;
        }
        if (_runner is { } runner)
            _controls?.Detach(runner.Loop);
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
        if (_controls is not { IsEditing: false } controls) return;
        _ffbPanel?.ClosePanels();
        ControlsScreen.Open(this, controls, _forwardGears);
    }

    public override void _Process(double delta)
    {
        if (_runner is null) return;
        if (_skidMarkQueue is { } skidQueue) _skidMarks?.Drain(skidQueue);

        PublishedStep? newest = _runner.TryReadLatest(out PublishedStep step) ? step : null;
        Camera3D? activeCamera = GetViewport().GetCamera3D();
        if (_audio is { } audio)
        {
            float dt = float.IsFinite((float)delta) ? Math.Clamp((float)delta, 1f / 1000f, .25f) : 0f;
            AudioListener listener = new(NVector3.Zero, NVector3.UnitX, NVector3.UnitZ, NVector3.Zero);
            if (activeCamera is { } camera)
            {
                if (_camera.ConsumeListenerReset()) _hasListenerPosition = false;
                Vector3 cameraPosition = camera.GlobalPosition;
                Vector3 velocity = _hasListenerPosition && dt > 0f ? (cameraPosition - _lastListenerPosition) / dt : Vector3.Zero;
                _lastListenerPosition = cameraPosition;
                _hasListenerPosition = true;
                Basis basis = camera.GlobalBasis.Orthonormalized();
                listener = new AudioListener(CoordinateConverter.ToIsoPosition(cameraPosition), CoordinateConverter.ToIsoPosition(-basis.Z),
                    CoordinateConverter.ToIsoPosition(basis.Y), CoordinateConverter.ToIsoPosition(velocity));
            }
            try
            {
                audio.Update(newest, _runner.RequestedAttempt, _runner.Loop.AudioEvents, in listener, dt,
                    _runner.Loop.CabinVibration, _camera.ShowsInterior ? 1f : 0f, _runner.Loop.WiperAudio,
                    _forcedRain01 ?? _weatherLook?.Rain01 ?? 0f);
            }
            catch (Exception exception)
            {
                GD.PushWarning($"FMOD Core audio stopped; continuing silently: {exception.GetBaseException().Message}");
                audio.Dispose();
                _audio = new AudioRuntime(new NullAudioBackend(), _audioProfile);
            }
        }
        if (newest is { } latest)
        {
            _engagedGear = latest.Vehicle.State.Gear;
            _displayedAttempt = latest.Attempt;
        }
        _replayController?.Present(newest, _runner.RequestedAttempt, _controls?.InputHudVisible ?? true, _hud);
        // The presentation clock follows the simulation clock, so slow motion and fast forward stay smooth.
        double presentationDelta = delta * (_replayController?.TimeScale ?? 1d);
        if (!_interpolator.TrySample(_runner.RequestedAttempt, newest, presentationDelta, out InterpolatedPresentation presentation))
            return;

        if (presentation.AttemptChanged)
        {
            _car.ResetPresentation();
            _camera.ResetPresentation();
        }

        VehicleFrame frame = presentation.Vehicle;
        VehicleState state = frame.State;
        Transform3D pose = new(new Basis(CoordinateConverter.ToGodotRotation(state.Orientation)),
            CoordinateConverter.ToGodotPosition(state.PositionMeters));

        float appliedSteering = presentation.Latest.SteeringWheelAngleRad;
        _car.Present(in frame, in pose, appliedSteering, delta);
        DashboardSignals dashboard = frame.Presentation.Dashboard;
        StageStatus stage = presentation.Latest.Stage;
        dashboard.Set(DashboardSignal.StageState, stage.IsFinished ? 2f : stage.IsRunning ? 1f : 0f);
        if (stage.DeltaSeconds is { } lapDelta) dashboard.Set(DashboardSignal.LapDeltaSeconds, (float)lapDelta);
        _car.PresentDashboard(in dashboard, Time.GetTicksUsec() / 1e6);
        _hud.PresentFuel(in dashboard, _fuelDensityKgPerLiter);
        VehiclePresentation presented = frame.Presentation;
        _car.PresentDisplay(new DashboardScreenData(dashboard, stage, presented.TireTemperatureC, presented.TirePressureBar,
            presented.TireWear01, presented.BrakeDiscTemperatureC, presented.TireOptimalTemperatureC, presented.TireFlatSpotDepthMm),
            Time.GetTicksUsec() / 1e6, _camera.ShowsInterior);
        _camera.LookDirection = _controls?.LookDirection ?? 0;
        _camera.HeadOffset = _car.HeadOffset;
        _camera.HeadAngles = _car.HeadAngles;
        _camera.SideMirrors = _car.SideMirrorCenters;
        _camera.Present(in state, in pose, _car.HoodCameraPosition, _car.InteriorCameraPosition, _car.RearCameraPosition, delta);
        PresentRain(delta);
        _car.PresentMirrors(_camera.GlobalPosition, _camera.ShowsInterior && !_camera.IsLookingBack,
            _car.InteriorCameraPosition is { } seatEye
                ? seatEye + new Vector3(0f, _camera.Seat.UpMeters, -_camera.Seat.ForwardMeters) : null);
        string transmission = _controls?.ActiveProfile.Transmission switch
        {
            RacingGame.Controls.TransmissionMode.Sequential => "Séquentielle",
            RacingGame.Controls.TransmissionMode.HPattern => "Boîte en H",
            _ => "Automatique"
        };
        _hud.Present(in state, presentation.Latest.Stage, _runner.IsRunning, transmission,
            _controls?.GearDiagnostic, frame.Presentation.TireTemperatureC is { } tireTemps
                ? new Godot.Vector4(tireTemps.X, tireTemps.Y, tireTemps.Z, tireTemps.W) : null,
            frame.Presentation.TireWear01 is { } tireWear
                ? new Godot.Vector4(tireWear.X, tireWear.Y, tireWear.Z, tireWear.W) : null,
            frame.Presentation.HasTireSpatialCells ? frame.Presentation.TireCells : null,
            frame.Presentation.TireOptimalTemperatureC is { } temperatureWindow
                ? new Godot.Vector4(temperatureWindow.X, temperatureWindow.Y, temperatureWindow.Z, temperatureWindow.W) : null,
            frame.Presentation.ActiveAero, frame.Presentation.TireFlatSpotDepthMm is { } flatSpotMm
                ? new Godot.Vector4(flatSpotMm.X, flatSpotMm.Y, flatSpotMm.Z, flatSpotMm.W) : null);
        PresentWeatherHud(in state, presentation.Latest.SimulationTimeSeconds);
        for (int wheel = 0; wheel < 4; wheel++)
            _hud.PresentTireShape(wheel, _car.TryGetTireShape(wheel, out var tireShape, out var tireGeometry) ? tireShape : null, tireGeometry);
        float roadWheel = frame.Presentation.WheelSteeringAnglesRad is { } wheelAngles
            ? 0.5f * (wheelAngles.X + wheelAngles.Y) : appliedSteering / _steeringRatio;
        _hud.PresentSteering(appliedSteering, _steeringLockRad, roadWheel);
        _hud.PresentSuspensionHub(_controls?.SuspensionHubVisible ?? false, frame.Presentation, state.Orientation, delta);
    }

    /// <summary>HUD weather line: intensity, trend over 2 min, state of the track under the car and mounted compound; hidden without weather.</summary>
    private void PresentWeatherHud(in VehicleState state, double simulatedSeconds)
    {
        var timeline = _hudConditions.Weather;
        if (timeline is null || (timeline.IsDry && _water is null)) { _hud.PresentWeather(null); return; }
        float intensity = timeline.Evaluate(simulatedSeconds).Intensity;
        var level = RacingGame.Physics.Weather.TrackWaterLevel.Dry;
        if (_water is { Latest: { } snapshot } water)
        {
            var projection = water.Road.Project(new System.Numerics.Vector2(state.PositionMeters.X, state.PositionMeters.Y));
            if (snapshot.Layout.TryLocate(projection.Station, projection.Offset, out int s, out int l, out _, out _))
                level = RacingGame.Physics.Weather.RainHudStatus.Classify(
                    RacingGame.Physics.Weather.RainHudStatus.DepthFromR8(snapshot.R8[s * snapshot.Layout.LateralCells + l]),
                    water.Settings.WetnessReferenceMeters);
            else
                level = RacingGame.Physics.Weather.RainHudStatus.Classify(snapshot.OffRoadDepthMeters, water.Settings.WetnessReferenceMeters);
        }
        _hud.PresentWeather(MinimalHud.WeatherText(intensity, RacingGame.Physics.Weather.RainHudStatus.Trend(timeline, simulatedSeconds),
            level, _hudConditions.TireCompound));
    }

    /// <summary>Rain around the camera and water on the windscreen, from the smoothed intensity of the weather (nothing without weather).</summary>
    private void PresentRain(double delta)
    {
        float intensity = _forcedRain01 ?? _weatherLook?.Rain01 ?? 0f;
        _car.SetRainRate(RacingGame.Physics.Weather.RainIntensity.ToMillimetersPerHour(intensity * 100f));
        if (_rain is null) return;
        Vector3 position = _camera.GlobalPosition;
        Vector3 velocity = _hasCameraPosition && delta > 1e-4 ? (position - _lastCameraPosition) / (float)delta : Vector3.Zero;
        if (velocity.LengthSquared() > 150f * 150f) velocity = Vector3.Zero;
        _lastCameraPosition = position;
        _hasCameraPosition = true;
        var (carFromWorld, center, half) = _car.RainRejectBox();
        _rain.Present(position, velocity, intensity, carFromWorld, center, half);
    }

    /// <summary>Verification API for tools/verify_rain_render.gd: imposes the rain intensity (0 to 1), or null to follow the weather.</summary>
    public void SetRainForVerification(float intensity01) => _forcedRain01 = intensity01 < 0f ? null : intensity01;

    /// <summary>Verification API: state of the rain particles (visible, count, streak direction).</summary>
    public Godot.Collections.Dictionary RainState() => new()
    {
        ["raining"] = _rain?.Raining ?? false, ["particles"] = _rain?.ActiveParticles ?? 0, ["max"] = _rain?.MaxParticles ?? 0,
        ["intensity"] = _rain?.Intensity01 ?? 0f, ["direction"] = _rain?.StreakDirection ?? Vector3.Zero
    };

    private void OnCockpitChanged(string message) => _car.NotifyDisplay(message, Time.GetTicksUsec() / 1e6);

    private void ApplyCameraSettings()
    {
        if (_controls is null) return;
        RacingGame.Controls.VehicleUserSettings settings = _controls.Cockpit.Current;
        _camera.ApplySettings(settings);
        _car.ViewMotionScale = settings.ViewMotionPercent / 100f;
        _controls.Cockpit.CenterMirrorAdjustable = _car.HasCenterReflectionMirror;
        _car.SetMirrorAdjustments(
            (settings.MirrorLeftCustom == true, settings.MirrorLeft.YawDegrees, settings.MirrorLeft.PitchDegrees),
            (settings.MirrorRightCustom == true, settings.MirrorRight.YawDegrees, settings.MirrorRight.PitchDegrees),
            (settings.MirrorCenterCustom == true, settings.MirrorCenter.YawDegrees, settings.MirrorCenter.PitchDegrees));
    }

    private (StageSetup Setup, Node3D Visual) LoadStage()
    {
        string id = StagePackageId;
        if (string.IsNullOrEmpty(id))
            id = StageCatalog.Discover().FirstOrDefault().Id
                ?? throw new InvalidDataException("No stage package is available.");
        var (setup, visual) = StageCatalog.Load(id);
        ReplayConditions conditions = ActiveConditions;
        return conditions.IsDefault ? (setup, visual) : (setup.WithConditions(conditions.Weather, conditions.InitialWater, conditions.TireCompound), visual);
    }

    private (VehicleConfiguration Configuration, VehicleSpecs Specs, VehicleView Car) LoadVehicle()
    {
        LoadedVehicle loaded = VehicleAssembler.Load(VehiclePackagePath, FuelLoadKg, DriverMassKg, ActiveConditions.TireCompound);
        _audioProfile = loaded.Audio;
        _fuelDensityKgPerLiter = loaded.FuelDensityKgPerLiter;
        _vehicleId = loaded.VehicleId;
        _cockpitSpecs = loaded.Specs.Cockpit;
        _defaultFrontBrakePercent = loaded.Specs.DefaultFrontBrakeSharePercent;
        return (loaded.Configuration, loaded.Specs, loaded.Car);
    }
}
