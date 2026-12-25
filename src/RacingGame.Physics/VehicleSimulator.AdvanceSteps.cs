using System.Numerics;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Aero;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Track;
using RacingGame.Physics.Components;

namespace RacingGame.Physics;

// Sous-étapes de Advance, dans l'ordre du pas : boîte, géométrie de direction, aéro, roues (échantillonnage, pneus, télémétrie),
// transmission, intégration de la caisse.
public sealed partial class VehicleSimulator
{
    // Durée d'affichage du cliché de retour de flamme après un déclenchement (s).
    private const float BackfireSnapshotSeconds = 0.12f;
    // Seuil de vitesse de l'air sous lequel la traînée par défaut est nulle (m/s).
    private const float MinDragAirSpeedMps = 0.05f;
    // Plafond de la force de suspension et de la charge normale, en multiple du poids statique du véhicule (sans unité).
    private const float WheelForceLimitWeights = 4.5f;
    // Fraction minimale du rayon de roue conservée sous écrasement du pneu (sans unité).
    private const float MinTireRadiusFraction = 0.5f;

    private void Advance(float dt, AeroWake wake)
    {
        UpdateRadialRates();
        _backfireSnapshotRemaining = MathF.Max(0f, _backfireSnapshotRemaining - dt);
        _powertrain.BeginSubstep();
        StepGearboxAndEngine(dt, out float frontDriveShare, out float shiftClutch, out float overallRatio, out float engineTorque);
        Span<float> wheelDriveTorques = stackalloc float[4];
        Span<float> resistanceTorques = stackalloc float[4];
        float steeringAngle = CentralSteeringAngle;
        bool mountCompliant = BeginMountCompliance(dt);

        Vector3 up = Vector3.Transform(Vector3.UnitZ, _orientation);
        UpdateKinematicPoses();
        Span<WheelSteering> steering = stackalloc WheelSteering[4];
        BuildWheelSteering(steering, steeringAngle, up, mountCompliant);

        Quaternion inverseOrientation = Quaternion.Inverse(_orientation);
        Vector3 airForce = ComputeAirForce(steering, inverseOrientation, dt, wake, out Vector3 totalMoment);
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
        for (int wheel = 0; wheel < wheels.Length; wheel++) _wheelCompressionSpeeds[wheel] = wheels[wheel].CompressionSpeed;
        _bodyResponse = BuildBodyResponse();

        BeginTorsionStep();
        if (_belt.AnyActive) _belt.PrimeRotation(_wheelAngularSpeed);
        for (int wheel = 0; wheel < wheels.Length; wheel++)
        {
            resistanceTorques[wheel] = StepWheel(wheel, in wheels[wheel], patches.Slice(wheel * SurfaceCount, SurfaceCount),
                in steering[wheel], up, dt, ref totalForce, ref totalMoment, ref externalForce);
        }
        StepDrivetrainAndWheels(dt, overallRatio, engineTorque, frontDriveShare, shiftClutch, resistanceTorques, wheelDriveTorques);
        UpdateSystems(dt);
        Vector3 rotorReaction = RotorReaction(steering, inverseOrientation, dt);
        UpdateSteeringTorque(in steering[0], in steering[1], dt);
        if (_damageFull && _specs.Steering.HasValue) PublishDamagedAngles(steering);

        StepFuelSlosh(dt, ref totalForce, ref totalMoment);
        IntegrateBody(wheels, up, inverseOrientation, dt, externalForce, totalForce, totalMoment, rotorReaction);

        if (_powertrain.BackfireTriggered) _backfireSnapshotRemaining = BackfireSnapshotSeconds;
    }

