using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private TireForces ComputeTireForces(int wheel, ReadOnlySpan<TireSurface> patch, float normalLoad,
        Vector3 forward, Vector3 left, float longitudinalSpeed, float lateralSpeed, float rollingRadius,
        float twistDelta, float driveTorque, float brakeTorque, float dt, float inwardCamber = 0f)
    {
        _tireTempC[wheel] = _tireSpatial.MeanTemperature(wheel);
        TireModelSettings tireSettings = _specs.GetTireModel(wheel < 2);
        int profileBase = wheel < 2 ? 0 : SurfaceCount;
        float waterDepthMeters = 0f;
        for (int i = 0; i < patch.Length; i++) waterDepthMeters += patch[i].WaterDepth * patch[i].Weight;
        float pressureGrip = Math.Clamp(1f - MathF.Abs(_tireSpatial.PressureBar(wheel) - tireSettings.NominalPressureBar) *
            tireSettings.PressureSensitivity, 0.75f, 1f);
        float thermalGrip = TireTemperatureGrip(_tireTempC[wheel], tireSettings) * pressureGrip *
            Math.Clamp(1f - _tireSpatial.MeanWear(wheel) * tireSettings.WearGripLoss,
                1f - tireSettings.WearGripLoss, 1f);
        float treadSpeed = _wheelAngularSpeed[wheel] * rollingRadius;
        float slipVelocity = treadSpeed - longitudinalSpeed;
        float speed = MathF.Abs(longitudinalSpeed);
        bool brakingSlip = longitudinalSpeed * slipVelocity < 0f;
        float slipAngle = MathF.Atan2(lateralSpeed, MathF.Max(speed, 1.6f));
        float travelSpeed = MathF.Sqrt(lateralSpeed * lateralSpeed + longitudinalSpeed * longitudinalSpeed);
        float lift = WheelAquaplaningLift(wheel, patch, travelSpeed);
        float effectiveAngle = 0f;
        float staticCoverage = 0f;
        float longitudinalStiffness = 0f;
        // Carcass stiffnesses for the published deformation (string-tire theory); they read the brush slopes
        // but never feed back into the forces.
        float cornering = 0f, relaxationLength = 0f, longitudinalSlope = 0f;
        float nominalLoad = tireSettings.NominalLoadNewtons > 0f ? tireSettings.NominalLoadNewtons : _specs.MassKg * Gravity * 0.25f;
        float relativeLoad = MathF.Max(normalLoad / nominalLoad, 0.05f);
        bool stabilizeLongitudinalSlip = _specs.Steering.HasValue;
        Span<float> loadScales = stackalloc float[SurfaceCount];
        bool springCarcass = tireSettings.CarcassLateralDampingRatio > 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            SurfacePhysicsProfile profile = SurfaceProfile(profileBase, i, patch[i], relativeLoad);
            // Carcass relaxation length grows with cornering stiffness (load) and shortens as the
            // sliding zone takes over the patch.
            float length = profile.LateralRelaxationLengthMeters * MathF.Sqrt(Math.Clamp(relativeLoad, 0.2f, 3f)) *
                MathF.Max(0.35f, 1f - 0.65f * MathF.Min(_tireSaturation[wheel], 1f));
            float decay = length > 0f ? MathF.Exp(-MathF.Max(0.5f, travelSpeed) * dt / length) : 0f;
            if (springCarcass) effectiveAngle += weight * slipAngle;
            else effectiveAngle += weight * float.Lerp(slipAngle, _effectiveSlipAngles[wheel], decay);
            if (profile.StaticGripMultiplier > 0f) staticCoverage += weight;
            loadScales[i] = profile.LoadSensitivity > 0f ? MathF.Pow(relativeLoad, -profile.LoadSensitivity) : 1f;
            if (stabilizeLongitudinalSlip)
            {
                // Initial longitudinal slope of the force model, scaled by mu.
                float slope = profile.LongitudinalGrip * _tireForceModel.LongitudinalSlope(profile, brakingSlip) *
                    SurfaceGripScale(i, patch[i], tireSettings, wheel);
                longitudinalStiffness += weight * slope * loadScales[i] * normalLoad;
            }
            float gripLoad = SurfaceGripScale(i, patch[i], tireSettings, wheel) * loadScales[i] * normalLoad;
            // Initial slopes of the force model: C_alpha and C_kappa = mu Fz x normalized slope.
            cornering += weight * profile.LateralGrip * gripLoad * _tireForceModel.LateralSlope(profile);
            longitudinalSlope += weight * profile.LongitudinalGrip * gripLoad *
                _tireForceModel.LongitudinalSlope(profile, brakingSlip);
            relaxationLength += weight * length;
        }
        if (springCarcass && relaxationLength > 0f)
            effectiveAngle = TireCarcass.SpringDamper(effectiveAngle, ref _effectiveSlipAngles[wheel], ref _effectiveSlipRates[wheel],
                travelSpeed, relaxationLength, tireSettings.CarcassLateralDampingRatio, dt);
        _effectiveSlipAngles[wheel] = effectiveAngle;

        // Regularize slip near zero with the tire-wheel response time. At high speed
        // the usual slip ratio applies. Near zero an explicit step must not amplify
        // wheel slip by accelerating the tread past its rolling equilibrium.
        float stabilitySpeed = longitudinalStiffness * rollingRadius * rollingRadius * dt / _wheelInertiaKgM2;
        float slip = slipVelocity / MathF.Max(MathF.Max(speed, MathF.Abs(treadSpeed)), MathF.Max(2f, stabilitySpeed));

        // Longitudinal relaxation: the brush force sees the lagged slip ratio; the published slip and the heating keep the raw one.
        float treadSlip = slip;
        if (tireSettings.LongitudinalRelaxationLengthMeters > 0f)
        {
            treadSlip = TireCarcass.Relax(slip, _effectiveSlips[wheel], travelSpeed, tireSettings.LongitudinalRelaxationLengthMeters, dt);
            _effectiveSlips[wheel] = treadSlip;
        }

        float staticSpeed = MathF.Max(travelSpeed, MathF.Abs(treadSpeed));
        float transition = Math.Clamp((staticSpeed - 0.25f) / 0.5f, 0f, 1f);
        float parkedWeight = 1f - SmoothUnit(transition);
        float staticBlend = staticCoverage > 0f ? parkedWeight : 0f;
        float deflectionDecay = 1f - transition * dt * 15f;
        float forceX = 0f, forceY = 0f, limitX = 0f, limitY = 0f;
        float aligningMoment = 0f, pneumaticTrail = 0f, twistFrictionForce = 0f, tangentTwist = 0f;
        float slideSpeed = MathF.Sqrt(slipVelocity * slipVelocity + lateralSpeed * lateralSpeed);
        float saturation = 0f;
        float tangentLongitudinalCarcass = 0f, tangentLateralCarcass = 0f;
        if (_modelState is not null)
        {
            // New mode (C4, step 4): carcass states and combined brush in TangentDynamics; the historical block below is not run.
            TangentResult tangent = StepTangent(wheel, patch, loadScales, profileBase, normalLoad, relativeLoad, longitudinalSpeed,
                lateralSpeed, treadSpeed, slipVelocity, inwardCamber, thermalGrip, lift, twistDelta, dt);
            forceX = tangent.ForceX; forceY = tangent.ForceY; limitX = tangent.LimitX; limitY = tangent.LimitY;
            aligningMoment = tangent.AligningMoment; pneumaticTrail = tangent.PneumaticTrail; tangentTwist = tangent.TwistMoment;
            saturation = tangent.Saturation;
            tangentLongitudinalCarcass = tangent.LongitudinalCarcass; tangentLateralCarcass = tangent.LateralCarcass;
        }
        else
        {
            float oldDeflectionX = Vector3.Dot(_staticDeflections[wheel], forward);
            float staticSlipVelocity = stabilizeLongitudinalSlip && staticBlend > 0f
                ? ImplicitStaticSlip(treadSpeed, longitudinalSpeed, rollingRadius, normalLoad,
                    oldDeflectionX, deflectionDecay, driveTorque, brakeTorque, dt)
                : slipVelocity;
            float deflectionX = (oldDeflectionX - staticSlipVelocity * dt) * deflectionDecay;
            float deflectionY = (Vector3.Dot(_staticDeflections[wheel], left) + lateralSpeed * dt) * deflectionDecay;
            float staticX = (-_staticStiffness * deflectionX + _staticVelocityDamping * staticSlipVelocity) * normalLoad;
            float staticY = (-_staticStiffness * deflectionY - _staticVelocityDamping * lateralSpeed) * normalLoad;

            float staticLimitX = 0f, staticLimitY = 0f;
            float sideSlip = MathF.Tan(Math.Clamp(effectiveAngle, -1.4f, 1.4f));
            // Camber: thrust towards the lean (left axis = +Y; the left wheels are the even ones) and lateral mu around the optimum lean.
            float camberThrust = tireSettings.CamberThrustPerRad != 0f
                ? -((wheel & 1) == 0 ? 1f : -1f) * inwardCamber * tireSettings.CamberThrustPerRad : 0f;
            float camberGrip = tireSettings.CamberGripFactor(inwardCamber);
            float rollingDirection = MathF.CopySign(SmoothUnit(speed / 0.75f), longitudinalSpeed);
            for (int i = 0; i < patch.Length; i++)
            {
                TireSurface entry = patch[i];
                float weight = entry.Weight;
                if (weight <= 0f) continue;
                SurfacePhysicsProfile profile = SurfaceProfile(profileBase, i, entry, relativeLoad);
                float loadScale = loadScales[i];
                float gripScale = SurfaceGripScale(i, entry, tireSettings, wheel) * loadScale;
                gripScale *= AquaplaningScale(in profile, in entry, i, speed, lift);
                float maxX = profile.LongitudinalGrip * gripScale * normalLoad * thermalGrip;
                float maxY = profile.LateralGrip * gripScale * normalLoad * thermalGrip;
                if (camberGrip != 1f) maxY *= camberGrip;
                float holdX = maxX * profile.StaticGripMultiplier;
                float holdY = maxY * profile.StaticGripMultiplier;
                staticLimitX += holdX * weight;
                staticLimitY += holdY * weight;
                twistFrictionForce += weight * MathF.Min(maxX, maxY) * MathF.Max(1f, profile.StaticGripMultiplier);

                NormalizedTireForce brush = _tireForceModel.Evaluate(profile, treadSlip, brakingSlip, sideSlip, slideSpeed);
                saturation += weight * brush.Saturation;
                float longitudinal = brush.X * maxX;
                float lateral = -brush.Y * maxY;
                if (camberThrust != 0f) lateral += camberThrust * gripScale * normalLoad * thermalGrip;
                if ((i <= (int)SurfaceType.TarmacWet || i == (int)SurfaceType.Curb) && speed > 0.15f)
                    longitudinal -= MathF.Sign(longitudinalSpeed) * profile.RollingResistance * normalLoad;
                ClampGrip(ref longitudinal, ref lateral, maxX, maxY);

                float blend = profile.StaticGripMultiplier > 0f ? staticBlend : 0f;
                if (profile.PneumaticTrail is { } trail)
                {
                    // Brush trail: the adhesion zone carries the side force behind the patch center.
                    // It shrinks as the sliding zone grows, so Mz peaks well before Fy and drops toward the limit.
                    float nominalTrail = trail.NominalMeters * MathF.Pow(Math.Clamp(relativeLoad, 0.2f, 3f), trail.LoadExponent);
                    if (lift > 0f && IsPaved(i)) nominalTrail *= 1f - Aquaplaning.TrailLoss * lift;
                    float length = nominalTrail * _tireForceModel.TrailShape(brush.Saturation, trail.DecayExponent, trail.SlidingTrailFraction);
                    float signedTrail = length * rollingDirection * (1f - parkedWeight);
                    // Pneumatic trail is measured behind the patch center in the direction of
                    // travel. Mz is a free couple around the local ground normal.
                    pneumaticTrail += weight * signedTrail;
                    aligningMoment -= weight * signedTrail * lateral;
                }
                if (blend > 0f)
                {
                    float x = staticX, y = staticY;
                    ClampGrip(ref x, ref y, holdX, holdY);
                    longitudinal = float.Lerp(longitudinal, x, blend);
                    lateral = float.Lerp(lateral, y, blend);
                }
                forceX += weight * longitudinal;
                forceY += weight * lateral;
                limitX += weight * float.Lerp(maxX, holdX, blend);
                limitY += weight * float.Lerp(maxY, holdY, blend);
            }

            if (staticBlend > 0f)
            {
                ClampGrip(ref deflectionX, ref deflectionY,
                    staticLimitX / (staticCoverage * normalLoad * _staticStiffness),
                    staticLimitY / (staticCoverage * normalLoad * _staticStiffness), 1e-6f);
                _staticDeflections[wheel] = forward * deflectionX + left * deflectionY;
            }
            else
            {
                _staticDeflections[wheel] = Vector3.Zero;
            }
        }
        _tireSaturation[wheel] = saturation;
        float utilization = MathF.Min(1f, GripUsage(forceX, forceY, limitX, limitY, 1f));
        // Slip work and carcass flex heat the tread; carcass response is slower. Brake power
        // goes to the disc (brake thermal model): the tyre only sees its own slip work, which
        // already covers braking slip and lock-ups.
        // Lateral carcass stiffness Calpha / sigma_y and longitudinal Ckappa / sigma_x.
        float lateralCarcass = cornering / (relaxationLength > 0f ? relaxationLength : BrushTireDeformation.FallbackRelaxationLengthMeters);
        float longitudinalCarcass = longitudinalSlope / MathF.Max(_specs.ContactPatchHalfLengthMeters, 0.05f);
        if (_modelState is not null) { lateralCarcass = tangentLateralCarcass; longitudinalCarcass = tangentLongitudinalCarcass; }
        bool threeNode = tireSettings.Thermal.HasValue;
        float casingFlexHeating = threeNode ? 0f : normalLoad * normalLoad /
            (2f * MathF.Max(1000f, tireSettings.CarcassStiffnessNPerM)) * speed * 0.01f;
        float hysteresisPower = threeNode
            ? TireThermalModel.HysteresisPowerW(tireSettings.Thermal!.Value.HysteresisLossFraction,
                MathF.Abs(_wheelAngularSpeed[wheel] * rollingRadius), 2f * _specs.ContactPatchHalfLengthMeters,
                normalLoad, forceX, forceY, tireSettings.CarcassStiffnessNPerM, longitudinalCarcass, lateralCarcass)
            : 0f;
        float tireSlipHeating = MathF.Abs(forceX * slipVelocity) + MathF.Abs(forceY * lateralSpeed);
        _tireContamination.Step(wheel, patch[2].Weight, patch[3].Weight, patch[4].Weight, patch[5].Weight,
            patch[0].Weight + patch[1].Weight + patch[6].Weight, travelSpeed * dt, slideSpeed * dt,
            tireSlipHeating * dt, _surfaceCatalog.Contamination);
        bool layered = _modelState is not null && threeNode;
        if (layered)
        {
            float wearDrive = (MathF.Abs(slip) + MathF.Abs(effectiveAngle) * .7f) * MathF.Max(0f, normalLoad / 4000f) *
                Math.Clamp(patch.Length > 0 ? patch[0].Grip : 1f, .2f, 1.5f);
            AccumulateTireLayers(wheel, dt, speed, _wheelAngularSpeed[wheel], tireSlipHeating * dt, hysteresisPower * dt, waterDepthMeters,
                wearDrive, inwardCamber);
        }
        else
        {
            _tireSpatial.Step(wheel, dt, _tireAirC, speed, _wheelAngularSpeed[wheel],
                slip, effectiveAngle, tireSlipHeating + casingFlexHeating, normalLoad, patch.Length > 0 ? patch[0].Grip : 1f, waterDepthMeters, tireSettings,
                inwardCamber, hysteresisPower);
            _tireTempC[wheel] = Math.Clamp(_tireSpatial.MeanTemperature(wheel), _tireAirC - 5f, 180f);
        }
        TireEmission.Step(wheel, new TireEmissionInput
        {
            Dt = dt, SlipPowerW = tireSlipHeating, LongitudinalSpeedMps = longitudinalSpeed, LateralSpeedMps = lateralSpeed,
            TreadSpeedMps = treadSpeed, SlipVelocityMps = slipVelocity, TreadTemperatureC = _tireTempC[wheel],
            AmbientC = _tireAirC, PatchLengthMeters = 2f * _specs.ContactPatchHalfLengthMeters,
            PatchWidthMeters = tireSettings.WidthMeters, Forward = forward, Left = left, Up = Vector3.Cross(forward, left),
            WetTarmacDepthMeters = _water is null ? _surfaceProfiles[profileBase + (int)SurfaceType.TarmacWet].WaterDepthMeters : 0f, Patch = patch
        });
        if (tireSettings.FlatSpotDepthMmPerMJ > 0f)
        {
            // Only the slip power wears the tread; the interval is the angle swept by the previous step (material angle = -wheel angle).
            float spinFrom = -_wheelSpinAngle[wheel] + _wheelSpinDelta[wheel], spinTo = -_wheelSpinAngle[wheel];
            float referenceArea = 2f * _specs.ContactPatchHalfLengthMeters * tireSettings.WidthMeters;
            if (layered) TireAccumulator.AddFlatSpot(TireAccumulator.Of(_modelState!.TireAccumulated, wheel), spinFrom, spinTo, tireSlipHeating * dt);
            else _tireFlatSpot.Deposit(wheel, spinFrom, spinTo, _specs.ContactPatchHalfLengthMeters / _specs.WheelRadius(wheel < 2),
                tireSlipHeating * dt, in tireSettings, referenceArea);
        }
        float twistMoment = _modelState is not null ? tangentTwist : UpdateTreadTwist(wheel, twistDelta, relativeLoad, twistFrictionForce,
            utilization, parkedWeight, staticSpeed, dt);
        return new TireForces(forceX, forceY, slip, slipAngle, effectiveAngle, utilization, staticBlend * staticCoverage,
            pneumaticTrail, aligningMoment + twistMoment, twistMoment, longitudinalCarcass, lateralCarcass, lift, waterDepthMeters,
            saturation, slideSpeed);
    }
}
