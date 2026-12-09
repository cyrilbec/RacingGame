using RacingGame.Client.Godot.Assembly;
using Godot;
using RacingGame.Host;
using RacingGame.Host.Presentation;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Animates a vehicle package's model from interpolated physics snapshots.</summary>
public partial class VehicleView : Node3D
{
    private static readonly string[] WheelNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];
    private VehicleDynamicsInfo _specs = null!;
    private VehicleInfo _info = null!;
    private Node3D _model = null!;
    private Node3D[] _wheelNodes = [];
    private float _importedWheelRadiusMeters, _importedFrontWheelRadiusMeters;
    private float _modelWheelbaseMeters;
    private float _modelTrackMeters;
    private Vector3 _modelAxleMidpoint;
    private float _staticSagMeters;
    private NVector3 _appliedCenterOfMass;
    private Vector3 _startModelPosition;
    private VehicleMirrors? _mirrors;
    private VehicleWiper? _wiper;
    private WindscreenRain? _windscreen;
    private VehicleWindowNet? _windowNet;
    private VehicleKeychain? _keychain;
    private bool _keychainEnabled;
    private string? _keychainModelPath;
    private VisualNodesInfo? _visualNodes;
    private WipersInfo? _wipersConfiguration;
    private bool _centerMirrorIsCamera;
    private (float Yaw, float Pitch) _centerMirrorAim;
    private TireDeformationInfo? _tireDeformationConfiguration;
    private string? _packageDirectory;
    private VehicleTireDeformation? _tireDeformation;
    private TireHostLink? _tireHost;
    private IGameSession? _session;
    private Func<NVector3, float, SoftPartsView>? _settleSoftParts;
    private VehicleTireEmissions? _tireEmissions;
    private readonly VehicleDriverMotion _driverMotion = new();
    // Visual effects driven by the presented frame; see IVehicleVisualExtension. The typed fields above keep a handle
    // on each one for the verification API and the report of disabled features.
    private readonly List<IVehicleVisualExtension> _extensions = [];
    private Vector3? _startInteriorCamera;
    private WheelView[] _wheels = [];
    private readonly List<StandardMaterial3D> _brakeLamps = [];
    private readonly List<OmniLight3D> _brakeLights = [];
    private readonly List<SpotLight3D> _legacyHeadlights = [];
    private VehicleLamps? _lamps;
    private MeshInstance3D? _backfireFlame;
    private ExhaustHaze? _exhaustHaze;
    private OmniLight3D? _backfireLight;
    private float _backfireRemaining;

    private IReadOnlyList<string> _dashboardLightNodes = [];
    private VehicleDashboardLights? _dashboardLights;
    private DashboardDisplayInfo? _displayConfiguration;
    private DashboardScreenLimits? _displayLimits;
    private VehicleDashboardDisplay? _display;
    private DashboardDisplayInfo? _timerConfiguration;
    private VehicleDashboardDisplay? _timer;
    private Node3D? _steeringWheel;
    private Node3D? _driverEye;
    private Node3D? _hoodEye;
    private CabinLightingInfo? _cabinLighting;
    private RainLightInfo? _rainLightConfiguration;
    private readonly List<StandardMaterial3D> _rainLamps = [];
    private double _rainLightClock;
    private ReflectionProbe? _cabinProbe;
    private ReflectionProbe? _bodyProbe;
    private Basis _steeringWheelRest = Basis.Identity;

    /// <summary>Camera at the rear edge of the body, in the vehicle frame; looks backwards for the look-behind command.</summary>
    internal Vector3 RearCameraPosition { get; private set; }

    internal VehicleMirrors? Mirrors => _mirrors;

    /// <summary>User intensity of the driver's motion (0 off, 1 nominal): scales the head of the interior view and the harness.</summary>
    internal float ViewMotionScale { get; set; } = 1f;
    /// <summary>Head displacement in the vehicle frame (X right, Y up, Z back), already scaled by the user's intensity, published by the host (m).</summary>
    internal Vector3 HeadOffset => ToGodot(_driverMotion.HeadOffsetMeters);
    /// <summary>Head pitch (positive looks down), yaw and roll (positive leans left), scaled by the user's intensity, published by the host (rad).</summary>
    internal Vector3 HeadAngles => ToGodot(_driverMotion.HeadAnglesRad);

    private static Vector3 ToGodot(NVector3 v) => new(v.X, v.Y, v.Z);
    private static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);

    internal void SetModel(PackedScene scene, float importedWheelRadiusMeters, float importedFrontWheelRadiusMeters)
    {
        Node instance = scene.Instantiate();
        try
        {
            if (instance is not Node3D model)
                throw new InvalidDataException("The vehicle model must have a Node3D root.");
            Node3D[] wheels = WheelNames.Select(name =>
                model.GetNodeOrNull<Node3D>(name) ??
                throw new InvalidDataException($"The vehicle model needs a Node3D named '{name}' directly under its root.")).ToArray();

            Vector3 front = (wheels[0].Position + wheels[1].Position) * 0.5f;
            Vector3 rear = (wheels[2].Position + wheels[3].Position) * 0.5f;
            float frontTrack = wheels[1].Position.X - wheels[0].Position.X;
            float rearTrack = wheels[3].Position.X - wheels[2].Position.X;
            float wheelbase = rear.Z - front.Z;
            if (!front.IsFinite() || !rear.IsFinite() || !(frontTrack > 0.001f && rearTrack > 0.001f && wheelbase > 0.001f))
                throw new InvalidDataException("Wheel pivots must span a positive track and wheelbase, with +X right and -Z forward.");

            _model = model;
            _steeringWheel = model.GetNodeOrNull<Node3D>("SteeringWheel");
            _driverEye = model.GetNodeOrNull<Node3D>("DriverEye");
            _hoodEye = model.GetNodeOrNull<Node3D>("HoodCamera");
            _wheelNodes = wheels;
            _modelTrackMeters = (frontTrack + rearTrack) * 0.5f;
            _modelWheelbaseMeters = wheelbase;
            _modelAxleMidpoint = new Vector3((front.X + rear.X) * 0.5f, 0f, (front.Z + rear.Z) * 0.5f);
            _importedWheelRadiusMeters = importedWheelRadiusMeters;
            _importedFrontWheelRadiusMeters = importedFrontWheelRadiusMeters;
            AddChild(model);
        }
        catch
        {
            instance.Free();
            throw;
        }
    }

    /// <summary>
    /// Applies <c>visual.nodes</c>, <c>visual.centerMirrorMode</c> and <c>visual.keychain</c> of the published vehicle info (the plush is off unless the section names a model);
    /// <paramref name="packageDirectory"/> is the res:// folder of the package. Call before <see cref="SetModel"/>.
    /// </summary>
    /// <summary>Link to the host for the tire deformation (measured geometry, shape imposed by the verification tools). Call before <see cref="SetModel"/>.</summary>
    internal void ConfigureTireHost(TireHostLink? host) => _tireHost = host;

    /// <summary>Host command that settles the driver's body for the verification tools (<c>IGameSession.SettleSoftParts</c>).</summary>
    internal void ConfigureSoftParts(Func<NVector3, float, SoftPartsView>? settle) => _settleSoftParts = settle;

    /// <summary>
    /// Host of the player's car: rehearsals of the verification tools (dashboard, wipers) and published windscreen water. Absent for an
    /// opponent. Call before <see cref="SetModel"/>.
    /// </summary>
    internal void ConfigureSession(IGameSession session) => _session = session;

    /// <summary>The glass measured on the model, for <c>IHostCommands.SetWindscreen</c>; null without a windshield.</summary>
    internal WindscreenFrame? WindscreenFrame => _windscreen?.Frame;

    internal void ConfigureVisual(VehicleVisualInfo visual, string packageDirectory)
    {
        _visualNodes = visual.Nodes;
        _packageDirectory = packageDirectory;
        _wipersConfiguration = visual.Wipers;
        _dashboardLightNodes = visual.DashboardLightNodes;
        _rainLightConfiguration = visual.RainLight;
        _cabinLighting = visual.CabinLighting;
        _centerMirrorIsCamera = visual.CenterMirror.IsCamera;
        _centerMirrorAim = (visual.CenterMirror.YawDegrees, visual.CenterMirror.PitchDegrees);
        _tireDeformationConfiguration = visual.TireDeformation;
        KeychainInfo? keychain = visual.Keychain;
        _keychainEnabled = keychain is not null;
        _keychainModelPath = keychain is null ? null : packageDirectory.PathJoin(keychain.Model);
    }

    /// <summary>One line listing the functions the model or vehicle.json does not provide (markers of the scene, nodes of <c>visual.nodes</c>).</summary>
    private void ReportDisabledFeatures()
    {
        List<string> disabled = [];
        void Check(bool present, string feature)
        {
            if (!present) disabled.Add(feature);
        }
        Check(_steeringWheel is not null, "volant (SteeringWheel)");
        Check(_driverEye is not null, "vue intérieure (DriverEye)");
        Check(_model.GetNodeOrNull<Node3D>("Exhaust") is not null, "retours de flamme (Exhaust)");
        Check(_model.GetNodeOrNull<Node3D>("HeadlightLeft") is not null && _model.GetNodeOrNull<Node3D>("HeadlightRight") is not null, "phares (Headlight*)");
        Check(_model.GetNodeOrNull<Node3D>("BrakeLightLeft") is not null && _model.GetNodeOrNull<Node3D>("BrakeLightRight") is not null, "feux stop (BrakeLight*)");
        Check(_wiper is not null, "essuie-glace (visual.wipers + marqueurs WiperPivot)");
        Check(_windscreen is not null, "eau sur le pare-brise (visual.nodes.windshield)");
        Check(_driverMotion.Harness is not null, "harnais (visual.nodes.harness)");
        Check(_windowNet is not null, "filet de vitre (visual.nodes.windowNet)");
        Check(_keychain is not null, "peluche (visual.keychain.model + Keychain)");
        Check(_mirrors is not null, "rétroviseurs (visual.nodes.centerMirror / sideMirrors)");
        if (disabled.Count > 0) GD.Print($"Fonctions désactivées (données absentes) : {string.Join(", ", disabled)}");
    }

    public void Bind(VehicleInfo vehicle)
    {
        _info = vehicle;
        _specs = vehicle.Dynamics;
        _staticSagMeters = vehicle.Dynamics.StaticSagMeters;
    }

    public override void _Ready()
    {
        // The model's floor origin represents the loaded ride height.
        float axleMidpoint = (_specs.FrontAxleOffsetMeters + _specs.RearAxleOffsetMeters) * 0.5f;
        float track = (_specs.FrontTrackMeters + _specs.RearTrackMeters) * 0.5f;
        _model.Scale = new Vector3(track / _modelTrackMeters, _model.Scale.Y, _specs.WheelbaseMeters / _modelWheelbaseMeters);
        _model.Position = Vector3.Down * (_specs.CenterOfMassHeightMeters - _staticSagMeters)
            + Vector3.Right * _specs.CenterOfMassLateralOffsetMeters
            + Vector3.Forward * axleMidpoint - _modelAxleMidpoint * _model.Scale;

        ConfigureBrakeLamps();
        ConfigureRainLight();
        try
        {
            _dashboardLights = VehicleDashboardLights.Create(_model, _dashboardLightNodes);
            if (_dashboardLights is { MissingNodes.Count: > 0 } lights)
                GD.PushWarning($"Dashboard LED nodes not found in the model: {string.Join(", ", lights.MissingNodes)}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"Dashboard LEDs disabled: {exception.GetBaseException().Message}");
            _dashboardLights = null;
        }
        try
        {
            if (_displayLimits is not null)
            {
                _display = VehicleDashboardDisplay.Create(_model, _displayConfiguration, _displayLimits);
                if (_displayConfiguration is not null && _display is null)
                    GD.PushWarning($"Dashboard screen node not found in the model: {_displayConfiguration.Node}");
                if (_display is not null) AddChild(_display);
                _timer = VehicleDashboardDisplay.Create(_model, _timerConfiguration, _displayLimits);
                if (_timerConfiguration is not null && _timer is null)
                    GD.PushWarning($"Lap timer screen node not found in the model: {_timerConfiguration.Node}");
                if (_timer is not null) AddChild(_timer);
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning($"Dashboard screen disabled: {exception.GetBaseException().Message}");
            _display = null;
            _timer = null;
        }
        AddHeadlight(_model.GetNodeOrNull<Node3D>("HeadlightLeft"));
        AddHeadlight(_model.GetNodeOrNull<Node3D>("HeadlightRight"));
        if (_model.GetNodeOrNull<Node3D>("Exhaust") is { } exhaust) 
        {
            AddBackfireEffect(exhaust);
            _exhaustHaze = new ExhaustHaze();
            _exhaustHaze.Set(RenderSettingsApply.Effective(HostRenderSetting.ExhaustHaze, [0, 0, 1, 1]));
            exhaust.AddChild(_exhaustHaze);
        }

        // Effects that need the wheels (AttachWheel) are registered before BuildWheel.
        Register(_driverMotion);
        if (_tireDeformationConfiguration is { } tireConfiguration)
            _tireDeformation = Register(new VehicleTireDeformation(tireConfiguration.TireMeshes, _tireHost));
        if (_session is { } particleSession)
        {
            ParticleLookView[] looks = new ParticleLookView[ParticleKinds.Count];
            int written = particleSession.ParticleLooks(looks);
            _tireEmissions = Register(VehicleTireEmissions.Create(looks.AsSpan(0, Math.Clamp(written, 0, looks.Length))));
        }
        _wheels =
        [
            BuildWheel(0, true, -1f),
            BuildWheel(1, true, 1f),
            BuildWheel(2, false, -1f),
            BuildWheel(3, false, 1f)
        ];
        BodyBounds = MeasureBodyBounds();
        _mirrors = VehicleMirrors.Create(_model, _visualNodes?.CenterMirror, _visualNodes?.SideMirrors, _centerMirrorIsCamera, _visualNodes?.RearCameraScreen);
        if (_mirrors is not null)
        {
            ApplyMirrorAdjustments();
            AddChild(_mirrors);
        }
        _wiper = Register(VehicleWiper.Create(_model, _wipersConfiguration));
        _windscreen = Register(WindscreenRain.Create(_model, _visualNodes?.Windshield, _wiper, () => _session?.Buffers.Windscreen));
        _driverMotion.Harness = VehicleHarness.Create(_model, _visualNodes?.Harness);
        _windowNet = Register(VehicleWindowNet.Create(_model, _visualNodes?.WindowNet));
        BuildKeychain();
        Register(VehicleDamageVisualizer.Create(_model, _info.Visual.DamageZoneNames));
        if (_packageDirectory is not null && VehiclePackageLoader.SurfaceSettings(_info.Scene) is var (surfaceRoles, surfacePaint))
        {
            VehicleSurfaceMaterials? surfaceMaterials = Register(VehicleSurfaceMaterials.Create(_model, surfaceRoles, surfacePaint,
                VehiclePackageLoader.LoadAo(_packageDirectory), [_wheels[0].Hub, _wheels[1].Hub, _wheels[2].Hub, _wheels[3].Hub],
                (_specs.FrontWheelRadiusMeters + _specs.WheelRadiusMeters) * 0.5f, _visualNodes?.Windshield));
            _surfaceMaterials = surfaceMaterials;
            _surfaceState = Register(surfaceMaterials is null ? null : new VehicleSurfaceState(surfaceMaterials, WaterFilm.Create(this)));
        }
        // Night lamps (sky mode 1): lens emissives, projectors and dashboard dimming; created once the surface materials are converted.
        _lamps = VehicleLamps.Create(_model, _info.Scene?.Lamps);
        ReportDisabledFeatures();
        // Œil du pilote : position du repère de la description du cœur (VehicleInfo.Scene), dans le repère du modèle puis du véhicule ;
        // le nœud DriverEye ne sert plus qu'au contrôle de présence.
        InteriorCameraPosition = _driverEye is null ? null : _info.Scene is { } scene
            ? _model.Transform * CoordinateConverter.ToGodotPosition(scene.DriverEyeMeters)
            : GlobalTransform.AffineInverse() * _driverEye.GlobalPosition;
        if (_steeringWheel is not null) _steeringWheelRest = _steeringWheel.Basis;
        _appliedCenterOfMass = _specs.CenterOfMassFromAxleMidpointMeters;
        _startModelPosition = _model.Position;
        _startInteriorCamera = InteriorCameraPosition;
        // The body probe first: it puts every piece on the player's layer, to which the cabin probe adds its own layer.
        CreateReflectionProbe();
        CreateCabinProbe();
    }

    private VehicleSurfaceState? _surfaceState;
    private VehicleSurfaceMaterials? _surfaceMaterials;


    /// <summary>Verification API: freezes the surface state (<c>sale</c>, <c>pluie</c>, <c>degats</c>, <c>propre</c>).</summary>
    public void SetSurfaceStateForVerification(string state) => _surfaceState?.Freeze(state);

    internal void ResetPresentation()
    {
        _backfireRemaining = 0f;
        for (int i = 0; i < _extensions.Count; i++) _extensions[i].Reset();
        if (_steeringWheel is not null) _steeringWheel.Basis = _steeringWheelRest;
        foreach (WheelView wheel in _wheels)
        {
            wheel.SpinRadians = 0f;
            wheel.Spin.Rotation = Vector3.Zero;
        }
    }

    /// <summary>Boîte englobante des maillages visibles dans le repère de la voiture, ISO en mètres ; sans maillage : hauteur négative, l'hôte retient le plancher.</summary>
    internal (NVector3 Min, NVector3 Max) BodyBounds { get; private set; }

    private (NVector3 Min, NVector3 Max) MeasureBodyBounds()
    {
        NVector3 min = new(float.MaxValue), max = new(float.MinValue);
        Transform3D worldToCar = GlobalTransform.AffineInverse();
        foreach (Node node in _model.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(_model))
        {
            if (node is not MeshInstance3D { Mesh: not null } mesh || !mesh.IsVisibleInTree()) continue;
            Aabb bounds = (worldToCar * mesh.GlobalTransform) * mesh.GetAabb();
            for (int corner = 0; corner < 8; corner++)
            {
                NVector3 iso = CoordinateConverter.ToIsoPosition(bounds.GetEndpoint(corner));
                min = NVector3.Min(min, iso);
                max = NVector3.Max(max, iso);
            }
        }
        return min.X > max.X ? (NVector3.Zero, new NVector3(0f, 0f, -1000f)) : (min, max);
    }

    /// <summary>
    /// Body pose, steering wheel (positive to the left, counter-clockwise for the driver), each wheel's compression, steering,
    /// camber and spin, the centre of mass, the lamps and the body motion all come from <paramref name="view"/>.
    /// </summary>
    /// <summary>
    /// Simulated seconds elapsed during a frame of <paramref name="dt"/> real seconds: 0 while a replay is paused, ended or waiting,
    /// scaled by the playback speed otherwise. Wheel spin is integrated on this clock so it stops with the replay.
    /// </summary>
    internal static float SpinSeconds(in ReplayView replay, float dt) =>
        replay.Active == 0 ? dt
        : replay.UserPaused != 0 || replay.Ended != 0 || replay.AwaitingStart != 0 || !double.IsFinite(replay.TimeScale) ? 0f
        : dt * (float)Math.Clamp(replay.TimeScale, 0d, 10d);

    internal void Present(in FrameView view, double delta, ReadOnlySpan<ParticleSpawnView> particleSpawns = default)
    {
        float steeringWheelAngleRad = view.Inputs.SteeringWheelRadians;
        System.Numerics.Vector3 position = view.Body.Position;
        NQuaternion rotation = view.Body.Rotation;
        GlobalTransform = new Transform3D(new Basis(new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W)),
            new Vector3(position.X, position.Y, position.Z));
        UpdateBodyProbe();
        // The pivot's +Z points from the hub toward the driver, so a positive angle turns the rim to the left.
        if (_steeringWheel is not null)
            _steeringWheel.Basis = _steeringWheelRest * new Basis(Vector3.Back,
                float.IsFinite(steeringWheelAngleRad) ? steeringWheelAngleRad : 0f);
        ref readonly DynamicsView dynamics = ref view.Dynamics;
        ApplyCenterOfMass(dynamics.CenterOfMassFromAxleMidpoint);
        ApplyRearCamera(in view.BodyAnchors);

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        if (dynamics.BackfireActive != 0 && dynamics.EngineRpm > _specs.EngineIdleRpm + 500f)
            _backfireRemaining = 0.12f;
        _backfireRemaining = MathF.Max(0f, _backfireRemaining - dt);
        if (_backfireFlame is not null && _backfireLight is not null)
            _backfireFlame.Visible = _backfireLight.Visible = _backfireRemaining > 0f;
        _exhaustHaze?.Present(view.Inputs.Throttle01, dynamics.EngineRpm, dynamics.SpeedMps);
        bool brakeLightOn = dynamics.BrakeLightOn != 0;
        foreach (StandardMaterial3D lamp in _brakeLamps)
            lamp.EmissionEnergyMultiplier = brakeLightOn ? 2.8f : 0.12f;
        // Mode 0 of the sky keeps the legacy lamps; the date mode hands them over to VehicleLamps (host flags, plan 89).
        bool night = view.Sky.Mode != 0 && _lamps is not null;
        foreach (OmniLight3D lamp in _brakeLights)
            lamp.Visible = brakeLightOn && !night;
        foreach (SpotLight3D lamp in _legacyHeadlights)
            lamp.Visible = !night;
        if (_lamps is { } lamps)
        {
            lamps.Present(night, view.Lamps.PlayerFlags, view.Sky.EmissiveScale,
                RenderSettingsApply.Effective(HostRenderSetting.HeadlightShadows, [1, 1, 1, 1]) != 0);
            // Dashboard LEDs: x EmissiveScale x nightDim once the track lights are on (same threshold as the track).
            _dashboardLights?.SetEmissiveScale(!night ? 1f : view.Sky.EmissiveScale * (view.Sky.TrackLightsOn != 0 ? lamps.DashboardNightDim : 1f));
            _display?.SetEmissiveScale(!night ? 1f : view.Sky.EmissiveScale * (view.Sky.TrackLightsOn != 0 ? lamps.DashboardNightDim : 1f));
            _timer?.SetEmissiveScale(!night ? 1f : view.Sky.EmissiveScale * (view.Sky.TrackLightsOn != 0 ? lamps.DashboardNightDim : 1f));
        }

        PresentRainLight(in view.Dashboard, dt);

        float spinDt = SpinSeconds(in view.Replay, dt);
        for (int i = 0; i < _wheels.Length; i++)
        {
            ref readonly RacingGame.Host.WheelView published = ref view.Wheels[i];
            UpdateWheel(_wheels[i], published.SuspensionMeters, published.SteerRadians, published.CamberRad, published.AngularSpeedRadPerSec, spinDt);
            // With a SuspensionHub the host publishes the wheel centre in the world (multi-link kinematics): it replaces rest pose + compression.
            if (view.Dynamics.Hub.Present != 0)
                _wheels[i].Hub.GlobalPosition = new Vector3(published.Hub.Position.X, published.Hub.Position.Y, published.Hub.Position.Z);
        }
        // After the Hub/Steering/Spin nodes are up to date: the tire deformation follows the wheel frame, not the spin.
        ViewMotionScale = view.View.ViewMotionPercent / 100f;
        PresentMirrorSettings(in view.View.Mirrors);
        VehiclePresentContext context = new(in view, dt, ViewMotionScale, particleSpawns);
        for (int i = 0; i < _extensions.Count; i++) _extensions[i].Present(in context);
    }
}
