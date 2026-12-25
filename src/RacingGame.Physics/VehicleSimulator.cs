using System.Numerics;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Aero;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Track;
using RacingGame.Physics.Components;

namespace RacingGame.Physics;

/// <summary>
/// Standalone four-wheel vehicle simulation. This class has no Godot dependency and is stepped by the
/// client's dedicated fixed-step worker (400, 800, 1000 or 2000 Hz). It uses suspension spring forces, combined-slip tire forces,
/// a configurable drivetrain, braking, steering, gravity, and a symmetric chassis inertia tensor.
/// </summary>
public sealed partial class VehicleSimulator : IPhysicsTelemetrySource, IPhysicsModelSource, IDrivelineSource
{
    private const float Gravity = VehicleSpecs.Gravity;
    private const float MaxIntegrationStepSeconds = 1f / 400f;
    private const float DefaultAirDrag = 0.62f;
    internal const float DefaultWheelInertiaKgM2 = 1.35f;
    private float _wheelInertiaKgM2 = DefaultWheelInertiaKgM2;
    private readonly Vector3[] _localWheelOffsets = new Vector3[4];
    private readonly float[] _wheelAngularSpeed = new float[4];
    private readonly float[] _suspensionCompression = new float[4];
    private readonly float[] _tireSlip = new float[4];
    private readonly float[] _effectiveSlipAngles = new float[4];
    private readonly float[] _effectiveSlipRates = new float[4];
    private readonly float[] _effectiveSlips = new float[4];
    private readonly float[] _tireSaturation = new float[4];
    private readonly WheelTelemetry[] _wheelTelemetry = new WheelTelemetry[4];
    private readonly float[] _tireTempC = [20f, 20f, 20f, 20f];
    private readonly TireSpatialState _tireSpatial = new();
    private readonly TireFlatSpotState _tireFlatSpot = new();
    internal readonly TireEmissionModel TireEmission = new();
    // Wheel rotation angle in [0, 2pi) and the unwrapped angle swept by the last step (rad), for the flat-spot profile.
    private readonly float[] _wheelSpinAngle = new float[4];
    private readonly float[] _wheelSpinDelta = new float[4];
    private readonly float[] _flatSpotDeficit = new float[4];
    private VehicleSpecs _specs;
    // États du modèle physique (bloc physicsModel) : non nuls par construction ; la révision 0 de départ ne correspond à aucun modèle
    // et SetVehicleSpecs, qui refuse un véhicule sans modèle, la remplace par celle du modèle.
    private PhysicsModelState _modelState = new(Contracts.PhysicsModelRevision.Historical);
    private DiscreteBrushModel _discreteBrush = null!;
    private readonly AerodynamicsModel _aerodynamics = new();
    private ITrackQuery? _track;
    private DriverInputs _inputs;
    private Vector3 _position;
    private Vector3 _velocity;
    private Vector3 _angularVelocity;
    private Quaternion _orientation = Quaternion.Identity;
    private readonly PowertrainModel _powertrain;
    private float _backfireSnapshotRemaining;
    // Diagnostic of the last step only: recomputed every step, not part of the saved state.
    private float _combustionThrottle;
    private long _tick;
    private double _simulationTime;
    private bool _configured;
    private Vector3 _totalForce;
    private Vector3 _totalMoment;
    private int _chassisContactCount;
    private Vector3 _chassisImpulse;

