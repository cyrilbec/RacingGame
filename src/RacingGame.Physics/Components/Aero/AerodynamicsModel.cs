using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Components.Aero;

internal readonly record struct AeroElement(AeroElementSpec Spec, Vector3 Arm, int Group);
internal readonly record struct AirFlow(Vector3 Direction, float Pressure, float BetaDeg, float YawWeight)
{
    public Vector3 LiftDirection => Vector3.UnitZ - Direction * Direction.Z;

    public static AirFlow At(Vector3 velocity, float halfDensity)
    {
        float speedSquared = velocity.LengthSquared();
        if (speedSquared <= 1e-12f) return default;
        float horizontalSquared = velocity.X * velocity.X + velocity.Y * velocity.Y;
        // Yaw is undefined for purely vertical flow. Blend its effects to zero below 1 m/s.
        float beta = horizontalSquared > 1e-12f
            ? MathF.Atan2(-velocity.Y, velocity.X) * (180f / MathF.PI) : 0f;
        return new(velocity / MathF.Sqrt(speedSquared), halfDensity * speedSquared * AerodynamicsModel.Smooth(speedSquared),
            beta, AerodynamicsModel.Smooth(horizontalSquared));
    }
}

/// <summary>Damage factors of the aerodynamics: 1 and 0 are the intact vehicle, so the loads stay bit-identical.</summary>
internal readonly record struct AeroDamageFactors(float FrontDownforceScale, float RearDownforceScale, float DragScale,
    float BalanceShift, float DuctScale)
{
    public static AeroDamageFactors Intact => new(1f, 1f, 1f, 0f, 1f);
}

internal struct AeroLoads
{
    public Vector3 Force, Moment;
    public float Drag, FrontDownforce, RearDownforce, Stall;
    public float Flex;

    public void Add(Vector3 arm, Vector3 force, float drag, float frontShare)
    {
        Force += force;
        Moment += Vector3.Cross(arm, force);
        Drag += drag;
        FrontDownforce -= force.Z * frontShare;
        RearDownforce -= force.Z * (1f - frontShare);
    }
}

/// <summary>Aerodynamic state and loads: atmosphere, active-aero openings, stall, previous lateral acceleration, telemetry.</summary>
internal sealed class AerodynamicsModel
{
    private AtmosphereSpecs _atmosphere = AtmosphereSpecs.Standard;
    private AeroElement[] _aeroElements = [];
    private float[] _aeroElementStall = [];
    private float[] _aeroOpenings = [];
    private Vector3 _aeroBodyArm, _aeroDamping, _aeroMapDragArm, _aeroPlanformArm;
    private readonly Vector3[] _aeroCornerArms = new Vector3[4];
    private float _aeroMapStall, _aeroPreviousLateralAcceleration;
    // Lagged shape of the map (coefficient, front balance, front and rear wake factor); valid once _aeroFlowLagReady.
    private Vector4 _aeroFlowLag;
    private bool _aeroFlowLagReady;
    private int _aeroMapGroup;
    private readonly AeroMapInterpolator _mapInterpolator = new();
    private AeroTelemetry? _aeroTelemetry;

    public AtmosphereSpecs Atmosphere => _atmosphere;
    /// <summary>Number of active-aero groups.</summary>
    public int OpeningCount => _aeroOpenings.Length;
    public AeroTelemetry? Telemetry => _aeroTelemetry;
    /// <summary>Drag area of the last step, F_drag / q (m2); 0 under 5 m/s or without aerodynamics.</summary>
    public float DragAreaM2 { get; private set; }

    private static float WakePressure(float deficit) => (1f - deficit) * (1f - deficit);
    private static float WakeTurbulence(float sensitivity, float deficit) => MathF.Max(0f, 1f - sensitivity * deficit);
    public ActiveAeroState ActiveAero => _aeroTelemetry?.ActiveAero ?? new ActiveAeroState(_aeroOpenings.Length, default);

    public void SetAtmosphere(AtmosphereSpecs atmosphere) => _atmosphere = atmosphere;