    // Boîte de vitesses, aides, limiteur de stands et couple moteur ; renvoie la répartition avant, l'embrayage de passage, le rapport total et le couple.
    private void StepGearboxAndEngine(float dt, out float frontDriveShare, out float shiftClutch, out float overallRatio, out float engineTorque)
    {
        float frontSpeed = (_wheelAngularSpeed[0] + _wheelAngularSpeed[1]) * 0.5f;
        float rearSpeed = (_wheelAngularSpeed[2] + _wheelAngularSpeed[3]) * 0.5f;
        frontDriveShare = _specs.Drivetrain switch
        {
            Drivetrain.Fwd => 1f,
            Drivetrain.Rwd => 0f,
            _ when _inputs.Handbrake > _specs.CenterDiffHandbrakeThreshold => 1f,
            _ => 0.5f
        };
        float drivenWheelSpeed = frontSpeed * frontDriveShare + rearSpeed * (1f - frontDriveShare);
        GearboxInputs gearboxInputs = new(_inputs.RequestedGear, _inputs.ManualGate, _inputs.ManualClutch, _inputs.Clutch,
            _powertrain.EngineRpm, _powertrain.Limiter.CutRpm, _velocity, _orientation,
            ShapedThrottle(_inputs.Throttle) * _aids.TractionTorqueFraction * _systems.PitCap);
        var (shiftScale, blip, clutch) = _powertrain.Gearbox.Update(in _specs, in gearboxInputs, drivenWheelSpeed, dt);
        shiftClutch = clutch;
        UpdateDriverAids(frontDriveShare, dt);
        UpdatePitLimiter(dt);
        overallRatio = GearboxModel.GearRatio(in _specs, _powertrain.Gearbox.EngagedGear) * _specs.FinalDriveRatio;
        float engineThrottle = blip >= 0f ? blip : ShapedThrottle(_inputs.Throttle) * _aids.TractionTorqueFraction * _systems.PitCap;
        _combustionThrottle = Math.Clamp(engineThrottle, 0f, 1f) * Math.Clamp(shiftScale, 0f, 1f);
        engineTorque = _powertrain.UpdateEngineCombustion(in _specs, in _inputs, engineThrottle, HasFuel, EngineMap, dt, shiftScale,
            EngineDamageTorqueScale(), EngineSeized);
    }