    public void SetVehicleSpecs(in VehicleSpecs specs)
    {
        if (!specs.IsValid) throw new ArgumentException("VehicleSpecs are incomplete or invalid.", nameof(specs));
        if (specs.PhysicsModel is null) throw new ArgumentException("VehicleSpecs.PhysicsModel est obligatoire : l'ancien mode de calcul est retiré.", nameof(specs));
        SprungChassis.TryCreate(in specs, out SprungChassis chassis);
        Vector3 centerShift = Vector3.Transform(chassis.CenterOffset - _chassis.CenterOffset, _orientation);
        _position += centerShift;
        _velocity += Vector3.Cross(_angularVelocity, centerShift);
        bool enableUnsprung = specs.FrontUnsprungWheel.HasValue && !_specs.FrontUnsprungWheel.HasValue;
        _chassis = chassis;
        _specs = specs;
        PreparePhysicsModelState(specs.PhysicsModel);
        ConfigureBelt();
        _powertrain.Gearbox.Configure(in specs);
        _aerodynamics.Configure(in _specs, _chassis.CenterOffset);
        _wheelInertiaKgM2 = specs.WheelInertiaKgM2 ?? DefaultWheelInertiaKgM2;
        _staticStiffness = specs.TireStaticStiffness ?? DefaultStaticStiffness;
        _staticVelocityDamping = specs.TireStaticVelocityDamping ?? DefaultStaticVelocityDamping;
        ConfigureSurfaceProfiles(in specs);
        ConfigureTreadRise(in specs);
        Vector3 up = Vector3.Transform(Vector3.UnitZ, _orientation);
        for (int wheel = 0; wheel < _localWheelOffsets.Length; wheel++)
        {
            _localWheelOffsets[wheel] = specs.GetWheelOffset(wheel) - chassis.CenterOffset;
            if (!_configured) continue;
            _suspensionCompression[wheel] = Math.Clamp(_suspensionCompression[wheel], 0f, specs.GetSuspension(wheel < 2).TravelMeters);
            if (enableUnsprung)
                _wheelAxialSpeeds[wheel] = Vector3.Dot(VelocityAtOffset(Vector3.Transform(_localWheelOffsets[wheel], _orientation)), up);
        }
        ConfigureKinematics();
        _torsion = specs.ChassisTorsion;
        ConfigureSteering();
        ResetSteering();
        int maximumGear = specs.ForwardGearRatios!.Length;
        _inputs.RequestedGear = Math.Clamp(_inputs.RequestedGear, -1, maximumGear);
        if (_powertrain.Gearbox.EngagedGear > maximumGear || _powertrain.Gearbox.ShiftTargetGear > maximumGear)
            _powertrain.Gearbox.Reset(0);
        _configured = true;
        _stateSizeBytes = -1;
        _powertrain.ConfigureEngine(in specs);
        _powertrain.ResetEngine(in _specs, _configured);
        ConfigureSystems();
        ResetSystems();
        CaptureStartMass();
    }

    public void SetTrackQuery(ITrackQuery trackQuery)
    {
        _track = trackQuery ?? throw new ArgumentNullException(nameof(trackQuery));
        _barriers = trackQuery as ITrackCollisionQuery;
        _tirePatchFollowsSlope = trackQuery is ITireContactPolicy { TirePatchFollowsSlope: true };
        _kerbTeeth = (trackQuery as ITrackKerbTeeth)?.KerbTeeth;
        _slabJoints = (trackQuery as ITrackSlabJoints)?.SlabJoints;
        _roadProfile = (trackQuery as ITrackRoadProfile)?.RoadProfile;
        Array.Clear(_wheelKerbCoverage);
        Array.Clear(_wheelRoadProfileCoverage);
    }

    public void SetDriverInputs(in DriverInputs inputs)
    {
        int maxGear = _specs.ForwardGearRatios?.Length ?? 1;
        _inputs = new DriverInputs
        {
            SteeringWheelAngleRad = float.IsFinite(inputs.SteeringWheelAngleRad)
                ? Math.Clamp(inputs.SteeringWheelAngleRad, -_specs.SteeringRatio * _specs.EffectiveMaximumRoadWheelAngleRadians,
                    _specs.SteeringRatio * _specs.EffectiveMaximumRoadWheelAngleRadians) : 0f,
            Throttle = Unit(inputs.Throttle),
            Brake = Unit(inputs.Brake),
            Handbrake = Unit(inputs.Handbrake),
            AntiLagEnabled = inputs.AntiLagEnabled,
            RestartEngine = inputs.RestartEngine,
            PitLimiter = inputs.PitLimiter,
            RainLight = inputs.RainLight,
            Cockpit = inputs.Cockpit,
            ActiveAeroRequested = inputs.ActiveAeroRequested,
            PushToPass = inputs.PushToPass,
            HybridDeploy = inputs.HybridDeploy,
            HybridRegen = Unit(inputs.HybridRegen),
            ManualClutch = inputs.ManualClutch,
            DigitalClutch = inputs.DigitalClutch,
            ManualGate = inputs.ManualGate,
            Clutch = Unit(inputs.Clutch),
            RequestedGear = Math.Clamp(inputs.RequestedGear, -1, maxGear)
        };
    }