    /// <summary>Replaces the wind of the atmosphere; the density stays.</summary>
    public void SetWind(Vector3 velocityMps) => _atmosphere = _atmosphere with { WindVelocityMps = velocityMps };

    /// <summary>Records the lateral acceleration of the step, read by the active-aero activation of the next one.</summary>
    public void RecordLateralAcceleration(float lateralAcceleration)
    {
        if (_aeroOpenings.Length > 0) _aeroPreviousLateralAcceleration = lateralAcceleration;
    }

    public void Configure(in VehicleSpecs specs, Vector3 chassisCenterOffset)
    {
        if (specs.Aerodynamics is not { Body: { } body } aero)
        {
            _aeroElements = [];
            _aeroElementStall = [];
            _aeroOpenings = [];
            Reset();
            return;
        }

        Vector3 center = AerodynamicCenter(in specs, chassisCenterOffset);
        _aeroBodyArm = ReadVector(body.PositionMeters) - center;
        _aeroPlanformArm = PlanformArm(body, center);
        _aeroDamping = ReadVector(body.RotationDampingMeterSeconds);
        _aeroElements = aero.Elements.Where(element => aero.AeroMap is null || element.AddWithAeroMap)
            .Select(element => new AeroElement(element, ReadVector(element.PositionMeters) - center,
                FindGroup(element.ActiveGroup))).ToArray();
        _aeroElementStall = new float[_aeroElements.Length];
        _aeroOpenings = new float[aero.ActiveAero.Length];
        _aeroMapGroup = FindGroup(aero.AeroMap?.ActiveGroup);
        _mapInterpolator.Build(aero.AeroMap);
        _aeroMapDragArm = new Vector3(0f, 0f, (aero.FrontReferenceHeightMeters + aero.RearReferenceHeightMeters) * .5f) - center;
        for (int corner = 0; corner < 4; corner++)
        {
            bool front = corner < 2;
            float side = (corner & 1) == 0 ? .5f : -.5f;
            _aeroCornerArms[corner] = new Vector3((front ? .5f : -.5f) * specs.WheelbaseMeters,
                side * (front ? specs.FrontTrackMeters : specs.RearTrackMeters),
                front ? aero.FrontReferenceHeightMeters : aero.RearReferenceHeightMeters) - center;
        }
        Reset();

        int FindGroup(string? id) => id is null ? -1 : Array.FindIndex(aero.ActiveAero, group => group.Id == id);
    }

    private static Vector3 AerodynamicCenter(in VehicleSpecs specs, Vector3 chassisCenterOffset)
    {
        float frontSag = specs.EstimateStaticRideHeight(true).RideHeightLossMeters;
        float rearSag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        float sag = float.Lerp(rearSag, frontSag, specs.FrontWeightDistribution);
        return specs.CenterOfMassFromAxleMidpointMeters + chassisCenterOffset - Vector3.UnitZ * sag;
    }

    /// <summary>Recomputes the arms to the centre of mass without touching the stall, opening or other state.</summary>
    public void UpdateArms(in VehicleSpecs specs, Vector3 chassisCenterOffset)
    {
        if (specs.Aerodynamics is not { Body: { } body } aero) return;
        Vector3 center = AerodynamicCenter(in specs, chassisCenterOffset);
        _aeroBodyArm = ReadVector(body.PositionMeters) - center;
        _aeroPlanformArm = PlanformArm(body, center);
        for (int index = 0; index < _aeroElements.Length; index++)
            _aeroElements[index] = _aeroElements[index] with { Arm = ReadVector(_aeroElements[index].Spec.PositionMeters) - center };
        _aeroMapDragArm = new Vector3(0f, 0f, (aero.FrontReferenceHeightMeters + aero.RearReferenceHeightMeters) * .5f) - center;
        for (int corner = 0; corner < 4; corner++)
        {
            bool front = corner < 2;
            float side = (corner & 1) == 0 ? .5f : -.5f;
            _aeroCornerArms[corner] = new Vector3((front ? .5f : -.5f) * specs.WheelbaseMeters,
                side * (front ? specs.FrontTrackMeters : specs.RearTrackMeters),
                front ? aero.FrontReferenceHeightMeters : aero.RearReferenceHeightMeters) - center;
        }
    }

