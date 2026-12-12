using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

/// <summary>
/// Standalone four-wheel vehicle simulation. This class has no Godot dependency and is stepped by the
/// client's dedicated fixed-step worker (400, 800, 1000 or 2000 Hz). It uses suspension spring forces, combined-slip tire forces,
/// a configurable drivetrain, braking, steering, gravity, and a symmetric chassis inertia tensor.
/// </summary>
public sealed partial class VehicleSimulator : IPhysicsTelemetrySource, IPhysicsModelSource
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
    private readonly float[] _brakeDiscTempC = [20f, 20f, 20f, 20f];
    private readonly float[] _tireTempC = [20f, 20f, 20f, 20f];
    private readonly TireSpatialState _tireSpatial = new();
    private readonly TireFlatSpotState _tireFlatSpot = new();
    internal readonly TireEmissionModel TireEmission = new();
    // Wheel rotation angle in [0, 2pi) and the unwrapped angle swept by the last step (rad), for the flat-spot profile.
    private readonly float[] _wheelSpinAngle = new float[4];
    private readonly float[] _wheelSpinDelta = new float[4];
    private readonly float[] _flatSpotDeficit = new float[4];
    private VehicleSpecs _specs;
    // États du mode nouveau (bloc physicsModel) : null pour une voiture historique, qui n'exécute alors rien de plus (mêmes bits).
    private PhysicsModelState? _modelState;
    private readonly AerodynamicsModel _aerodynamics = new();
    private ITrackQuery? _track;
    private DriverInputs _inputs;
    private Vector3 _position;
    private Vector3 _velocity;
    private Vector3 _angularVelocity;
    private Quaternion _orientation = Quaternion.Identity;
    private readonly PowertrainModel _powertrain;
    private float _backfireSnapshotRemaining;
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
        SprungChassis.TryCreate(in specs, out SprungChassis chassis);
        Vector3 centerShift = Vector3.Transform(chassis.CenterOffset - _chassis.CenterOffset, _orientation);
        _position += centerShift;
        _velocity += Vector3.Cross(_angularVelocity, centerShift);
        bool enableUnsprung = specs.FrontUnsprungWheel.HasValue && !_specs.FrontUnsprungWheel.HasValue;
        _chassis = chassis;
        _specs = specs;
        PreparePhysicsModelState(specs.PhysicsModel);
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
        Array.Clear(_wheelKerbCoverage);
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
        ResetDamage();
        _inputs = new DriverInputs { RequestedGear = 1 };
        SeedSuspension();
        ResetSteering();
        Array.Fill(_brakeDiscTempC, 20f);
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
        _modelState?.Reset(); ResetTireLayers();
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

    private void Advance(float dt, AeroWake wake)
    {
        _backfireSnapshotRemaining = MathF.Max(0f, _backfireSnapshotRemaining - dt);
        _powertrain.BeginSubstep();
        float frontSpeed = (_wheelAngularSpeed[0] + _wheelAngularSpeed[1]) * 0.5f;
        float rearSpeed = (_wheelAngularSpeed[2] + _wheelAngularSpeed[3]) * 0.5f;
        float frontDriveShare = _specs.Drivetrain switch
        {
            Drivetrain.Fwd => 1f,
            Drivetrain.Rwd => 0f,
            _ when _inputs.Handbrake > _specs.CenterDiffHandbrakeThreshold => 1f,
            _ => 0.5f
        };
        float drivenWheelSpeed = frontSpeed * frontDriveShare + rearSpeed * (1f - frontDriveShare);
        GearboxInputs gearboxInputs = new(_inputs.RequestedGear, _inputs.ManualGate, _inputs.ManualClutch, _inputs.Clutch,
            _powertrain.EngineRpm, _powertrain.Limiter.CutRpm, _velocity, _orientation);
        var (shiftScale, blip, shiftClutch) = _powertrain.Gearbox.Update(in _specs, in gearboxInputs, drivenWheelSpeed, dt);
        UpdateDriverAids(frontDriveShare, dt);
        UpdatePitLimiter(dt);
        float overallRatio = GearboxModel.GearRatio(in _specs, _powertrain.Gearbox.EngagedGear) * _specs.FinalDriveRatio;
        float engineThrottle = blip >= 0f ? blip : ShapedThrottle(_inputs.Throttle) * _aids.TractionTorqueFraction * _systems.PitCap;
        float engineTorque = _powertrain.UpdateEngineCombustion(in _specs, in _inputs, engineThrottle, HasFuel, EngineMap, dt, shiftScale,
            EngineDamageTorqueScale(), EngineSeized);
        Span<float> wheelDriveTorques = stackalloc float[4];
        Span<float> resistanceTorques = stackalloc float[4];
        float steeringAngle = CentralSteeringAngle;
        bool mountCompliant = BeginMountCompliance(dt);

        Vector3 up = Vector3.Transform(Vector3.UnitZ, _orientation);
        UpdateKinematicPoses();
        (float steerSin, float steerCos) = MathF.SinCos(steeringAngle);
        Vector3 rearForward = Vector3.Transform(Vector3.UnitX, _orientation);
        Vector3 rearAxis = Vector3.Transform(Vector3.UnitY, _orientation);
        WheelSteering rear = new(rearForward, rearAxis);
        Span<WheelSteering> steering = stackalloc WheelSteering[4];
        bool steeringEnabled = _specs.Steering.HasValue;
        if (steeringEnabled)
        {
            steering[0] = GetFrontWheelSteering(0, steerSin, steerCos, _suspensionCompression[0]);
            steering[1] = GetFrontWheelSteering(1, steerSin, steerCos, _suspensionCompression[1]);
        }
        else
        {
            Vector3 forward = Vector3.Transform(new Vector3(steerCos, steerSin, 0f), _orientation);
            steering[0] = steering[1] = new WheelSteering(forward, Vector3.Cross(up, forward), Yaw: steeringAngle);
        }
        steering[2] = steering[3] = rear;
        if (_hasKinematics) ApplyKinematicOrientation(steering, steerSin, steerCos);
        if (mountCompliant) ApplyMountComplianceGeometry(steering);
        if (_damageFull) ApplyDamageGeometry(steering);

        Quaternion inverseOrientation = Quaternion.Inverse(_orientation);
        Vector3 totalMoment = Vector3.Zero;
        Vector3 airForce;
        if (_specs.Aerodynamics is { } aero)
        {
            float frontSteering = (MathF.Abs(steering[0].Yaw) + MathF.Abs(steering[1].Yaw)) * .5f;
            AeroLoads loads = _aerodynamics.Compute(in _specs, _chassis.CenterOffset, aero, in _inputs, _track!, _position,
                _orientation, _velocity, _angularVelocity, inverseOrientation, frontSteering, dt, wake, AeroDamage());
            airForce = Vector3.Transform(loads.Force, _orientation);
            totalMoment = Vector3.Transform(loads.Moment, _orientation);
        }
        else
        {
            float airSpeed = _velocity.Length();
            airForce = airSpeed > 0.05f
                ? -_velocity * ((_specs.AerodynamicDragKgPerMeter ?? DefaultAirDrag) * airSpeed) : Vector3.Zero;
        }
        Vector3 totalForce = new(0f, 0f, -_chassis.MassKg * Gravity);
        totalForce += airForce;
        Vector3 externalForce = airForce + new Vector3(0f, 0f, -_specs.MassKg * Gravity);

        Span<WheelContact> wheels = stackalloc WheelContact[4];
        Span<TireSurface> patches = stackalloc TireSurface[4 * SurfaceCount];
        patches.Clear();
        for (int wheel = 0; wheel < wheels.Length; wheel++)
        {
            wheels[wheel] = SampleWheel(wheel, up, steering[wheel].Axle, steering[wheel].Forward,
                dt, patches.Slice(wheel * SurfaceCount, SurfaceCount));
        }
        _bodyResponse = BuildBodyResponse();

        for (int wheel = 0; wheel < wheels.Length; wheel++)
        {
            bool front = wheel < 2;
            bool dynamicSuspension = _specs.GetUnsprungWheel(front).HasValue;
            WheelContact contact = wheels[wheel];
            ref readonly WheelSteering geometry = ref steering[wheel];
            Span<TireSurface> patch = patches.Slice(wheel * SurfaceCount, SurfaceCount);
            var (surface, surfaceWeight, roughness) = SummarizePatch(patch);
            float roughnessScale = 1f;
            roughness *= 1f - _wheelKerbCoverage[wheel];
            if (roughness > 0f)
            {
                Vector3 hubPosition = _position + contact.HubOffset;
                float phase = hubPosition.X * 5.3f + hubPosition.Y * 7.1f;
                roughnessScale += MathF.Sin(phase) * roughness;
            }
            roughnessScale += SoilTexture(wheel, patch, _position + contact.HubOffset,
                VelocityAtOffset(contact.HubOffset).Length());
            float forceLimit = _specs.MassKg * Gravity * 4.5f;
            float suspensionForce = Math.Clamp(ComputeSuspensionForce(wheel, contact.CompressionSpeed, dt,
                dynamicSuspension ? 1f : roughnessScale), dynamicSuspension ? -forceLimit : 0f, forceLimit);
            float normalLoad = dynamicSuspension ? MathF.Min(forceLimit, contact.NormalLoad * roughnessScale) : suspensionForce;
            float wheelRadius = _specs.WheelRadius(front);
            float radius = MathF.Max(wheelRadius * 0.5f, wheelRadius - contact.TireDeflection);
            Vector3 contactArm = contact.ContactArm;
            Vector3 contactOffset = contact.HubOffset + contactArm;
            Vector3 groundForce = contact.Normal * normalLoad;
            Vector3 pivotArm = contactArm - geometry.HubToPivot;
            bool rackWheel = _rackSteering && front;
            float normalForcePivotMoment = rackWheel ? RackMoment(wheel, contactArm, contact.Normal * normalLoad, Vector3.Zero)
                : Vector3.Dot(Vector3.Cross(pivotArm, contact.Normal * normalLoad), geometry.PivotAxis);
            float longitudinalForcePivotMoment = 0f, lateralForcePivotMoment = 0f;
            float driveTorque = _powertrain.PreviousWheelDriveTorques[wheel];
            float brakeTorque = GetWheelBrakeTorque(wheel);
            TireForces forces = default;
            _footprintLoaded[wheel] = false;
            if (normalLoad > 0f && contact.TreadWeight > 0f)
            {
                Vector3 axis = geometry.Axle;
                Vector3 pointVelocity = dynamicSuspension
                    ? contact.HubVelocity + Vector3.Cross(_angularVelocity, contactArm)
                    : VelocityAtOffset(contactOffset);
                Vector3 forward = Vector3.Normalize(Vector3.Cross(axis, contact.Normal));
                Vector3 left = Vector3.Cross(contact.Normal, forward);
                if (dynamicSuspension)
                    radius = MathF.Max(wheelRadius * 0.5f, Vector3.Dot(contactArm, Vector3.Cross(axis, forward)));
                forces = ComputeTireForces(wheel, patch, normalLoad, forward, left,
                    Vector3.Dot(pointVelocity, forward), Vector3.Dot(pointVelocity, left), radius,
                    geometry.TreadTwistDelta * Vector3.Dot(geometry.PivotAxis, contact.Normal), driveTorque, brakeTorque, dt,
                    GetInwardCamber(wheel, axis, contact.Normal));
                forces = forces with
                {
                    Longitudinal = forces.Longitudinal * contact.TreadWeight,
                    Lateral = forces.Lateral * contact.TreadWeight,
                    GripUtilization = forces.GripUtilization * contact.TreadWeight,
                    StaticWeight = forces.StaticWeight * contact.TreadWeight,
                    AligningMoment = forces.AligningMoment * contact.TreadWeight,
                    StaticTwistMoment = forces.StaticTwistMoment * contact.TreadWeight
                };
                Vector2 soilForce = StepSoil(wheel, patch, normalLoad, Vector3.Dot(pointVelocity, forward),
                    Vector3.Dot(pointVelocity, left), forces.Slip, dt);
                groundForce += forward * soilForce.X + left * soilForce.Y;
                if (_rubber is not null)
                {
                    Vector3 point = _position + contactOffset;
                    RoadProjection road = _water is null ? _rubber.Road.Project(new(point.X, point.Y)) : _wheelRoad[wheel];
                    _footprintRoad[wheel] = road;
                    Vector2 routeForward = _rubber.Road.At(road.Station).Forward;
                    float lateralSpeed = Vector3.Dot(pointVelocity, left);
                    float lateralDirection = lateralSpeed * Vector2.Dot(new(left.X, left.Y), new(-routeForward.Y, routeForward.X));
                    float longitudinalSpeed = Vector3.Dot(pointVelocity, forward);
                    float slipSpeed = _wheelAngularSpeed[wheel] * radius - longitudinalSpeed;
                    float power = MathF.Abs(forces.Longitudinal * slipSpeed) + MathF.Abs(forces.Lateral * lateralSpeed);
                    if (surface is SurfaceType.TarmacDry or SurfaceType.TarmacWet or SurfaceType.Curb)
                    {
                        _rubber.DepositFromWheel(road.Station, road.Offset, lateralDirection, power, normalLoad,
                            MathF.Abs(longitudinalSpeed) * dt, dt, _specs.GetTireModel(front).WidthMeters,
                            surface == SurfaceType.TarmacWet || patch[(int)surface].WaterDepth > 0f);
                        float shed = TakeShedContamination(wheel, out _);
                        if (shed > 0f) _rubber.DepositDebris(road.Station, road.Offset, shed);
                    }
                    else if (surface == SurfaceType.Gravel)
                        _rubber.ThrowDebris(road.Station, road.Offset, power * dt);
                }
                PassThroughWater(wheel, front, pointVelocity, dt);
                RecordFootprint(wheel, contactOffset);
                longitudinalForcePivotMoment = rackWheel ? RackMoment(wheel, contactArm, forward * (forces.Longitudinal + soilForce.X), Vector3.Zero)
                    : Vector3.Dot(Vector3.Cross(pivotArm, forward * (forces.Longitudinal + soilForce.X)), geometry.PivotAxis);
                lateralForcePivotMoment = rackWheel ? RackMoment(wheel, contactArm, left * (forces.Lateral + soilForce.Y), Vector3.Zero)
                    : Vector3.Dot(Vector3.Cross(pivotArm, left * (forces.Lateral + soilForce.Y)), geometry.PivotAxis);
                groundForce += forward * forces.Longitudinal + left * forces.Lateral;
                _tireDeformations[wheel] = BrushTireDeformation.Estimate(new(true, normalLoad, forces.Longitudinal, forces.Lateral,
                    forces.LongitudinalCarcassStiffness, forces.LateralCarcassStiffness, contact.TireDeflection,
                    contact.Normal, axis));
            }
            else
            {
                StepSoil(wheel, patch, 0f, 0f, 0f, 0f, dt);
                _tireDeformations[wheel] = default;
                _effectiveSlipAngles[wheel] = 0f;
                _effectiveSlipRates[wheel] = 0f;
                _effectiveSlips[wheel] = 0f;
                _tireSaturation[wheel] = 0f;
                _staticDeflections[wheel] = Vector3.Zero;
                if (front) _treadTwist[wheel] = 0f;
                if (_modelState is not null) ReleaseCarcass(wheel, dt);
                CoolTireTemperature(wheel, dt);
                TireEmission.NoContact(wheel);
            }

            Vector3 tireMoment = contact.Normal * forces.AligningMoment;
            float rollingAligningPivotMoment = Vector3.Dot(contact.Normal * (forces.AligningMoment - forces.StaticTwistMoment), geometry.PivotAxis);
            float staticTwistPivotMoment = Vector3.Dot(contact.Normal * forces.StaticTwistMoment, geometry.PivotAxis);
            float steeringPivotMoment = !(steeringEnabled && front) ? 0f : rackWheel ? RackMoment(wheel, contactArm, groundForce, tireMoment)
                : Vector3.Dot(Vector3.Cross(contactArm - geometry.HubToPivot, groundForce) + tireMoment, geometry.PivotAxis);
            _tireSlip[wheel] = MathF.Abs(forces.Slip);
            _wheelTelemetry[wheel] = new WheelTelemetry(normalLoad > 0f, surface, normalLoad,
                forces.Longitudinal, forces.Lateral, forces.Slip, forces.SlipAngle,
                _suspensionCompression[wheel], forces.GripUtilization, driveTorque, forces.EffectiveSlipAngle)
            {
                DominantSurfaceWeight = normalLoad > 0f ? surfaceWeight : 0f,
                SinkageMeters = _sinkageMeters[wheel],
                SoilResistanceNewtons = _soilResistanceNewtons[wheel],
                StaticGripWeight = forces.StaticWeight,
                TireDeflectionMeters = contact.TireDeflection,
                FlatSpotDepthMeters = _tireFlatSpot.DepthMeters(wheel),
                FlatSpotDeficitMeters = _flatSpotDeficit[wheel],
                TireContamination = _tireContamination.Amount(wheel),
                Emission = TireEmission.Rates(wheel),
                SuspensionSpeedMps = contact.CompressionSpeed,
                SuspensionForceNewtons = suspensionForce,
                PneumaticTrailMeters = forces.PneumaticTrail,
                AligningMomentNm = forces.AligningMoment,
                StaticTwistMomentNm = forces.StaticTwistMoment,
                AquaplaningLift01 = forces.AquaplaningLift,
                WaterDepthMeters = forces.WaterDepth,
                TireSaturation = forces.Saturation,
                SlideSpeedMps = forces.SlideSpeed,
                SteeringPivotMomentNm = steeringPivotMoment,
                NormalForcePivotMomentNm = steeringEnabled && front ? normalForcePivotMoment : 0f,
                LongitudinalForcePivotMomentNm = steeringEnabled && front ? longitudinalForcePivotMoment : 0f,
                LateralForcePivotMomentNm = steeringEnabled && front ? lateralForcePivotMoment : 0f,
                RollingAligningPivotMomentNm = steeringEnabled && front ? rollingAligningPivotMoment : 0f,
                StaticTwistPivotMomentNm = steeringEnabled && front ? staticTwistPivotMoment : 0f,
                WheelToColumnRatio = steeringEnabled && front ? geometry.WheelPerColumn : 0f,
                SteeringAngleRadians = geometry.Yaw,
                CamberAngleRadians = geometry.Camber,
                ContactPositionMeters = _position + contactOffset,
                SurfaceWeights0To3 = new Vector4(patch[0].Weight, patch[1].Weight, patch[2].Weight, patch[3].Weight),
                SurfaceWeights4To6 = new Vector3(patch[4].Weight, patch[5].Weight, patch[6].Weight)
            };
            resistanceTorques[wheel] = forces.Longitudinal * radius;
            externalForce += groundForce;
            TransferWheelForces(wheel, in contact, up, groundForce, contactOffset, suspensionForce, dt, ref totalForce, ref totalMoment, tireMoment);
            totalMoment += tireMoment;
        }
        _powertrain.StepDrivetrain(in _specs, in _inputs, in _velocity, overallRatio, engineTorque, frontDriveShare,
            1f - shiftClutch, dt, _wheelAngularSpeed, _wheelInertiaKgM2, resistanceTorques, wheelDriveTorques);
        for (int wheel = 0; wheel < wheelDriveTorques.Length; wheel++)
        {
            float torque = wheelDriveTorques[wheel];
            UpdateWheelRotation(wheel, torque, GetWheelBrakeTorque(wheel), resistanceTorques[wheel], dt);
            _wheelTelemetry[wheel] = _wheelTelemetry[wheel] with { DriveTorqueNm = torque };
        }
        _powertrain.CompleteEngineStep(in _specs, HasFuel, EngineSeized);
        UpdateSystems(dt);
        UpdateSteeringTorque(in steering[0], in steering[1], dt);
        if (_damageFull && _specs.Steering.HasValue) PublishDamagedAngles(steering);

        _totalForce = externalForce;
        _totalMoment = totalMoment;
        Vector3 localMoment = Vector3.Transform(totalMoment, inverseOrientation);
        Vector3 localAngularVelocity = Vector3.Transform(_angularVelocity, inverseOrientation);
        var (localAcceleration, localAngularAcceleration) = _bodyResponse.Solve(Vector3.Transform(totalForce, inverseOrientation),
            localMoment - Vector3.Cross(localAngularVelocity, _chassis.Inertia.Apply(localAngularVelocity)));
        _aerodynamics.RecordLateralAcceleration(localAcceleration.Y);
        Vector3 previousVelocity = _velocity;
        _velocity += Vector3.Transform(localAcceleration, _orientation) * dt;
        Vector3 linearKick = _velocity - previousVelocity;
        Vector3 angularAcceleration = Vector3.Transform(localAngularAcceleration, _orientation);
        Vector3 angularKick = angularAcceleration * dt;
        if (_hasKinematics) { _chassisAcceleration = linearKick / dt; _chassisAngularAcceleration = angularAcceleration; }
        _angularVelocity += angularKick;
        IntegrateSuspensionTravel(wheels, up, inverseOrientation, dt);
        AdvanceChassis(dt, linearKick, angularKick); StepTireSubRate(dt);

        if (_powertrain.BackfireTriggered) _backfireSnapshotRemaining = 0.12f;
    }

    private void UpdateWheelRotation(int wheel, float driveTorque, float brakeTorque, float resistanceTorque, float dt)
    {
        float wheelSpeed = _wheelAngularSpeed[wheel];
        float inertia = _specs.GetTireModel(wheel < 2).InertiaKgM2;
        float nextSpeed = PredictWheelSpeed(wheel, wheelSpeed, driveTorque, brakeTorque, resistanceTorque, dt, out float brakeDelta);
        float brakeHeatWatts = (brakeDelta * inertia / dt) * (MathF.Abs(wheelSpeed) + MathF.Abs(nextSpeed)) * 0.5f;
        if (_specs.BrakeThermal is { } thermal)
        {
            BrakeDiscThermalSpecs disc = wheel < 2 ? thermal.Front : thermal.Rear;
            _brakeDiscTempC[wheel] = (float)BrakeThermal.StepTemperature(_brakeDiscTempC[wheel], _tireAirC, brakeHeatWatts, _velocity.Length(), dt,
                disc.DiscMassKg, disc.SpecificHeatJPerKgK, disc.CoolingAreaM2, disc.ConvectionBaseWPerM2K, disc.ConvectionSpeedCoefficient,
                disc.Emissivity, disc.HeatToDiscFraction, disc.MaxTemperatureC);
        }
        else
            _brakeDiscTempC[wheel] = Math.Clamp(_brakeDiscTempC[wheel] +
                (brakeHeatWatts / 7000f - (_brakeDiscTempC[wheel] - 20f) * 0.003f) * dt, 20f, 950f);
        _wheelAngularSpeed[wheel] = nextSpeed;
        float spinDelta = nextSpeed * dt;
        _wheelSpinDelta[wheel] = spinDelta;
        _wheelSpinAngle[wheel] = MathF.IEEERemainder(_wheelSpinAngle[wheel] + spinDelta, MathF.Tau) is var a && a < 0f ? a + MathF.Tau : a;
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