    public void ResetVehicle(in Vector3 positionMeters, in Quaternion orientation)
    {
        RestoreStartMass();
        _orientation = orientation.LengthSquared() > 1e-8f ? Quaternion.Normalize(orientation) : Quaternion.Identity;
        _position = positionMeters + Vector3.Transform(_chassis.CenterOffset, _orientation);
        _velocity = _angularVelocity = Vector3.Zero;
        Array.Clear(_footprintLoaded);
        Array.Clear(_wheelAngularSpeed);
        Array.Clear(_wheelAxialSpeeds);
        _chassisAcceleration = _chassisAngularAcceleration = default;
        Array.Clear(_suspensionCompression);
        Array.Clear(_tireSlip);
        Array.Clear(_sinkageMeters);
        Array.Clear(_soilResistanceNewtons);
        Array.Clear(_effectiveSlipAngles);
        Array.Clear(_effectiveSlipRates);
        Array.Clear(_effectiveSlips);
        Array.Clear(_tireSaturation);
        Array.Clear(_staticDeflections);
        Array.Clear(_tireDeformations);
        Array.Clear(_wheelTelemetry);
        _tireSpatial.Reset(_tireAirC, _specs.GetTireModel(true), _specs.GetTireModel(false), _tireBlanketFrontC, _tireBlanketRearC);
        for (int w = 0; w < 4; w++) _tireTempC[w] = _tireSpatial.MeanTemperature(w);
        _tireContamination.Reset();
        _tireFlatSpot.Reset();
        TireEmission.Reset();
        Array.Clear(_wheelSpinAngle);
        Array.Clear(_wheelSpinDelta);
        Array.Clear(_flatSpotDeficit);
        _totalForce = _totalMoment = Vector3.Zero;
        ClearChassisStep();
        _bodyContactCount = 0;
        ResetDamage();
        _inputs = new DriverInputs { RequestedGear = 1 };
        SeedSuspension();
        ResetSteering();
        _brakes.Reset();
        _powertrain.ResetEngine(in _specs, _configured);
        ResetSystems();
        _powertrain.Gearbox.Reset(_inputs.RequestedGear);
        _powertrain.ResetDrivetrain();
        _aerodynamics.Reset();
        ResetDriverAids();
        _powertrain.BeginSubstep();
        _backfireSnapshotRemaining = 0f;
        _tick = 0;
        _simulationTime = 0;
        _modelState.Reset(); ResetTireLayers(); UpdateRadialRates();
    }

    public void Step(float fixedDeltaSeconds) => StepCore(fixedDeltaSeconds, AeroWake.CleanAir);

    private void StepCore(float fixedDeltaSeconds, AeroWake wake)
    {
        if (!_configured || _track is null || !float.IsFinite(fixedDeltaSeconds)) return;
        if (_hasPendingContact) ApplyPendingContact();
        float dt = Math.Clamp(fixedDeltaSeconds, 1f / 8000f, 1f / 100f);
        int substeps = (int)MathF.Ceiling(dt / MaxIntegrationStepSeconds);
        ClearChassisStep();
        UpdateFuelMass();
        for (int substep = 0; substep < substeps; substep++)
            Advance(dt / substeps, wake);
        EndDamageStep(dt);
        if (_water is not null && _advancesTrackState) { _water.Step(_simulationTime, dt); _water.PublishIfDue(_simulationTime); }
        _tick++;
        _simulationTime += dt;
    }

    private static Vector3 TangentDirection(Vector3 vector, Vector3 normal)
    {
        Vector3 tangent = vector - normal * Vector3.Dot(vector, normal);
        if (tangent.LengthSquared() > 1e-6f) return Vector3.Normalize(tangent);
        Vector3 fallback = MathF.Abs(normal.X) < 0.8f ? Vector3.UnitX : Vector3.UnitY;
        return Vector3.Normalize(fallback - normal * Vector3.Dot(fallback, normal));
    }

    private static float TreadRise(float radius, float offset) =>
        radius - MathF.Sqrt(radius * radius - offset * offset);

    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
