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
    private VehicleView _car = null!;
    private ChaseCamera _camera = null!;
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
        VehicleSpawn spawn = stage.GetSpawn(in specs, out float staticSagMeters);
        // The replay starts from the recorded state, not the one the stage would compute today.
        if (Replay is { } replayed) spawn = replayed.File.Spawn;
        SimulationSetup setup = new(specs, stage.Terrain, stage.Terrain, PitLimitKph: stage.PitLimitKph);

        IVehicleSimulation solver;
        try
        {
            solver = SimulationFactory is { } createSolver
                ? createSolver(setup) ?? throw new InvalidOperationException("The simulation factory returned no solver.")
                : new VehicleSimulator(setup);
            GD.Print($"Vehicle solver: {solver.GetType().FullName}");
        }
        catch (Exception exception)
        {
            GD.PushError($"Cannot create the vehicle solver: {exception.GetBaseException().Message}");
            car.Free();
            preparedStage.Visual.Free();
            GetTree().Quit(1);
            return;
        }

        _controls = ControlsHost.Get(this);
        IAudioBackend audioBackend;
        try
        {
            audioBackend = new FmodCoreAudioBackend(_audioProfile, LoadStudioBank(),
                message => GD.PushWarning(message));
        }
        catch (Exception exception)
        {
            GD.PushWarning($"FMOD Core audio is unavailable; continuing silently: {exception.GetBaseException().Message}");
            audioBackend = new NullAudioBackend();
        }
        _audio = new AudioRuntime(audioBackend, _audioProfile);
        SimulationRate rate = Replay is { } replayRate ? new SimulationRate(replayRate.File.Header.PhysicsHz) : _controls.SimulationRate;
        _interpolator = new(rate);
        _forwardGears = configuration.Gearbox.ForwardRatios.Count;
        ReplaySource? replaySource = Replay is { } replayFile ? new(replayFile.File) : null;
        ConfiguredDriver? driver = DriverCommandSource is null && replaySource is null ? new(configuration) : null;
        PhysicsSession session = new(solver, replaySource ?? DriverCommandSource ?? driver!, stage.Course, stage.Terrain, rate);
        PhysicsRunner runner = new() { Name = "PhysicsRunner" };
        if (_audioProfile.CabinVibration is { } vibration) session.ConfigureCabinVibration(vibration.HighPassHz);
        runner.Configure(session, spawn);

        AddWorldEnvironment();
        AddChild(preparedStage.Visual);

        _steeringRatio = specs.SteeringRatio;
        _steeringLockRad = specs.SteeringRatio * specs.EffectiveMaximumRoadWheelAngleRadians;
        _car = car;
        _car.Bind(in specs, staticSagMeters, stage.Terrain);
        AddChild(_car);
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
        _controls.VehicleId = _vehicleId;
        _controls.ConfigureCockpit(_cockpitSpecs, _defaultFrontBrakePercent);
        _controls.CockpitChanged += OnCockpitChanged;
        _controls.DashboardPageRequested += _car.StepDisplayPage;
        _controls.CameraSettingsChanged += ApplyCameraSettings;
        _controls.CameraFeedback += _hud.ShowNotice;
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
            controls.CameraSettingsChanged -= ApplyCameraSettings;
            controls.CameraFeedback -= _hud.ShowNotice;
            _camera.FreeCameraNotice -= _hud.ShowNotice;
            controls.CockpitChanged -= OnCockpitChanged;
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
                listener = new AudioListener(ToIsoNumerics(cameraPosition), ToIsoNumerics(-basis.Z),
                    ToIsoNumerics(basis.Y), ToIsoNumerics(velocity));
            }
            try
            {
                audio.Update(newest, _runner.RequestedAttempt, _runner.Loop.AudioEvents, in listener, dt,
                    _runner.Loop.CabinVibration, _camera.ShowsInterior ? 1f : 0f, _runner.Loop.WiperAudio);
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
            presented.TireWear01, presented.BrakeDiscTemperatureC, presented.TireOptimalTemperatureC),
            Time.GetTicksUsec() / 1e6, _camera.ShowsInterior);
        _camera.LookDirection = _controls?.LookDirection ?? 0;
        _camera.HeadOffset = _car.HeadOffset;
        _camera.HeadAngles = _car.HeadAngles;
        _camera.SideMirrors = _car.SideMirrorCenters;
        _camera.Present(in state, in pose, _car.HoodCameraPosition, _car.InteriorCameraPosition, _car.RearCameraPosition, delta);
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
            frame.Presentation.ActiveAero);
        for (int wheel = 0; wheel < 4; wheel++)
            _hud.PresentTireShape(wheel, _car.TryGetTireShape(wheel, out var tireShape, out var tireGeometry) ? tireShape : null, tireGeometry);
        float roadWheel = frame.Presentation.WheelSteeringAnglesRad is { } wheelAngles
            ? 0.5f * (wheelAngles.X + wheelAngles.Y) : appliedSteering / _steeringRatio;
        _hud.PresentSteering(appliedSteering, _steeringLockRad, roadWheel);
    }

    private void OnCockpitChanged(string message) => _car.NotifyDisplay(message, Time.GetTicksUsec() / 1e6);

    private void ApplyCameraSettings()
    {
        if (_controls is null) return;
        RacingGame.Controls.VehicleUserSettings settings = _controls.CurrentVehicleSettings;
        _camera.InteriorFovDegrees = settings.InteriorFovDegrees;
        _camera.Seat = settings.Seat;
        _car.ViewMotionScale = settings.ViewMotionPercent / 100f;
        _controls.CenterMirrorAdjustable = _car.HasCenterReflectionMirror;
        _car.SetMirrorAdjustments(
            (settings.MirrorLeftCustom == true, settings.MirrorLeft.YawDegrees, settings.MirrorLeft.PitchDegrees),
            (settings.MirrorRightCustom == true, settings.MirrorRight.YawDegrees, settings.MirrorRight.PitchDegrees),
            (settings.MirrorCenterCustom == true, settings.MirrorCenter.YawDegrees, settings.MirrorCenter.PitchDegrees));
    }

    /// <summary>Locates the vehicle Studio bank: a real file when it exists on disk (streamed), else its bytes (PCK export).</summary>
    private StudioBankSource? LoadStudioBank()
    {
        if (_audioProfile.BankPath is not { } relative) return null;
        try
        {
            string directory = VehiclePackagePath[..(VehiclePackagePath.LastIndexOf('/') + 1)];
            List<StudioBankSource> masters = new();
            foreach (string master in _audioProfile.StudioMasterBanks ?? Array.Empty<string>())
                if (ResolveBank(directory + master) is { } m) masters.Add(m);
                else GD.PushWarning($"Studio master bank '{master}' not found; continuing without it.");
            if (ResolveBank(directory + relative) is { } source) return source with { Masters = masters };
            GD.PushWarning($"Studio bank '{directory + relative}' not found; no engine sound.");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"Studio bank unavailable; no engine sound: {exception.GetBaseException().Message}");
        }
        return null;
    }

    private static StudioBankSource? ResolveBank(string path)
    {
        string disk = ProjectSettings.GlobalizePath(path);
        if (System.IO.File.Exists(disk)) return new StudioBankSource(disk, null);
        byte[] bytes = Godot.FileAccess.GetFileAsBytes(path);
        return bytes.Length > 0 ? new StudioBankSource(null, bytes) : null;
    }

    private static NVector3 ToIsoNumerics(Vector3 value)
    {
        NVector3 iso = CoordinateConverter.ToIsoPosition(value);
        return iso;
    }

    private (StageSetup Setup, Node3D Visual) LoadStage()
    {
        string id = StagePackageId;
        if (string.IsNullOrEmpty(id))
            id = StageCatalog.Discover().FirstOrDefault().Id
                ?? throw new InvalidDataException("No stage package is available.");
        return StageCatalog.Load(id);
    }

    private (VehicleConfiguration Configuration, VehicleSpecs Specs, VehicleView Car) LoadVehicle()
    {
        var (definition, model) = VehiclePackageLoader.Load(VehiclePackagePath);
        _audioProfile = AudioProfile.FromVehicle(definition.Audio) with
        {
            IdleRpm = definition.Physics.Engine.IdleRpm,
            RedlineRpm = definition.Physics.Engine.RedlineRpm
        };
        VehicleSpecs specs = definition.Physics.ToVehicleSpecs(FuelLoadKg, DriverMassKg);
        _fuelDensityKgPerLiter = definition.Physics.Fuel?.DensityKgPerLiter ?? 0.745f;
        _vehicleId = definition.Id;
        VehicleView car = new() { Name = "Vehicle" };
        try
        {
            car.ConfigureVisual(definition.Visual, VehiclePackagePath.GetBaseDir());
            car.SetModel(model, definition.Visual.ImportedWheelRadiusMeters);
            car.ConfigureDashboard(definition.DashboardLights);
            _cockpitSpecs = specs.Cockpit;
            float frontBrake = specs.FrontBrakeTorqueNm ?? 760f, rearBrake = specs.RearBrakeTorqueNm ?? 560f;
            _defaultFrontBrakePercent = frontBrake / (frontBrake + rearBrake) * 100f;
            car.ConfigureDisplay(definition.DashboardDisplay, new DashboardScreenLimits(
                specs.EngineIdleRpm, specs.EngineRedlineRpm,
                specs.EngineThermal?.WaterAlarmC ?? 112f, specs.EngineThermal?.OilAlarmC ?? 145f,
                specs.FuelCapacityKg, _fuelDensityKgPerLiter, specs.PitLimiter?.SpeedLimitKph ?? 60f,
                [.. specs.Cockpit?.EngineMaps?.Select(map => map.Name) ?? []]), definition.LapTimerDisplay);
            return (definition.Physics, specs, car);
        }
        catch
        {
            car.Free();
            throw;
        }
    }

    private void AddWorldEnvironment()
    {
        const string skyPath = "res://assets/sky/kloofendal_48d_partly_cloudy_puresky_4k.hdr";
        Texture2D? panorama = ResourceLoader.Exists(skyPath) ? ResourceLoader.Load<Texture2D>(skyPath) : null;
        Material skyMaterial = panorama is not null
            ? new PanoramaSkyMaterial { Panorama = panorama }
            : new ProceduralSkyMaterial
            {
                SkyTopColor = new Color(0.19f, 0.33f, 0.51f),
                SkyHorizonColor = new Color(0.79f, 0.73f, 0.68f),
                GroundBottomColor = new Color(0.12f, 0.14f, 0.12f),
                GroundHorizonColor = new Color(0.46f, 0.43f, 0.37f),
                SunAngleMax = 16f,
                UseDebanding = true
            };
        Godot.Environment environment = new()
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMaterial },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.55f,
            AmbientLightColor = new Color(0.78f, 0.79f, 0.75f),
            AmbientLightEnergy = 0.94f,
            FogEnabled = true,
            FogLightColor = new Color(0.55f, 0.66f, 0.80f),
            FogDensity = 0.00053f,
            FogSunScatter = 0.12f,
            FogAerialPerspective = 0.33f,
            FogSkyAffect = 0.22f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            SsaoEnabled = true,
            SsaoRadius = 1.0f,
            SsaoIntensity = 0.85f,
            GlowEnabled = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0f,
            GlowHdrThreshold = 1.2f,
            SsrEnabled = true,
            SsrMaxSteps = 64,
            SsrFadeIn = 0.15f,
            SsrFadeOut = 2.0f,
            SsilEnabled = true,
            SsilIntensity = 0.6f,
            SsaoPower = 1.0f,
            SsaoLightAffect = 0.08f
        };
        WorldEnvironment world = new() { Name = "WorldEnvironment", Environment = environment };
        AddChild(world);

        DirectionalLight3D sun = new()
        {
            Name = "Sun",
            Rotation = new Vector3(Mathf.DegToRad(-18f), Mathf.DegToRad(68f), 0f),
            LightColor = new Color(1f, 0.86f, 0.68f),
            LightEnergy = 1.4f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 325f,
            DirectionalShadowSplit1 = 0.06f,
            DirectionalShadowSplit2 = 0.2f,
            DirectionalShadowSplit3 = 0.5f,
            ShadowBlur = 0.8f
        };
        if (panorama is not null)
        {
            // Aligne la lumière sur le soleil du panorama (u = fraction horizontale, élévation en degrés).
            float azimuth = (SkySunU - 0.5f) * Mathf.Tau;
            float elevation = Mathf.DegToRad(SkySunElevationDegrees);
            Vector3 towardSun = new(
                Mathf.Sin(azimuth) * Mathf.Cos(elevation),
                Mathf.Sin(elevation),
                -Mathf.Cos(azimuth) * Mathf.Cos(elevation));
            sun.Basis = Basis.LookingAt(-towardSun, Vector3.Up);
        }
        AddChild(sun);
    }

    // Soleil du panorama kloofendal_48d (CC0, Poly Haven) : position mesurée sur l'image.
    private const float SkySunU = 0.595f;
    private const float SkySunElevationDegrees = 48f;
}
