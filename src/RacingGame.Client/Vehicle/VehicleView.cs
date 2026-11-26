using Godot;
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
    private VehicleSpecs _specs;
    private ITrackQuery? _track;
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
    private VehicleWindowNet? _windowNet;
    private VehicleKeychain? _keychain;
    private KeychainPendulumSettings? _keychainSettings;
    private string? _keychainModelPath;
    private VehicleVisualNodes? _visualNodes;
    private VehicleWipersConfiguration? _wipersConfiguration;
    private bool _centerMirrorIsCamera;
    private (float Yaw, float Pitch) _centerMirrorAim;
    private VehicleTireDeformationConfiguration? _tireDeformationConfiguration;
    private VehicleTireDeformation? _tireDeformation;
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
    private VehicleCabinLightingConfiguration? _cabinLighting;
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

    /// <summary>Renders the model's mirrors for the viewer's eye (world space); off, they keep the model's own material.</summary>
    /// <param name="restingEye">Driver's eye in the vehicle frame (seat included, no head motion): the door mirrors are aimed from it.</param>
    internal void PresentMirrors(Vector3 eye, bool active, Vector3? restingEye = null)
    {
        // The interior screen shows a camera at the rear of the body, looking backwards.
        Transform3D rear = GlobalTransform * new Transform3D(
            new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, Mathf.DegToRad(-6f)), RearCameraPosition);
        _mirrors?.Present(eye, active, rear, restingEye is { } local ? GlobalTransform * local : null);
    }

    /// <summary>
    /// Turn of each mirror from its default aim, in degrees (positive yaw shows the right, positive pitch higher). A mirror in
    /// default mode (<c>Custom</c> false) ignores its values; the central one only matters for a reflection.
    /// </summary>
    internal void SetMirrorAdjustments((bool Custom, float Yaw, float Pitch) left, (bool Custom, float Yaw, float Pitch) right,
        (bool Custom, float Yaw, float Pitch) center)
    {
        _mirrorLeft = left.Custom ? (left.Yaw, left.Pitch) : (0f, 0f);
        _mirrorRight = right.Custom ? (right.Yaw, right.Pitch) : (0f, 0f);
        _mirrorCenter = center.Custom ? (center.Yaw, center.Pitch) : (0f, 0f);
        ApplyMirrorAdjustments();
    }

    private void ApplyMirrorAdjustments()
    {
        if (_mirrors is null) return;
        _mirrors.LeftAdjustment = _mirrorLeft;
        _mirrors.RightAdjustment = _mirrorRight;
        // Default aim + the vehicle's fixed offset + the user's turn.
        _mirrors.CenterAdjustment = (Math.Clamp(_centerMirrorAim.Yaw + _mirrorCenter.Yaw, -MaxMirrorTotalDegrees, MaxMirrorTotalDegrees),
            Math.Clamp(_centerMirrorAim.Pitch + _mirrorCenter.Pitch, -MaxMirrorTotalDegrees, MaxMirrorTotalDegrees));
    }

    private const float MaxMirrorTotalDegrees = 45f;
    private (float Yaw, float Pitch) _mirrorLeft, _mirrorRight, _mirrorCenter;

    /// <summary>True when the model has a central mirror drawn as a reflection (the only kind the user can aim).</summary>
    internal bool HasCenterReflectionMirror => _mirrors?.CenterKind == "mirror";

    /// <summary>Centres of the left and right door mirrors in the vehicle frame, or null when the model has none.</summary>
    internal (Vector3 Left, Vector3 Right)? SideMirrorCenters => _mirrors?.SideMirrorCenters(GlobalTransform.AffineInverse());
    /// <summary>Driver's eye in the vehicle frame, or null when the model has no `DriverEye` marker.</summary>
    internal Vector3? InteriorCameraPosition { get; private set; }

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

    /// <summary>Dashboard LEDs from the vehicle package. Null leaves the model untouched. Resolved when the view enters the tree.</summary>
    internal void ConfigureDashboard(DashboardLightsConfiguration? configuration) => _dashboardConfiguration = configuration;

    internal VehicleDashboardLights? DashboardLights => _dashboardLights;

    /// <summary>Dashboard screen from the vehicle package. Null leaves the model's screen texture. Resolved when the view enters the tree.</summary>
    internal void ConfigureDisplay(DashboardDisplayConfiguration? configuration, DashboardScreenLimits limits,
        DashboardDisplayConfiguration? timerConfiguration = null)
    {
        _timerConfiguration = timerConfiguration;
        _displayConfiguration = configuration;
        _displayLimits = limits;
    }

    /// <summary>Draws the dashboard screen; it is only rendered while <paramref name="visible"/> (interior view).</summary>
    internal void PresentDisplay(in DashboardScreenData data, double timeSeconds, bool visible)
    {
        if (_dashboardForced) return;
        _display?.Present(in data, timeSeconds, visible);
        _timer?.Present(in data, timeSeconds, visible);
    }

    internal void StepDisplayPage(int delta) => _display?.StepPage(delta);
    internal void NotifyDisplay(string text, double timeSeconds) => _display?.Notify(text, timeSeconds);

    // Verification API for tools/verify_dashboard_display.gd.
    public bool DashboardDisplayResolved() => _display is { SurfaceCount: > 0 };
    public int DashboardDisplaySurfaceCount() => _display?.SurfaceCount ?? 0;
    public Godot.Collections.Array<string> DashboardDisplayPages() => [.. _display?.Pages ?? []];
    public string DashboardDisplayPage() => _display?.CurrentPage ?? "";
    public bool ShowDashboardDisplayPage(string page) => _display?.ShowPage(page) ?? false;
    public void StepDashboardDisplayPage(int delta) => _display?.StepPage(delta);
    public Texture2D? DashboardDisplayTexture() => _display?.Texture;
    public int LapTimerDisplaySurfaceCount() => _timer?.SurfaceCount ?? 0;

    /// <summary>Drives the dashboard LEDs. Does nothing for a vehicle without <c>dashboardLights</c>.</summary>
    internal void PresentDashboard(in DashboardSignals signals, double timeSeconds)
    {
        if (!_dashboardForced) _dashboardLights?.Present(in signals, timeSeconds);
    }

    private bool _dashboardForced;

    // Verification API for tools/verify_dashboard_leds.gd: GDScript cannot call internal members or pass structs.
    public int DashboardLedCount() => _dashboardLights?.LedCount ?? 0;

    /// <summary>Verification API for tools/verify_wiper.gd: false when the model has no wiper.</summary>
    public bool HasWiper() => _wiper is not null;

    /// <summary>Verification API for tools/verify_wiper.gd: false when the model has no harness.</summary>
    public bool HasHarness() => _driverMotion.Harness is not null;

    /// <summary>
    /// Applies <c>visual.nodes</c>, <c>visual.centerMirrorMode</c> and <c>visual.keychain</c> of vehicle.json (the plush is off unless the section names a model);
    /// <paramref name="packageDirectory"/> is the res:// folder of the package. Call before <see cref="SetModel"/>.
    /// </summary>
    internal void ConfigureVisual(VehicleVisualConfiguration visual, string packageDirectory)
    {
        _visualNodes = visual.Nodes;
        _wipersConfiguration = visual.Wipers;
        _cabinLighting = visual.CabinLighting is { Enabled: true } cabin ? cabin : null;
        _centerMirrorIsCamera = visual.CenterMirrorIsCamera;
        _centerMirrorAim = (visual.CenterMirrorYawDegrees, visual.CenterMirrorPitchDegrees);
        _tireDeformationConfiguration = visual.TireDeformation is { Enabled: true, TireMeshes: not null } tires ? tires : null;
        VehicleKeychainConfiguration? keychain = visual.Keychain;
        _keychainSettings = visual.KeychainEnabled ? keychain!.ToSettings() : null;
        _keychainModelPath = visual.KeychainEnabled ? packageDirectory.PathJoin(keychain!.Model!) : null;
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
        Check(_driverMotion.Harness is not null, "harnais (visual.nodes.harness)");
        Check(_windowNet is not null, "filet de vitre (visual.nodes.windowNet)");
        Check(_keychain is not null, "peluche (visual.keychain.model + Keychain)");
        Check(_mirrors is not null, "rétroviseurs (visual.nodes.centerMirror / sideMirrors)");
        if (disabled.Count > 0) GD.Print($"Fonctions désactivées (données absentes) : {string.Join(", ", disabled)}");
    }

    /// <summary>Verification API for tools/verify_wiper.gd: false when the model has no plush or the option is off.</summary>
    public bool HasKeychain() => _keychain is not null;

    /// <summary>Verification API for tools/verify_center_mirror.gd: "mirror", "camera", or "none" without a central mirror.</summary>
    public string CenterMirrorKind() => _mirrors?.CenterKind ?? "none";

    /// <summary>Verification API: number of mirror meshes (central + door) and whether the rig is rendering.</summary>
    public Godot.Collections.Dictionary MirrorState() => new()
    {
        ["count"] = _mirrors?.Count ?? 0,
        ["active"] = _mirrors?.IsActive ?? false,
        ["doors"] = SideMirrorCenters is not null
    };

    /// <summary>Verification API: rebuilds the plush as if <c>visual.keychain.enabled</c> had this value (off frees its nodes).</summary>
    public void RebuildKeychain(bool enabled)
    {
        if (_keychain is not null)
        {
            _extensions.Remove(_keychain);
            _keychain.Free();
            _keychain = null;
        }
        _keychainSettings = enabled ? _keychainSettings ?? new KeychainPendulumSettings() : null;
        CreateKeychain();
    }

    /// <summary>Verification API: settles the plush under a constant specific force (model axes: X right, Y up, Z back); returns its position from the pivot (m), the string length and the twist (rad).</summary>
    public Godot.Collections.Dictionary ForceKeychain(Vector3 specificForce, double seconds)
    {
        if (_keychain is null) return [];
        _keychain.Reset();
        for (int i = 0; i < (int)(seconds * 120.0); i++) _keychain.Step(1f / 120f, ToNumerics(specificForce));
        _keychain.Present();
        return new Godot.Collections.Dictionary
        {
            ["position"] = ToGodot(_keychain.Dynamics.PositionMeters), ["distance"] = _keychain.Dynamics.DistanceMeters,
            ["twist"] = _keychain.Dynamics.TwistRad
        };
    }

    private void CreateKeychain() =>
        _keychain = Register(_keychainSettings is { } settings
            ? VehicleKeychain.Create(_model, settings, _keychainModelPath, _visualNodes?.CenterMirror, _visualNodes?.Windshield)
            : null);

    /// <summary>Adds an effect to the list driven by <see cref="Present"/>; null (the model lacks what it needs) is ignored.</summary>
    private T? Register<T>(T? extension) where T : class, IVehicleVisualExtension
    {
        if (extension is not null) _extensions.Add(extension);
        return extension;
    }

    /// <summary>Verification API: false when the model has no window net.</summary>
    public bool HasWindowNet() => _windowNet is not null;

    /// <summary>Settles the driver's head under a constant specific force (model axes: X right, Y up, Z back); returns its offset, scaled by the user intensity.</summary>
    public Vector3 ForceDriver(Vector3 specificForce, double seconds)
    {
        _driverMotion.Force(ToNumerics(specificForce), seconds, ViewMotionScale);
        return HeadOffset;
    }

    public void SetViewMotionScale(float scale) => ViewMotionScale = scale;

    /// <summary>Settles the wiper under constant glass-frame air velocity and specific force; returns yaw, lift (rad) and tip displacement (m).</summary>
    public Godot.Collections.Dictionary ForceWiper(Vector3 air, Vector3 specificForce, double seconds)
    {
        if (_wiper is null) return [];
        var (yaw, lift, tip) = _wiper.Force(air, specificForce, (float)seconds);
        return new Godot.Collections.Dictionary { ["yaw"] = yaw, ["lift"] = lift, ["tip"] = tip };
    }

    /// <summary>Verification API for tools/verify_wiper.gd: number of blades of the model.</summary>
    public int WiperBladeCount() => _wiper?.BladeCount ?? 0;

    /// <summary>
    /// Verification API for tools/verify_wiper.gd: runs the wiper system of the model in <paramref name="mode"/> (0 Off, 1 Intermittent,
    /// 2 Low, 3 High) for <paramref name="seconds"/> then in Off for <paramref name="settleSeconds"/>; per blade: max_angle (range swept), final_angle (from park), max_tip (from park), limit; and parked.
    /// </summary>
    public Godot.Collections.Dictionary SimulateWipers(int mode, double seconds, bool sweepFirst, double settleSeconds) =>
        _wiper?.Simulate(mode, seconds, sweepFirst, settleSeconds) ?? [];

    /// <summary>The specs of the wipers resolved on the model (glass frames, pivots, motor); null when the vehicle declares none or the model lacks them.</summary>
    internal RacingGame.Physics.Presentation.WiperSpecs? ResolveWiperSpecs() => _wiper?.ResolveSpecs(_modelAxleMidpoint);

    public Godot.Collections.Array<string> DashboardMissingNodes() => [.. _dashboardLights?.MissingNodes ?? []];

    /// <summary>Freezes the live LEDs and drives them from named signals (an empty dictionary releases them).</summary>
    public void ForceDashboardSignals(Godot.Collections.Dictionary values, double timeSeconds)
    {
        _dashboardForced = values.Count > 0;
        if (!_dashboardForced) return;
        DashboardSignals signals = default;
        bool running = false, finished = false;
        double elapsed = 0d;
        double? best = null, delta = null;
        System.Numerics.Vector4? tireTemp = null, tirePressure = null, tireOptimal = null, brakeTemp = null;
        foreach (var pair in values)
        {
            // Keys prefixed "stage" and "tire" feed the screen with what the signals do not carry.
            switch (pair.Key.AsString())
            {
                case "stageRunning": running = pair.Value.AsSingle() > 0.5f; break;
                case "stageFinished": finished = pair.Value.AsSingle() > 0.5f; break;
                case "stageElapsed": elapsed = pair.Value.AsDouble(); break;
                case "stageBest": best = pair.Value.AsDouble(); break;
                case "stageDelta": delta = pair.Value.AsDouble(); break;
                case "tireTempC": tireTemp = ToNumerics(pair.Value.AsVector4()); break;
                case "tirePressureBar": tirePressure = ToNumerics(pair.Value.AsVector4()); break;
                case "tireOptimalC": tireOptimal = ToNumerics(pair.Value.AsVector4()); break;
                case "brakeTempC": brakeTemp = ToNumerics(pair.Value.AsVector4()); break;
                default: signals.Set(pair.Key.AsString(), pair.Value.AsSingle()); break;
            }
        }
        _dashboardLights?.Present(in signals, timeSeconds);
        RacingGame.Session.StageStatus stage = new(running, finished, 0, 0, elapsed, best, 0f) { DeltaSeconds = delta };
        DashboardScreenData forced = new(signals, stage, tireTemp, tirePressure, null, brakeTemp, tireOptimal);
        _display?.Present(in forced, timeSeconds, true);
        _timer?.Present(in forced, timeSeconds, true);
    }

    private static System.Numerics.Vector4 ToNumerics(Vector4 v) => new(v.X, v.Y, v.Z, v.W);

    /// <summary>Emission of the LED at a model node path: material count, color and energy.</summary>
    public Godot.Collections.Dictionary DescribeDashboardLed(string nodePath)
    {
        Godot.Collections.Dictionary result = [];
        if (_dashboardLights is null) return result;
        int index = _dashboardLights.Nodes.ToList().IndexOf(nodePath);
        if (index < 0) return result;
        var materials = _dashboardLights.MaterialsOf(index);
        result["materials"] = materials.Count;
        if (materials.Count > 0)
        {
            result["emission"] = materials[0].Emission;
            result["energy"] = materials[0].EmissionEnergyMultiplier;
            result["emission_enabled"] = materials[0].EmissionEnabled;
        }
        return result;
    }

    /// <summary>True when no material is shared between two LEDs (each LED owns duplicated materials).</summary>
    public bool DashboardMaterialsAreDistinct()
    {
        if (_dashboardLights is null) return false;
        HashSet<ulong> seen = [];
        for (int i = 0; i < _dashboardLights.LedCount; i++)
            foreach (var material in _dashboardLights.MaterialsOf(i))
                if (!seen.Add(material.GetInstanceId())) return false;
        return true;
    }

    public void Bind(in VehicleSpecs specs, float staticSagMeters, ITrackQuery? track = null)
    {
        _specs = specs;
        _staticSagMeters = staticSagMeters;
        _track = track;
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

        WheelDust dust = new();
        // Effects that need the wheels (AttachWheel) are registered before BuildWheel.
        Register(_driverMotion);
        if (_tireDeformationConfiguration is { } tireConfiguration)
            _tireDeformation = Register(new VehicleTireDeformation(tireConfiguration.ToSettings(),
                [.. Enumerable.Range(0, WheelNames.Length).Select(wheel => tireConfiguration.TireMeshes![wheel])]));
        _wheels =
        [
            BuildWheel(0, true, -1f, dust),
            BuildWheel(1, true, 1f, dust),
            BuildWheel(2, false, -1f, dust),
            BuildWheel(3, false, 1f, dust)
        ];
        HoodCameraPosition = CalculateHoodCameraPosition();
        RearCameraPosition = CalculateRearCameraPosition();
        _mirrors = VehicleMirrors.Create(_model, _visualNodes?.CenterMirror, _visualNodes?.SideMirrors, _centerMirrorIsCamera);
        if (_mirrors is not null)
        {
            ApplyMirrorAdjustments();
            AddChild(_mirrors);
        }
        _wiper = Register(VehicleWiper.Create(_model, _wipersConfiguration));
        _driverMotion.Harness = VehicleHarness.Create(_model, _visualNodes?.Harness);
        _windowNet = Register(VehicleWindowNet.Create(_model, _visualNodes?.WindowNet));
        CreateKeychain();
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

    /// <summary>
    /// Interior reflection probe (<c>visual.cabinLighting</c>): inside its box the ambient light is a dark flat colour and the reflections
    /// come from the cabin instead of the sky. Child of the view, so it follows the car; <c>Once</c> captures a single time (the cabin is
    /// fixed in the vehicle frame), so there is no per-frame cost. No probe without the section or without the <c>DriverEye</c> marker.
    /// </summary>
    private void CreateCabinProbe()
    {
        _cabinProbe?.QueueFree();
        _cabinProbe = null;
        if (_cabinLighting is not { } cabin || InteriorCameraPosition is not { } eye) return;
        float[] center = cabin.Center, size = cabin.Size;
        (float r, float g, float b) = cabin.AmbientRgb();
        _cabinProbe = new ReflectionProbe
        {
            Name = "CabinProbe",
            Interior = true,
            BoxProjection = true,
            Size = new Vector3(size[0], size[1], size[2]),
            OriginOffset = Vector3.Zero,
            AmbientMode = ReflectionProbe.AmbientModeEnum.Color,
            AmbientColor = new Color(r, g, b),
            AmbientColorEnergy = cabin.AmbientEnergy,
            Intensity = cabin.ReflectionIntensity,
            UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
            Position = eye + new Vector3(center[0], center[1], center[2])
        };
        AddChild(_cabinProbe);
    }

    /// <summary>The cabin reflection probe, or null when the vehicle has no <c>visual.cabinLighting</c>.</summary>
    public ReflectionProbe? CabinProbe() => _cabinProbe;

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

    /// <param name="steeringWheelAngleRad">Steering-wheel angle, positive to the left (counter-clockwise for the driver).</param>
    internal void Present(in VehicleFrame frame, in Transform3D pose, float steeringWheelAngleRad, double delta)
    {
        GlobalTransform = pose;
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

        NVector4 compression = presentation.CompressionMeters.GetValueOrDefault();
        NVector4 slip = presentation.SlipRatio.GetValueOrDefault();
        float speed = state.LinearVelocityMps.Length();
        for (int i = 0; i < _wheels.Length; i++)
        {
            float steering = presentation.WheelSteeringAnglesRad is { } angles ? angles[i]
                : i < 2 ? presentation.RoadWheelAngleRad.GetValueOrDefault() : 0f;
            float camber = presentation.WheelCamberAnglesRad.GetValueOrDefault()[i] * (i % 2 == 0 ? -1f : 1f);
            UpdateWheel(_wheels[i], compression[i], slip[i], steering, camber, wheelSpeeds[i], speed, dt);
        }
        // After the Hub/Steering/Spin nodes are up to date: the tire deformation follows the wheel frame, not the spin.
        VehiclePresentContext context = new(in frame, _bodyMotion, dt, ViewMotionScale);
        for (int i = 0; i < _extensions.Count; i++) _extensions[i].Present(in context);
    }

    /// <summary>Verification API for tools/verify_tire_deformation.gd: number of tire meshes drawn with the deformation shader.</summary>
    public int TireDeformationMeshCount() => _tireDeformation?.ShadedMeshCount ?? 0;

    /// <summary>Verification API: tire geometry measured on the mesh (metres): x = outer radius, y = rim radius, z = half width; zero when the wheel is not deformed.</summary>
    public Vector3 TireDeformationGeometry(int wheel) =>
        _tireDeformation?.GeometryOf(wheel) is { } geometry ? new Vector3(geometry.OuterRadius, geometry.RimRadius, geometry.HalfWidth) : Vector3.Zero;

    /// <summary>Shape and measured geometry the tire of this wheel is drawn with (what the HUD draws); false when the wheel is not deformed.</summary>
    public bool TryGetTireShape(int wheel, out TireShapeParameters shape, out TireVisualGeometry geometry)
    {
        shape = default;
        geometry = default;
        return (uint)wheel < WheelNames.Length && _tireDeformation is not null && _tireDeformation.TryGetShape(wheel, out shape, out geometry);
    }

    /// <summary>Verification API: shape the HUD draws for this wheel (x radial, y lateral, z longitudinal in metres, w inclination in rad); zero when the wheel is not deformed.</summary>
    public Vector4 TireHudShape(int wheel) =>
        TryGetTireShape(wheel, out TireShapeParameters shape, out _) ? new Vector4(shape.Radial, shape.Lateral, shape.Longitudinal, shape.GroundInclinationRad) : Vector4.Zero;

    /// <summary>Verification API: rebuilds the tire deformation as if <c>visual.tireDeformation.enabled</c> had this value (off restores the original materials); false without a <c>tireDeformation</c> block.</summary>
    public bool RebuildTireDeformation(bool enabled)
    {
        if (_tireDeformation is null) return false;
        _tireDeformation.SetEnabled(enabled);
        return true;
    }

    /// <summary>
    /// Verification API: applies a deformation at once (no smoothing) to one wheel and returns what the shader receives:
    /// <c>meshes</c>, <c>shape</c>, <c>control</c>, <c>geometry</c> (instance uniforms of the first tire mesh) and the local frame (<c>axle</c>, <c>forward</c>, <c>down</c>).
    /// </summary>
    public Godot.Collections.Dictionary ForceTireDeformation(int wheel, float radial, float lateral, float longitudinal, float inclinationRad) =>
        _tireDeformation?.Force(wheel, radial, lateral, longitudinal, inclinationRad) ?? [];

    /// <summary>
    /// The published pose is the total centre of mass, which moves as the fuel burns: the body and the wheel rest
    /// positions follow it, so the model does not slide on the ground.
    /// </summary>
    private void ApplyCenterOfMass(NVector3 centerOfMass)
    {
        if (centerOfMass == default || NVector3.DistanceSquared(centerOfMass, _appliedCenterOfMass) < 1e-10f) return;
        _appliedCenterOfMass = centerOfMass;
        float axleMidpoint = -centerOfMass.X;
        _model.Position = Vector3.Down * (centerOfMass.Z - _staticSagMeters)
            + Vector3.Right * centerOfMass.Y
            + Vector3.Forward * axleMidpoint - _modelAxleMidpoint * _model.Scale;
        for (int i = 0; i < _wheels.Length; i++)
        {
            bool front = i < 2;
            float side = (i & 1) == 0 ? -1f : 1f;
            float track = front ? _specs.FrontTrackMeters : _specs.RearTrackMeters;
            float axleOffset = (front ? 0.5f : -0.5f) * _specs.WheelbaseMeters - centerOfMass.X;
            _wheels[i].RestPosition = new Vector3(side * track * 0.5f + centerOfMass.Y,
                _specs.WheelRadiusMeters - centerOfMass.Z, -axleOffset);
        }
        Vector3 shift = _model.Position - _startModelPosition;
        HoodCameraPosition = _startHoodCamera + shift;
        RearCameraPosition = _startRearCamera + shift;
        InteriorCameraPosition = _startInteriorCamera is { } interior ? interior + shift : null;
        if (_cabinProbe is not null && _cabinLighting is { } cabin && InteriorCameraPosition is { } eye)
            _cabinProbe.Position = eye + new Vector3(cabin.Center[0], cabin.Center[1], cabin.Center[2]);
    }

    private WheelView BuildWheel(int index, bool front, float side, WheelDust dust)
    {
        Node3D wheel = _wheelNodes[index];
        string wheelName = WheelNames[index];
        float track = front ? _specs.FrontTrackMeters : _specs.RearTrackMeters;
        float axleOffset = front ? _specs.FrontAxleOffsetMeters : _specs.RearAxleOffsetMeters;
        Vector3 restPosition = new(
            side * track * 0.5f + _specs.CenterOfMassLateralOffsetMeters,
            _specs.WheelRadiusMeters - _specs.CenterOfMassHeightMeters,
            -axleOffset);
        Node3D hub = new() { Name = wheelName, Position = restPosition };
        Node3D steering = new() { Name = "Steering" };
        Node3D spin = new() { Name = "Spin" };
        AddChild(hub);
        hub.AddChild(steering);
        steering.AddChild(spin);
        wheel.Reparent(spin, keepGlobalTransform: false);
        wheel.Position = Vector3.Zero;
        spin.Scale = Vector3.One * (_specs.WheelRadiusMeters / _importedWheelRadiusMeters);
        // An imported caliper follows the steering and suspension without spinning with the rim.
        wheel.GetNodeOrNull<Node3D>($"{wheelName}/{wheelName}Caliper")?.Reparent(steering);
        // Rest pose (no spin, no steering): the tire geometry is measured in the wheel frame here.
        foreach (IVehicleVisualExtension extension in _extensions) extension.AttachWheel(index, wheel, steering, wheelName);
        return new WheelView(hub, steering, spin, dust.AddEmitter(hub, _specs.WheelRadiusMeters), restPosition,
            _specs.GetSuspension(front).TravelMeters);
    }

    private void UpdateWheel(WheelView wheel, float compressionMeters, float slipRatio,
        float steeringAngle, float camber, float angularSpeed, float speed, float dt)
    {
        float compression = float.IsFinite(compressionMeters)
            ? Math.Clamp(compressionMeters, 0f, wheel.TravelMeters) : 0f;
        wheel.Hub.Position = wheel.RestPosition + Vector3.Up * compression;
        float yaw = float.IsFinite(steeringAngle) ? steeringAngle : 0f;
        float roll = float.IsFinite(camber) ? camber : 0f;
        wheel.Steering.Quaternion = new Quaternion(Vector3.Up, yaw) * new Quaternion(Vector3.Forward, roll);
        if (float.IsFinite(angularSpeed))
        {
            wheel.SpinRadians = Mathf.PosMod(wheel.SpinRadians - angularSpeed * dt, Mathf.Tau);
            wheel.Spin.Rotation = new Vector3(wheel.SpinRadians, 0f, 0f);
        }

        float dustWeight = 1f;
        if (_track is not null)
        {
            NVector3 wheelPosition = CoordinateConverter.ToIsoPosition(wheel.Hub.GlobalPosition);
            if (!_track.TryQuery(in wheelPosition, out TrackSurfaceSample surface))
                dustWeight = 0f;
            else if (surface.Surface == SurfaceType.TarmacDry)
                dustWeight = surface.SecondarySurfaceWeight;
            else if (surface.SecondarySurface == SurfaceType.TarmacDry)
                dustWeight = 1f - surface.SecondarySurfaceWeight;
        }
        WheelDust.UpdateEmission(wheel.Dust, slipRatio, speed, dustWeight);
    }

    private void ConfigureBrakeLamps()
    {
        foreach (Node node in _model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } meshInstance)
                continue;

            if (meshInstance.MaterialOverride is { } materialOverride)
            {
                if (materialOverride is StandardMaterial3D { ResourceName: "BrakeLamps" } brakeLamp)
                    meshInstance.MaterialOverride = CreateBrakeLamp(brakeLamp);
                continue;
            }

            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (meshInstance.GetActiveMaterial(surface) is StandardMaterial3D { ResourceName: "BrakeLamps" } brakeLamp)
                    meshInstance.SetSurfaceOverrideMaterial(surface, CreateBrakeLamp(brakeLamp));
            }
        }

        AddBrakeLight(_model.GetNodeOrNull<Node3D>("BrakeLightLeft"));
        AddBrakeLight(_model.GetNodeOrNull<Node3D>("BrakeLightRight"));
    }

    private StandardMaterial3D CreateBrakeLamp(StandardMaterial3D material)
    {
        StandardMaterial3D lamp = (StandardMaterial3D)material.Duplicate();
        _brakeLamps.Add(lamp);
        return lamp;
    }

    private void AddBrakeLight(Node3D? anchor)
    {
        if (anchor is null) return;
        OmniLight3D lamp = new() { LightColor = Colors.Red, OmniRange = 1f, Visible = false };
        anchor.AddChild(lamp);
        _brakeLights.Add(lamp);
    }

    private static void AddHeadlight(Node3D? anchor)
    {
        if (anchor is null) return;
        anchor.AddChild(new SpotLight3D
        {
            Rotation = new Vector3(Mathf.DegToRad(-5f), 0f, 0f),
            LightColor = new Color(1f, 0.82f, 0.61f),
            LightEnergy = 3.2f,
            SpotRange = 48f,
            SpotAngle = 24f
        });
    }

    private void AddBackfireEffect(Node3D anchor)
    {
        StandardMaterial3D flameMaterial = new()
        {
            AlbedoColor = new Color(1f, 0.25f, 0.035f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.19f, 0.025f),
            EmissionEnergyMultiplier = 3.5f
        };
        _backfireFlame = new MeshInstance3D
        {
            Name = "AntiLagFlame",
            Mesh = new SphereMesh { Radius = 0.065f, Height = 0.26f, RadialSegments = 8, Rings = 4 },
            Position = new Vector3(0f, 0f, 0.09f),
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0f, 0f),
            MaterialOverride = flameMaterial,
            Visible = false
        };
        _backfireLight = new OmniLight3D
        {
            Name = "AntiLagFlash",
            Position = new Vector3(0f, 0f, 0.12f),
            LightColor = new Color(1f, 0.28f, 0.06f),
            LightEnergy = 4.5f,
            OmniRange = 5.5f,
            Visible = false
        };
        anchor.AddChild(_backfireFlame);
        anchor.AddChild(_backfireLight);
    }

    private sealed class WheelView(Node3D hub, Node3D steering, Node3D spin, GpuParticles3D dust, Vector3 restPosition, float travelMeters)
    {
        public Node3D Hub { get; } = hub;
        public Node3D Steering { get; } = steering;
        public Node3D Spin { get; } = spin;
        public GpuParticles3D Dust { get; } = dust;
        public Vector3 RestPosition { get; set; } = restPosition;
        public float TravelMeters { get; } = travelMeters;
        public float SpinRadians { get; set; }
    }
}