    private static Vector3 ReadVector(float[] values) => new(values[0], values[1], values[2]);

    private static Vector3 PlanformArm(AeroBodySpec body, Vector3 center) =>
        ReadVector(body.PlanformCentroidMeters.Length == 3 ? body.PlanformCentroidMeters : body.PositionMeters) - center;

    public void Reset()
    {
        Array.Clear(_aeroElementStall);
        Array.Clear(_aeroOpenings);
        _aeroMapStall = _aeroPreviousLateralAcceleration = 0f;
        _aeroFlowLag = default;
        _aeroFlowLagReady = false;
        _aeroTelemetry = null;
    }

    // Not saved: _atmosphere, the element and body arms, the damping and the corner arms are configuration (the arms follow the fuel mass
    // through UpdateArms, called when the mass is rebuilt by the load), and _aeroMapGroup is fixed by Configure.
    internal void Save(ref StateWriter w)
    {
        w.WriteArray(_aeroElementStall); w.WriteArray(_aeroOpenings);
        w.Write(_aeroMapStall); w.Write(_aeroPreviousLateralAcceleration);
        w.WriteStruct(_aeroFlowLag); w.Write(_aeroFlowLagReady);
        w.WriteNullable(_aeroTelemetry);
    }

    internal void Load(ref StateReader r)
    {
        r.ReadArray(_aeroElementStall); r.ReadArray(_aeroOpenings);
        _aeroMapStall = r.ReadSingle(); _aeroPreviousLateralAcceleration = r.ReadSingle();
        _aeroFlowLag = r.ReadStruct<Vector4>(); _aeroFlowLagReady = r.ReadBoolean();
        _aeroTelemetry = r.ReadNullable<AeroTelemetry>();
    }

    private ActiveAeroState ReadActiveAero()
    {
        Vector4 openings = default;
        for (int group = 0; group < _aeroOpenings.Length; group++) openings[group] = _aeroOpenings[group];
        return new(_aeroOpenings.Length, openings);
    }

