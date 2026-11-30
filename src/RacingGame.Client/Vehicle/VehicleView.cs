using Godot;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Vehicle;

/// <summary>Animates a vehicle package's model from interpolated physics snapshots.</summary>
public partial class VehicleView : Node3D
{
    private static readonly string[] WheelNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];
    private VehicleDynamicsInfo _specs = null!;
    private VehicleInfo _info = null!;
    private Node3D _model = null!;
    private Node3D[] _wheelNodes = [];
    private float _importedWheelRadiusMeters;
    private float _modelWheelbaseMeters;
    private float _modelTrackMeters;
    private Vector3 _modelAxleMidpoint;
    private float _staticSagMeters;
    private NVector3 _appliedCenterOfMass;
    private Vector3 _startModelPosition;
    private Vector3 _startHoodCamera;
    private Vector3 _startRearCamera;
    private VehicleMirrors? _mirrors;
    private VehicleWiper? _wiper;
    private WindscreenRain? _windscreen;
    private VehicleWindowNet? _windowNet;
    private VehicleKeychain? _keychain;
    private KeychainPendulumSettings? _keychainSettings;
    private string? _keychainModelPath;
    private VisualNodesInfo? _visualNodes;
    private VehicleWipersConfiguration? _wipersConfiguration;
    private bool _centerMirrorIsCamera;
    private (float Yaw, float Pitch) _centerMirrorAim;
    private TireDeformationInfo? _tireDeformationConfiguration;
    private VehicleTireDeformation? _tireDeformation;
    private VehicleTireEmissions? _tireEmissions;
    private readonly VehicleBodyMotion _bodyMotion = new();
    private readonly VehicleDriverMotion _driverMotion = new();
    // Visual effects driven by the presented frame; see IVehicleVisualExtension. The typed fields above keep a handle
    // on each one for the verification API and the report of disabled features.
    private readonly List<IVehicleVisualExtension> _extensions = [];
    private Vector3? _startInteriorCamera;
    private WheelView[] _wheels = [];
    private readonly List<StandardMaterial3D> _brakeLamps = [];
    private readonly List<OmniLight3D> _brakeLights = [];
    private MeshInstance3D? _backfireFlame;
    private OmniLight3D? _backfireLight;
    private float _backfireRemaining;

    private DashboardLightsConfiguration? _dashboardConfiguration;
    private VehicleDashboardLights? _dashboardLights;
    private DashboardDisplayConfiguration? _displayConfiguration;
    private DashboardScreenLimits? _displayLimits;
    private VehicleDashboardDisplay? _display;
    private DashboardDisplayConfiguration? _timerConfiguration;
    private VehicleDashboardDisplay? _timer;
    private Node3D? _steeringWheel;
    private Node3D? _driverEye;
    private CabinLightingInfo? _cabinLighting;
    private RainLightInfo? _rainLightConfiguration;
    private readonly List<StandardMaterial3D> _rainLamps = [];
    private double _rainLightClock;
    private ReflectionProbe? _cabinProbe;
    private Basis _steeringWheelRest = Basis.Identity;

    internal Vector3 HoodCameraPosition { get; private set; }
    /// <summary>Camera at the rear edge of the body, in the vehicle frame; looks backwards for the look-behind command.</summary>
    internal Vector3 RearCameraPosition { get; private set; }

    internal VehicleMirrors? Mirrors => _mirrors;

    /// <summary>User intensity of the driver's motion (0 off, 1 nominal): scales the head of the interior view and the harness.</summary>
    internal float ViewMotionScale { get; set; } = 1f;
    /// <summary>Head displacement in the vehicle frame (X right, Y up, Z back), already scaled by <see cref="ViewMotionScale"/> (m).</summary>
    internal Vector3 HeadOffset => ToGodot(_driverMotion.HeadOffsetMeters * ViewMotionScale);
    /// <summary>Head pitch (positive looks down), yaw and roll (positive leans left), scaled by <see cref="ViewMotionScale"/> (rad).</summary>
    internal Vector3 HeadAngles => ToGodot(_driverMotion.HeadAnglesRad * ViewMotionScale);

    private static Vector3 ToGodot(NVector3 v) => new(v.X, v.Y, v.Z);
    private static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);

    internal void SetModel(PackedScene scene, float importedWheelRadiusMeters)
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
            _wheelNodes = wheels;
            _modelTrackMeters = (frontTrack + rearTrack) * 0.5f;
            _modelWheelbaseMeters = wheelbase;
            _modelAxleMidpoint = new Vector3((front.X + rear.X) * 0.5f, 0f, (front.Z + rear.Z) * 0.5f);
            _importedWheelRadiusMeters = importedWheelRadiusMeters;
            AddChild(model);
        }
        catch
        {
            instance.Free();
            throw;
        }
    }

    /// <summary>
    /// Applies <c>visual.nodes</c>, <c>visual.centerMirrorMode</c> and <c>visual.keychain</c> of vehicle.json (the plush is off unless the section names a model);
    /// <paramref name="packageDirectory"/> is the res:// folder of the package. Call before <see cref="SetModel"/>.
    /// </summary>
    internal void ConfigureVisual(VehicleVisualInfo visual, string packageDirectory, VehicleWipersConfiguration? wipers)
    {
        _visualNodes = visual.Nodes;
        _wipersConfiguration = wipers;
        _rainLightConfiguration = visual.RainLight;
        _cabinLighting = visual.CabinLighting;
        _centerMirrorIsCamera = visual.CenterMirror.IsCamera;
        _centerMirrorAim = (visual.CenterMirror.YawDegrees, visual.CenterMirror.PitchDegrees);
        _tireDeformationConfiguration = visual.TireDeformation;
        KeychainInfo? keychain = visual.Keychain;
        _keychainSettings = keychain is null ? null : new KeychainPendulumSettings
        {
            LengthMeters = keychain.LengthMeters, MassKg = keychain.MassKg, DampingNsPerM = keychain.DampingNsPerM,
            StringRestitution = keychain.StringRestitution, TwistPeriodSeconds = keychain.TwistPeriodSeconds,
            TwistDampingRatio = keychain.TwistDampingRatio, ContactStiffnessNPerM = keychain.ContactStiffnessNPerM,
            ContactDampingNsPerM = keychain.ContactDampingNsPerM
        };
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
            _dashboardLights = VehicleDashboardLights.Create(_model, _dashboardConfiguration);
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
        if (_model.GetNodeOrNull<Node3D>("Exhaust") is { } exhaust) AddBackfireEffect(exhaust);

        // Effects that need the wheels (AttachWheel) are registered before BuildWheel.
        Register(_driverMotion);
        if (_tireDeformationConfiguration is { } tireConfiguration)
            _tireDeformation = Register(new VehicleTireDeformation(new TireDeformationVisualSettings(tireConfiguration.RadialGain,
                tireConfiguration.LateralGain, tireConfiguration.LongitudinalGain, tireConfiguration.BulgeFactor,
                tireConfiguration.InfluenceAngleDegrees * MathF.PI / 180f, tireConfiguration.MaxDeflectionFraction,
                tireConfiguration.SmoothingSeconds), tireConfiguration.TireMeshes));
        _tireEmissions = Register(VehicleTireEmissions.Create(_specs.WheelRadiusMeters));
        _wheels =
        [
            BuildWheel(0, true, -1f),
            BuildWheel(1, true, 1f),
            BuildWheel(2, false, -1f),
            BuildWheel(3, false, 1f)
        ];
        HoodCameraPosition = CalculateHoodCameraPosition();
        RearCameraPosition = CalculateRearCameraPosition();
        _mirrors = VehicleMirrors.Create(_model, _visualNodes?.CenterMirror, _visualNodes?.SideMirrors, _centerMirrorIsCamera, _visualNodes?.RearCameraScreen);
        if (_mirrors is not null)
        {
            ApplyMirrorAdjustments();
            AddChild(_mirrors);
        }
        _wiper = Register(VehicleWiper.Create(_model, _wipersConfiguration));
        _windscreen = Register(WindscreenRain.Create(_model, _visualNodes?.Windshield, _wiper));
        _driverMotion.Harness = VehicleHarness.Create(_model, _visualNodes?.Harness);
        _windowNet = Register(VehicleWindowNet.Create(_model, _visualNodes?.WindowNet));
        CreateKeychain();
        Register(VehicleDamageVisualizer.Create(_model, _info.DamageZones));
        ReportDisabledFeatures();
        InteriorCameraPosition = _driverEye is null ? null : GlobalTransform.AffineInverse() * _driverEye.GlobalPosition;
        if (_steeringWheel is not null) _steeringWheelRest = _steeringWheel.Basis;
        _appliedCenterOfMass = _specs.CenterOfMassFromAxleMidpointMeters;
        _startModelPosition = _model.Position;
        _startHoodCamera = HoodCameraPosition;
        _startRearCamera = RearCameraPosition;
        _startInteriorCamera = InteriorCameraPosition;
        CreateCabinProbe();
    }

    internal void ResetPresentation()
    {
        _backfireRemaining = 0f;
        _bodyMotion.Reset();
        for (int i = 0; i < _extensions.Count; i++) _extensions[i].Reset();
        _dashboardLights?.Reset();
        if (_steeringWheel is not null) _steeringWheel.Basis = _steeringWheelRest;
        foreach (WheelView wheel in _wheels)
        {
            wheel.SpinRadians = 0f;
            wheel.Spin.Rotation = Vector3.Zero;
        }
    }

    private Vector3 CalculateHoodCameraPosition()
    {
        // Place the camera just behind the front axle. Use the fitted body height so
        // low sports cars and tall SUVs can share the same framing.
        float height = _model.Position.Y + 2.75f * _specs.WheelRadiusMeters;
        Transform3D worldToCar = GlobalTransform.AffineInverse();
        foreach (Node node in _model.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(_model))
        {
            if (node is MeshInstance3D { Mesh: not null } mesh && mesh.IsVisibleInTree())
            {
                Aabb bounds = (worldToCar * mesh.GlobalTransform) * mesh.GetAabb();
                height = MathF.Max(height, bounds.End.Y - 0.10f);
            }
        }

        return new Vector3(_specs.CenterOfMassLateralOffsetMeters, height,
            -_specs.FrontAxleOffsetMeters + 0.12f * _specs.WheelbaseMeters);
    }

    private Vector3 CalculateRearCameraPosition()
    {
        // Just behind the rearmost point of the body (wing included), at roof height.
        float top = _model.Position.Y + 2.75f * _specs.WheelRadiusMeters, rear = 0f;
        Transform3D worldToCar = GlobalTransform.AffineInverse();
        foreach (Node node in _model.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(_model))
        {
            if (node is MeshInstance3D { Mesh: not null } mesh && mesh.IsVisibleInTree())
            {
                Aabb bounds = (worldToCar * mesh.GlobalTransform) * mesh.GetAabb();
                top = MathF.Max(top, bounds.End.Y);
                rear = MathF.Max(rear, bounds.End.Z);
            }
        }
        return new Vector3(_specs.CenterOfMassLateralOffsetMeters, top - 0.15f, rear + 0.05f);
    }

    /// <summary>
    /// Body pose, steering wheel (positive to the left, counter-clockwise for the driver) and each wheel's compression and steering
    /// come from <paramref name="view"/>; <paramref name="frame"/> still feeds what the view does not carry (camber, wheel speeds, extensions).
    /// </summary>
    internal void Present(in FrameView view, in VehicleFrame frame, double delta)
    {
        float steeringWheelAngleRad = view.Inputs.SteeringWheelRadians;
        System.Numerics.Vector3 position = view.Body.Position;
        NQuaternion rotation = view.Body.Rotation;
        GlobalTransform = new Transform3D(new Basis(new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W)),
            new Vector3(position.X, position.Y, position.Z));
        // The pivot's +Z points from the hub toward the driver, so a positive angle turns the rim to the left.
        if (_steeringWheel is not null)
            _steeringWheel.Basis = _steeringWheelRest * new Basis(Vector3.Back,
                float.IsFinite(steeringWheelAngleRad) ? steeringWheelAngleRad : 0f);
        VehicleState state = frame.State;
        VehiclePresentation presentation = frame.Presentation;
        ApplyCenterOfMass(presentation.CenterOfMassFromAxleMidpointMeters);

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _bodyMotion.Update(state, dt);
        if (presentation.BackfireActive is true && state.EngineRpm > _specs.EngineIdleRpm + 500f)
            _backfireRemaining = 0.12f;
        _backfireRemaining = MathF.Max(0f, _backfireRemaining - dt);
        if (_backfireFlame is not null && _backfireLight is not null)
            _backfireFlame.Visible = _backfireLight.Visible = _backfireRemaining > 0f;
        bool brakeLightOn = presentation.BrakeLightOn is true;
        foreach (StandardMaterial3D lamp in _brakeLamps)
            lamp.EmissionEnergyMultiplier = brakeLightOn ? 2.8f : 0.12f;
        foreach (OmniLight3D lamp in _brakeLights)
            lamp.Visible = brakeLightOn;

        PresentRainLight(presentation, dt);

        NVector4 wheelSpeeds;
        if (presentation.WheelSpeedsRadPerSec is { } measuredSpeeds)
        {
            wheelSpeeds = measuredSpeeds;
        }
        else
        {
            float forwardSpeed = NVector3.Transform(state.LinearVelocityMps, NQuaternion.Inverse(state.Orientation)).X;
            wheelSpeeds = new NVector4(forwardSpeed / _specs.WheelRadiusMeters);
        }

        for (int i = 0; i < _wheels.Length; i++)
        {
            float camber = presentation.WheelCamberAnglesRad.GetValueOrDefault()[i] * (i % 2 == 0 ? -1f : 1f);
            UpdateWheel(_wheels[i], view.Wheels[i].SuspensionMeters, view.Wheels[i].SteerRadians, camber, wheelSpeeds[i], dt);
        }
        // After the Hub/Steering/Spin nodes are up to date: the tire deformation follows the wheel frame, not the spin.
        VehiclePresentContext context = new(in frame, _bodyMotion, dt, ViewMotionScale);
        for (int i = 0; i < _extensions.Count; i++) _extensions[i].Present(in context);
    }
}