    // Repères de direction des quatre roues (train avant direct ou à crémaillère, train arrière), puis cinématique, compliance et dégâts.
    private void BuildWheelSteering(Span<WheelSteering> steering, float steeringAngle, Vector3 up, bool mountCompliant)
    {
        (float steerSin, float steerCos) = MathF.SinCos(steeringAngle);
        Vector3 rearForward = Vector3.Transform(Vector3.UnitX, _orientation);
        Vector3 rearAxis = Vector3.Transform(Vector3.UnitY, _orientation);
        WheelSteering rear = new(rearForward, rearAxis);
        if (_specs.Steering.HasValue)
        {
            steering[0] = FrontWheelSteering(0, steerSin, steerCos, _suspensionCompression[0]);
            steering[1] = FrontWheelSteering(1, steerSin, steerCos, _suspensionCompression[1]);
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
    }

    // Force aérodynamique dans le repère monde (modèle complet ou traînée par défaut) ; le moment aéro est renvoyé en monde.
    private Vector3 ComputeAirForce(Span<WheelSteering> steering, Quaternion inverseOrientation, float dt, AeroWake wake, out Vector3 airMoment)
    {
        if (_specs.Aerodynamics is { } aero)
        {
            float frontSteering = (MathF.Abs(steering[0].Yaw) + MathF.Abs(steering[1].Yaw)) * .5f;
            AeroLoads loads = _aerodynamics.Compute(in _specs, _chassis.CenterOffset, aero, in _inputs, _track!, _position,
                _orientation, _velocity, _angularVelocity, inverseOrientation, frontSteering, dt, wake, AeroDamage());
            airMoment = Vector3.Transform(loads.Moment, _orientation);
            return Vector3.Transform(loads.Force, _orientation);
        }
        airMoment = Vector3.Zero;
        float airSpeed = _velocity.Length();
        return airSpeed > MinDragAirSpeedMps
            ? -_velocity * ((_specs.AerodynamicDragKgPerMeter ?? DefaultAirDrag) * airSpeed) : Vector3.Zero;
    }

    // Une roue : suspension, forces de pneu, sol meuble, gomme, eau, télémétrie, report des efforts sur la caisse ; renvoie le couple résistant.
    private float StepWheel(int wheel, in WheelContact contact, Span<TireSurface> patch, in WheelSteering geometry, Vector3 up, float dt,
        ref Vector3 totalForce, ref Vector3 totalMoment, ref Vector3 externalForce)
    {
        bool front = wheel < 2;
        bool steeringEnabled = _specs.Steering.HasValue;
        bool dynamicSuspension = _specs.GetUnsprungWheel(front).HasValue;
        var (surface, surfaceWeight, _) = SummarizePatch(patch);
        float forceLimit = _specs.MassKg * Gravity * WheelForceLimitWeights;
        float suspensionForce = Math.Clamp(ComputeSuspensionForce(wheel, contact.CompressionSpeed, dt),
            dynamicSuspension ? -forceLimit : 0f, forceLimit);
        float normalLoad = dynamicSuspension ? MathF.Min(forceLimit, contact.NormalLoad) : suspensionForce;
        float wheelRadius = _specs.WheelRadius(front);
        float radius = MathF.Max(wheelRadius * MinTireRadiusFraction, wheelRadius - contact.TireDeflection);
        Vector3 contactArm = contact.ContactArm;
        Vector3 contactOffset = contact.HubOffset + contactArm;
        Vector3 groundForce = contact.Normal * normalLoad;
        Vector3 pivotArm = contactArm - geometry.HubToPivot;
        bool rackWheel = _rackSteering && front;
        float normalForcePivotMoment = rackWheel ? RackMoment(wheel, contactArm, contact.Normal * normalLoad, Vector3.Zero)
            : Vector3.Dot(Vector3.Cross(pivotArm, contact.Normal * normalLoad), geometry.PivotAxis);
        // Hauteur de sol par bande : la charge verticale est portée par les bandes qui touchent, son centre de poussée est décalé de CenterShift sur la
        // largeur ; la force au contact plus le moment de renversement Cross(décalage, F) = d Fz avant équivaut à la force appliquée au centre de poussée.
        // Il s'ajoute au moment de la roue (caisse, guidage, pivot de direction : déport et chasse par la géométrie existante), sans second bras.
        Vector3 overturn = Vector3.Zero;
        if (contact.CenterShift != 0f && normalLoad > 0f && contact.TreadWeight > 0f)
        {
            Vector3 rolling = Vector3.Cross(geometry.Axle, contact.Normal);
            if (rolling.LengthSquared() > 1e-8f) overturn = Vector3.Normalize(rolling) * (contact.CenterShift * normalLoad);
        }
        if (overturn != Vector3.Zero)
            normalForcePivotMoment += rackWheel ? RackMoment(wheel, contactArm, Vector3.Zero, overturn) : Vector3.Dot(overturn, geometry.PivotAxis);
        float longitudinalForcePivotMoment = 0f, lateralForcePivotMoment = 0f;
        float driveTorque = _powertrain.PreviousWheelDriveTorques[wheel];
        TireForces forces = default;
        _footprintLoaded[wheel] = false;
        _rollingMoment[wheel] = 0f;
        _belt.ClearContact(wheel);
        if (normalLoad > 0f && contact.TreadWeight > 0f)
        {
            StepTireContact(wheel, front, dynamicSuspension, rackWheel, in contact, in geometry, patch, surface, normalLoad, wheelRadius,
                contactArm, contactOffset, pivotArm, dt, ref radius, ref groundForce, ref forces,
                ref longitudinalForcePivotMoment, ref lateralForcePivotMoment, ref normalForcePivotMoment);
        }
        else
        {
            if (_belt.Active(wheel)) _belt.Release(wheel);
            StepSoil(wheel, patch, 0f, 0f, 0f, 0f, dt);
            _tireDeformations[wheel] = default;
            _effectiveSlipAngles[wheel] = 0f;
            _effectiveSlipRates[wheel] = 0f;
            _effectiveSlips[wheel] = 0f;
            _tireSaturation[wheel] = 0f;
            _staticDeflections[wheel] = Vector3.Zero;
            if (front) _treadTwist[wheel] = 0f;
            _discreteBrush.ReleaseCarcass(wheel, dt);
            CoolTireTemperature(wheel, dt);
            TireEmission.NoContact(wheel);
        }

        Vector3 tireMoment = contact.Normal * forces.AligningMoment + overturn;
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
        // Avec ceinture, le couple de roue vient de l'effort du contact (côté ceinture), pas de celui reçu par le moyeu.
        float resistanceTorque = (_belt.RotationActive(wheel) ? _belt.ContactLongitudinal(wheel) : forces.Longitudinal) * radius;
        externalForce += groundForce;
        Vector3 momentBefore = totalMoment;
        TransferWheelForces(wheel, in contact, up, groundForce, contactOffset, suspensionForce, dt, ref totalForce, ref totalMoment, tireMoment);
        totalMoment += tireMoment;
        if (_torsion is not null) AccumulateAxleRoll(wheel, totalMoment - momentBefore);
        return resistanceTorque;
    }

    // Roue en contact chargé : forces de pneu pondérées par la bande de roulement, sol meuble, gomme, eau, empreinte et déformation.
    private void StepTireContact(int wheel, bool front, bool dynamicSuspension, bool rackWheel, in WheelContact contact, in WheelSteering geometry,
        Span<TireSurface> patch, SurfaceType surface, float normalLoad, float wheelRadius, Vector3 contactArm, Vector3 contactOffset,
        Vector3 pivotArm, float dt, ref float radius, ref Vector3 groundForce, ref TireForces forces,
        ref float longitudinalForcePivotMoment, ref float lateralForcePivotMoment, ref float normalForcePivotMoment)
    {
        Vector3 axis = geometry.Axle;
        Vector3 pointVelocity = dynamicSuspension
            ? contact.HubVelocity + Vector3.Cross(_angularVelocity, contactArm)
            : VelocityAtOffset(contactOffset);
        Vector3 forward = Vector3.Normalize(Vector3.Cross(axis, contact.Normal));
        Vector3 left = Vector3.Cross(contact.Normal, forward);
        if (dynamicSuspension)
            radius = MathF.Max(wheelRadius * MinTireRadiusFraction, Vector3.Dot(contactArm, Vector3.Cross(axis, forward)));
        forces = ComputeTireForces(wheel, patch, normalLoad, forward, left,
            Vector3.Dot(pointVelocity, forward), Vector3.Dot(pointVelocity, left), radius,
            geometry.TreadTwistDelta * Vector3.Dot(geometry.PivotAxis, contact.Normal), dt,
            GetInwardCamber(wheel, axis, contact.Normal), Vector3.Dot(_angularVelocity, contact.Normal));
        _rollingMoment[wheel] = forces.RollingCoefficient * normalLoad * contact.TreadWeight * radius;
        forces = forces with
        {
            Longitudinal = forces.Longitudinal * contact.TreadWeight,
            Lateral = forces.Lateral * contact.TreadWeight,
            GripUtilization = forces.GripUtilization * contact.TreadWeight,
            StaticWeight = forces.StaticWeight * contact.TreadWeight,
            AligningMoment = forces.AligningMoment * contact.TreadWeight,
            StaticTwistMoment = forces.StaticTwistMoment * contact.TreadWeight,
            BeltTangent = forces.BeltTangent * contact.TreadWeight
        };
        if (_belt.Active(wheel))
        {
            BeltTransmit(wheel, normalLoad, contact.Normal, forward, left, dt, ref forces, ref groundForce, out float beltNormalDelta);
            Vector3 extraNormal = contact.Normal * beltNormalDelta;
            normalForcePivotMoment += rackWheel ? RackMoment(wheel, contactArm, extraNormal, Vector3.Zero)
                : Vector3.Dot(Vector3.Cross(pivotArm, extraNormal), geometry.PivotAxis);
        }
        Vector2 soilForce = StepSoil(wheel, patch, normalLoad, Vector3.Dot(pointVelocity, forward),
            Vector3.Dot(pointVelocity, left), forces.Slip, dt);
        groundForce += forward * soilForce.X + left * soilForce.Y;
        if (_rubber is not null)
            StepRubberAndDebris(wheel, front, patch, surface, in forces, pointVelocity, forward, left, contactOffset, radius, wheelRadius, normalLoad, dt);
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

    // Dépôt de gomme sur le bitume, débris du gravier et poussière de pneu projetée, selon la puissance de glissement.
    private void StepRubberAndDebris(int wheel, bool front, Span<TireSurface> patch, SurfaceType surface, in TireForces forces,
        Vector3 pointVelocity, Vector3 forward, Vector3 left, Vector3 contactOffset, float radius, float wheelRadius, float normalLoad, float dt)
    {
        Vector3 point = _position + contactOffset;
        RoadProjection road = _water is null ? _rubber!.Road.Project(new(point.X, point.Y), ref _roadHint) : _wheelRoad[wheel];
        _footprintRoad[wheel] = road;
        Vector2 routeForward = _rubber!.Road.At(road.Station).Forward;
        float lateralSpeed = Vector3.Dot(pointVelocity, left);
        float lateralDirection = lateralSpeed * Vector2.Dot(new(left.X, left.Y), new(-routeForward.Y, routeForward.X));
        float longitudinalSpeed = Vector3.Dot(pointVelocity, forward);
        float slipSpeed = TreadAngularSpeed(wheel) * EffectiveRollingRadius(radius, wheelRadius) - longitudinalSpeed;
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

    // Transmission, puis rotation des roues (frein, couple moteur, résistance) et couple moteur publié en télémétrie.
    private void StepDrivetrainAndWheels(float dt, float overallRatio, float engineTorque, float frontDriveShare, float shiftClutch,
        Span<float> resistanceTorques, Span<float> wheelDriveTorques)
    {
        _powertrain.StepDrivetrain(in _specs, in _inputs, in _velocity, overallRatio, engineTorque, frontDriveShare,
            1f - shiftClutch, dt, _wheelAngularSpeed, _wheelInertiaKgM2, resistanceTorques, wheelDriveTorques);
        for (int wheel = 0; wheel < wheelDriveTorques.Length; wheel++)
        {
            float torque = wheelDriveTorques[wheel];
            UpdateWheelRotation(wheel, torque, GetWheelBrakeTorque(wheel), resistanceTorques[wheel], dt);
            _wheelTelemetry[wheel] = _wheelTelemetry[wheel] with { DriveTorqueNm = torque };
        }
        _powertrain.CompleteEngineStep(in _specs, HasFuel, EngineSeized);
    }

    // Intégration de la caisse : accélérations dans le repère local, vitesses, suspension, pose et pneus à sous-cadence.
    private void IntegrateBody(Span<WheelContact> wheels, Vector3 up, Quaternion inverseOrientation, float dt,
        Vector3 externalForce, Vector3 totalForce, Vector3 totalMoment, Vector3 rotorReaction)
    {
        _totalForce = externalForce;
        _totalMoment = totalMoment;
        Vector3 localMoment = Vector3.Transform(totalMoment, inverseOrientation);
        Vector3 localAngularVelocity = Vector3.Transform(_angularVelocity, inverseOrientation);
        var (localAcceleration, localAngularAcceleration) = _bodyResponse.Solve(Vector3.Transform(totalForce, inverseOrientation),
            localMoment - Vector3.Cross(localAngularVelocity, _bodyResponse.ApplyInertia(localAngularVelocity)) - rotorReaction);
        _aerodynamics.RecordLateralAcceleration(localAcceleration.Y);
        ObserveFuelSlosh(localAcceleration, localAngularVelocity, localAngularAcceleration, inverseOrientation);
        Vector3 previousVelocity = _velocity;
        _velocity += Vector3.Transform(localAcceleration, _orientation) * dt;
        Vector3 linearKick = _velocity - previousVelocity;
        Vector3 angularAcceleration = Vector3.Transform(localAngularAcceleration, _orientation);
        Vector3 angularKick = angularAcceleration * dt;
        if (_hasKinematics) { _chassisAcceleration = linearKick / dt; _chassisAngularAcceleration = angularAcceleration; }
        _angularVelocity += angularKick;
        IntegrateSuspensionTravel(wheels, up, inverseOrientation, dt);
        StepChassisTorsion(dt);
        AdvanceChassis(dt, linearKick, angularKick); StepTireSubRate(dt);
    }
}