    public AeroLoads Compute(in VehicleSpecs specs, Vector3 chassisCenterOffset, AerodynamicsSpec aero, in DriverInputs inputs,
        ITrackQuery track, Vector3 position, Quaternion orientation, Vector3 velocity, Vector3 angularVelocity,
        Quaternion inverse, float steering, float dt, AeroWake wake, in AeroDamageFactors damage)
    {
        float duct = aero.CoolingDrag.DuctOpening * damage.DuctScale;
        Vector3 localAirVelocity = Vector3.Transform(velocity - _atmosphere.WindVelocityMps, inverse);
        Vector3 rotation = Vector3.Transform(angularVelocity, inverse);
        float halfDensity = .5f * _atmosphere.AirDensityKgPerM3;
        AirFlow centerFlow = AirFlow.At(localAirVelocity, halfDensity);
        AirFlow FlowAt(Vector3 arm) => AirFlow.At(localAirVelocity + Vector3.Cross(rotation, arm), halfDensity);

        UpdateActiveAero(aero.ActiveAero, in inputs, Vector3.Dot(velocity, Vector3.Transform(Vector3.UnitX, orientation)), dt);

        byte groundMask = 0;
        Vector4 heights = default;
        for (int corner = 0; corner < 4; corner++)
        {
            heights[corner] = GroundClearance(_aeroCornerArms[corner], track, position, orientation, out bool hasSurface);
            if (!hasSurface) heights[corner] = MathF.Max(10f, aero.AeroMap?.GroundEffectFadeMeters ?? 0f);
            if (hasSurface) groundMask |= (byte)(1 << corner);
        }
        float frontHeight = (heights.X + heights.Y) * .5f;
        float rearHeight = (heights.Z + heights.W) * .5f;
        AeroLoads loads = new() { Flex = 1f };

        AeroBodySpec body = aero.Body!;
        AirFlow bodyFlow = FlowAt(_aeroBodyArm);
        AeroBodyYawPoint yaw = BodyPolar(body.YawPolar, bodyFlow.BetaDeg);
        float pressureArea = bodyFlow.Pressure * body.AreaM2;
        bool wakeDeficit = wake.HasDeficit;
        if (wakeDeficit) pressureArea *= WakePressure(wake.CenterDeficit);
        float drag = pressureArea * wake.DragScale *
            (body.DragCoefficient * float.Lerp(1f, yaw.DragFactor, bodyFlow.YawWeight) +
                duct * aero.CoolingDrag.DragCoefficient) * damage.DragScale;
        Vector3 lift = bodyFlow.LiftDirection * (pressureArea * wake.DownforceScale * body.LiftCoefficient *
            float.Lerp(1f, yaw.LiftFactor, bodyFlow.YawWeight));
        Vector3 side = Vector3.UnitY * (pressureArea * yaw.SideCoefficient * bodyFlow.YawWeight);
        loads.Add(_aeroBodyArm, -drag * bodyFlow.Direction + side, drag, FrontShare(_aeroBodyArm, in specs, chassisCenterOffset));
        Vector3 liftArm = _aeroBodyArm;
        if (aero.AeroMap is null)
            liftArm.X += duct * aero.CoolingDrag.FrontBalanceOffset * specs.WheelbaseMeters;
        loads.Add(liftArm, lift, 0f, FrontShare(liftArm, in specs, chassisCenterOffset));
        loads.Moment += Vector3.UnitZ * (pressureArea * body.MomentReferenceLengthMeters *
            yaw.YawMomentCoefficient * bodyFlow.YawWeight) - rotation * _aeroDamping * (centerFlow.Pressure * body.AreaM2);

        for (int i = 0; i < _aeroElements.Length; i++)
        {
            AeroElement element = _aeroElements[i];
            AeroElementSpec spec = element.Spec;
            AirFlow flow = FlowAt(element.Arm);
            float heightFactor = 1f;
            float rideStall = 0f;
            if (spec.GroundEffectFadeMeters > 0f || spec.StallRideHeightMeters > 0f)
            {
                float height = GroundClearance(element.Arm, track, position, orientation, out _);
                rideStall = RideStall(spec.StallRideHeightMeters, spec.StallTransitionMeters, height);
                if (spec.GroundEffectFadeMeters > 0f)
                {
                    float fade = Smooth((spec.GroundEffectFadeMeters - height) /
                        (spec.GroundEffectFadeMeters - spec.OptimalRideHeightMeters));
                    float peak = Smooth(height / spec.OptimalRideHeightMeters);
                    heightFactor = float.Lerp(spec.AirborneDownforceFraction, 1f + spec.GroundEffectGain * peak, fade);
                }
            }
            float retained = UpdateFlow(spec, flow, rideStall, dt, ref _aeroElementStall[i], ref loads, out float flex);
            var (dragScale, liftScale) = ActiveScales(aero.ActiveAero, element.Group);
            pressureArea = flow.Pressure * spec.AreaM2 * spec.TrimScale * flex;
            float turbulence = 1f;
            if (wakeDeficit)
            {
                float t = Math.Clamp(FrontShare(element.Arm, in specs, chassisCenterOffset), 0f, 1f);
                float deficit = float.Lerp(wake.RearDeficit, wake.FrontDeficit, t);
                pressureArea *= WakePressure(deficit);
                turbulence = WakeTurbulence(spec.WakeSensitivity, deficit);
            }
            drag = pressureArea * spec.DragCoefficient * dragScale * wake.DragScale * damage.DragScale;
            float downforce = pressureArea * spec.DownforceCoefficient * liftScale * heightFactor *
                retained * wake.DownforceScale * turbulence *
                ElementDamageScale(in damage, FrontShare(element.Arm, in specs, chassisCenterOffset));
            loads.Add(element.Arm, -drag * flow.Direction - downforce * flow.LiftDirection,
                drag, FrontShare(element.Arm, in specs, chassisCenterOffset));
        }

        if (body.PlanformAreaM2 > 0f)
        {
            // Crossflow of the planform: odd in the body-axis normal air speed w, so it only matters in flight and at large pitch.
            Vector3 planformAir = localAirVelocity + Vector3.Cross(rotation, _aeroPlanformArm);
            float crossflow = -halfDensity * body.CrossflowDragCoefficient * body.PlanformAreaM2 * planformAir.Z *
                MathF.Abs(planformAir.Z) * Smooth(planformAir.LengthSquared());
            loads.Add(_aeroPlanformArm, Vector3.UnitZ * crossflow, 0f, FrontShare(_aeroPlanformArm, in specs, chassisCenterOffset));
        }

        if (aero.AeroMap is { } map)
            AddMapLoads(in specs, chassisCenterOffset, aero, map, localAirVelocity, rotation, halfDensity, heights, groundMask,
                frontHeight, rearHeight, steering, dt, wake, in damage, ref loads);

        float dynamicPressure = halfDensity * localAirVelocity.LengthSquared();
        DragAreaM2 = localAirVelocity.LengthSquared() < 25f ? 0f : loads.Drag / dynamicPressure;
        float totalDownforce = loads.FrontDownforce + loads.RearDownforce;
        _aeroTelemetry = new(_atmosphere.AirDensityKgPerM3, halfDensity * localAirVelocity.LengthSquared(), localAirVelocity,
            centerFlow.BetaDeg * (MathF.PI / 180f), heights, groundMask, frontHeight, rearHeight,
            loads.Drag, loads.FrontDownforce, loads.RearDownforce, loads.Force.Y,
            MathF.Abs(totalDownforce) > 1e-3f ? Math.Clamp(loads.FrontDownforce / totalDownforce, 0f, 1f) : null,
            loads.Force, loads.Moment, loads.Stall, loads.Flex, ReadActiveAero());
        return loads;
    }

    private void AddMapLoads(in VehicleSpecs specs, Vector3 chassisCenterOffset, AerodynamicsSpec aero, AeroMapSpec map, Vector3 velocity, Vector3 rotation,
        float halfDensity, Vector4 heights, byte groundMask, float frontHeight, float rearHeight,
        float steering, float dt, AeroWake wake, in AeroDamageFactors damage, ref AeroLoads loads)
    {
        AeroMapCell cell = _mapInterpolator.Sample(map, frontHeight, rearHeight);

        float ground = 1f - Smooth((MathF.Max(frontHeight, rearHeight) - map.GroundEffectFadeStartMeters) /
            (map.GroundEffectFadeMeters - map.GroundEffectFadeStartMeters));
        float floor = MathF.Min(MathF.Min(heights.X, heights.Y), MathF.Min(heights.Z, heights.W));
        AirFlow flow = AirFlow.At(velocity + Vector3.Cross(rotation, _aeroMapDragArm), halfDensity);
        float retained = UpdateFlow(map, flow, ground * RideStall(map.StallRideHeightMeters, map.StallTransitionMeters, floor),
            dt, ref _aeroMapStall, ref loads, out float flex);
        AeroMapYawPoint yaw = _mapInterpolator.Polar(map.YawPolar, MathF.Abs(flow.BetaDeg));
        float balance = Math.Clamp(cell.FrontBalance + yaw.FrontBalanceOffset * flow.YawWeight +
            aero.CoolingDrag.DuctOpening * damage.DuctScale * aero.CoolingDrag.FrontBalanceOffset + damage.BalanceShift, 0f, 1f);
        var (activeDrag, activeLift) = ActiveScales(aero.ActiveAero, _aeroMapGroup);
        bool wakeDeficit = wake.HasDeficit;
        float drag = flow.Pressure * aero.Body!.AreaM2 * map.DragScale * flex * activeDrag * wake.DragScale * damage.DragScale *
            float.Lerp(map.AirborneDragCoefficient ?? cell.DragCoefficient, cell.DragCoefficient, ground);
        if (wakeDeficit) drag *= WakePressure(wake.CenterDeficit);
        loads.Add(_aeroMapDragArm, -drag * flow.Direction, drag, FrontShare(_aeroMapDragArm, in specs, chassisCenterOffset));

        float frontRoll = (groundMask & 3) == 3 ? MathF.Atan((heights.X - heights.Y) / specs.FrontTrackMeters) : 0f;
        float rearRoll = (groundMask & 12) == 12 ? MathF.Atan((heights.Z - heights.W) / specs.RearTrackMeters) : 0f;
        float roll = (frontRoll + rearRoll) * .5f;
        float grip = 1f / (1f + map.RollLossPerRadian * MathF.Abs(roll) +
            map.SteeringLossPerRadian * steering);
        float shape = float.Lerp(map.AirborneDownforceCoefficient, cell.DownforceCoefficient * grip, ground) *
            float.Lerp(1f, yaw.DownforceRetention, flow.YawWeight);
        float frontWake = 1f, rearWake = 1f;
        if (wakeDeficit)
        {
            frontWake = WakePressure(wake.FrontDeficit) * WakeTurbulence(map.WakeSensitivityFront, wake.FrontDeficit);
            rearWake = WakePressure(wake.RearDeficit) * WakeTurbulence(map.WakeSensitivityRear, wake.RearDeficit);
        }
        if (map.FlowLagLengthMeters > 0f)
        {
            Vector4 target = new(shape, balance, frontWake, rearWake);
            LagFlow(target, (velocity + Vector3.Cross(rotation, _aeroMapDragArm)).Length(), map.FlowLagLengthMeters, dt);
            shape = _aeroFlowLag.X;
            balance = _aeroFlowLag.Y;
            frontWake = _aeroFlowLag.Z;
            rearWake = _aeroFlowLag.W;
        }
        float liftCoefficient = shape * retained;
        float leftFront = Math.Clamp(.5f - ground * frontRoll * map.RollSplitPerRadian, 0f, 1f);
        float leftRear = Math.Clamp(.5f - ground * rearRoll * map.RollSplitPerRadian, 0f, 1f);
        float scale = aero.Body.AreaM2 * liftCoefficient * activeLift * wake.DownforceScale;
        for (int corner = 0; corner < 4; corner++)
        {
            bool front = corner < 2;
            float left = front ? leftFront : leftRear;
            float share = (front ? balance : (1f - balance) * map.RearDownforceScale) *
                ((corner & 1) == 0 ? left : 1f - left);
            Vector3 arm = _aeroCornerArms[corner];
            AirFlow localFlow = AirFlow.At(velocity + Vector3.Cross(rotation, arm), halfDensity);
            float localFlex = FlexFactor(map, localFlow.Pressure);
            loads.Flex = MathF.Min(loads.Flex, localFlex);
            float downforce = localFlow.Pressure * scale * share * localFlex * (front ? damage.FrontDownforceScale : damage.RearDownforceScale);
            if (wakeDeficit || map.FlowLagLengthMeters > 0f) downforce *= front ? frontWake : rearWake;
            loads.Add(arm, -downforce * localFlow.LiftDirection, 0f, front ? 1f : 0f);
        }
    }

    /// <summary>
    /// Lag of the map shape in distance: exact exponential of constant L / V, V floored so that the lag stays finite at a standstill (where the
    /// pressure is nil anyway). A steady target leaves the state at the target; the first call after a reset starts on it.
    /// </summary>
    private void LagFlow(Vector4 target, float airSpeed, float lengthMeters, float dt)
    {
        if (!_aeroFlowLagReady)
        {
            _aeroFlowLag = target;
            _aeroFlowLagReady = true;
            return;
        }
        float travelled = MathF.Max(airSpeed, FlowLagMinimumSpeedMps) * dt;
        _aeroFlowLag = target + (_aeroFlowLag - target) * MathF.Exp(-travelled / lengthMeters);
    }

    private const float FlowLagMinimumSpeedMps = 10f;

    /// <summary>Downforce scale of an element: the front scale at the front axle, the rear scale at the rear axle (exactly 1 when intact).</summary>
    private static float ElementDamageScale(in AeroDamageFactors damage, float frontShare) =>
        damage.FrontDownforceScale == damage.RearDownforceScale ? damage.FrontDownforceScale
            : float.Lerp(damage.RearDownforceScale, damage.FrontDownforceScale, Math.Clamp(frontShare, 0f, 1f));

    private static float GroundClearance(Vector3 arm, ITrackQuery track, Vector3 position, Quaternion orientation, out bool hasSurface)
    {
        Vector3 point = position + Vector3.Transform(arm, orientation);
        hasSurface = track.TryQuery(in point, out var surface);
        return hasSurface ? point.Z - surface.HeightMeters : float.PositiveInfinity;
    }

    private static float FrontShare(Vector3 arm, in VehicleSpecs specs, Vector3 chassisCenterOffset) =>
        (arm.X + chassisCenterOffset.X - specs.RearAxleOffsetMeters) / specs.WheelbaseMeters;

    private void UpdateActiveAero(ActiveAeroGroupSpec[] groups, in DriverInputs inputs, float forwardSpeed, float dt)
    {
        for (int i = 0; i < groups.Length; i++)
        {
            ActiveAeroGroupSpec group = groups[i];
            float brake = MathF.Max(inputs.Brake, inputs.Handbrake);
            bool requested = group.Activation switch
            {
                AeroActivation.Brake => brake >= group.BrakeThreshold,
                AeroActivation.Automatic => brake < group.BrakeThreshold,
                _ => inputs.ActiveAeroRequested && brake < group.BrakeThreshold
            };
            bool deploy = requested && forwardSpeed > 0f && forwardSpeed >= group.MinSpeedMps &&
                inputs.Throttle >= group.MinThrottle &&
                MathF.Abs(_aeroPreviousLateralAcceleration) <= group.MaxLateralAccelerationMps2;
            float travel = dt / group.SlewTimeSeconds;
            _aeroOpenings[i] = Math.Clamp(_aeroOpenings[i] + (deploy ? travel : -travel), 0f, 1f);
        }
    }

    private (float Drag, float Lift) ActiveScales(ActiveAeroGroupSpec[] groups, int index) => index < 0 ? (1f, 1f)
        : (float.Lerp(1f, groups[index].DragMultiplier, _aeroOpenings[index]),
            float.Lerp(1f, groups[index].DownforceMultiplier, _aeroOpenings[index]));

    private static float UpdateFlow(AeroFlowSpec spec, AirFlow flow, float rideStall, float dt,
        ref float stall, ref AeroLoads loads, out float flex)
    {
        float yawStall = flow.YawWeight * Smooth((MathF.Abs(flow.BetaDeg) - spec.YawStallAngleDeg) / spec.YawStallTransitionDeg);
        float target = MathF.Max(rideStall, yawStall);
        if (target != stall)
        {
            float time = target > stall ? spec.StallTimeSeconds : spec.ReattachTimeSeconds;
            stall = float.Lerp(target, stall, MathF.Exp(-dt / time));
        }
        flex = FlexFactor(spec, flow.Pressure);
        loads.Stall = MathF.Max(loads.Stall, stall);
        loads.Flex = MathF.Min(loads.Flex, flex);
        return float.Lerp(1f, spec.StalledDownforceRetention, stall);
    }

    private static float FlexFactor(AeroFlowSpec spec, float pressure) =>
        1f - spec.MaxFlexReduction * (1f - 1f / (1f + spec.FlexRatePerKPa * .001f * pressure));

    private static float RideStall(float threshold, float transition, float height) =>
        threshold > 0f ? Smooth((threshold - height) / transition) : 0f;

    internal static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static AeroBodyYawPoint BodyPolar(AeroBodyYawPoint[] points, float beta)
    {
        if (points.Length == 0) return new(beta, 1f, 1f, 0f, 0f);
        int index = 1;
        while (index < points.Length - 1 && beta > points[index].AngleDeg) index++;
        AeroBodyYawPoint a = points[index - 1], b = points[index];
        float t = Math.Clamp((beta - a.AngleDeg) / (b.AngleDeg - a.AngleDeg), 0f, 1f);
        return new(beta, float.Lerp(a.DragFactor, b.DragFactor, t), float.Lerp(a.LiftFactor, b.LiftFactor, t),
            float.Lerp(a.SideCoefficient, b.SideCoefficient, t), float.Lerp(a.YawMomentCoefficient, b.YawMomentCoefficient, t));
    }
}
