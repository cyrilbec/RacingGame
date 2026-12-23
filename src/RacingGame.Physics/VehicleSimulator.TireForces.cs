using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Track;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private TireForces ComputeTireForces(int wheel, ReadOnlySpan<TireSurface> patch, float normalLoad,
        Vector3 forward, Vector3 left, float longitudinalSpeed, float lateralSpeed, float rollingRadius,
        float twistDelta, float dt, float inwardCamber = 0f, float patchYawRate = 0f)
    {
        _tireTempC[wheel] = _tireSpatial.MeanTemperature(wheel);
        TireModelSettings tireSettings = _specs.GetTireModel(wheel < 2);
        int profileBase = wheel < 2 ? 0 : SurfaceCount;
        float waterDepthMeters = 0f, gripSum = 0f, gripWeight = 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            waterDepthMeters += patch[i].WaterDepth * patch[i].Weight;
            if (!(patch[i].Weight > 0f)) continue;
            gripSum += patch[i].Grip * patch[i].Weight;
            gripWeight += patch[i].Weight;
        }
        // Ground grip of the footprint (wear and legacy thermal model): mean over the surfaces under the tire, not the dry tarmac slot alone.
        float footprintGrip = gripWeight > 0f ? gripSum / gripWeight : 1f;
        // Adhérence locale (physicsModel.<essieu>.localFriction) : la température entre élément par élément dans le pneu, le global ne porte que l'usure.
        bool localFriction = _specs.PhysicsModel is { } model && _discreteBrush.UsesLocalFriction(wheel < 2 ? model.Front : model.Rear);
        float thermalGrip = (localFriction ? 1f : TireTemperatureGrip(_tireTempC[wheel], tireSettings)) *
            Math.Clamp(1f - _tireSpatial.MeanWear(wheel) * tireSettings.WearGripLoss,
                1f - tireSettings.WearGripLoss, 1f);
        // Tread speed uses the effective rolling radius (R - deflection / 3); rollingRadius, the loaded one, stays the lever arm of the longitudinal force.
        float treadSpeed = TreadAngularSpeed(wheel) * EffectiveRollingRadius(rollingRadius, _specs.WheelRadius(wheel < 2));
        float slipVelocity = treadSpeed - longitudinalSpeed;
        float speed = MathF.Abs(longitudinalSpeed);
        bool brakingSlip = longitudinalSpeed * slipVelocity < 0f;
        float slipAngle = MathF.Atan2(lateralSpeed, MathF.Max(speed, 1.6f));
        float travelSpeed = MathF.Sqrt(lateralSpeed * lateralSpeed + longitudinalSpeed * longitudinalSpeed);
        float lift = WheelAquaplaningLift(wheel, patch, travelSpeed);
        float effectiveAngle = 0f;
        float staticCoverage = 0f;
        float longitudinalStiffness = 0f;
        float relaxationLength = 0f;
        float nominalLoad = tireSettings.NominalLoadNewtons > 0f ? tireSettings.NominalLoadNewtons : _specs.MassKg * Gravity * 0.25f;
        float relativeLoad = MathF.Max(normalLoad / nominalLoad, 0.05f);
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
            // Initial longitudinal slope of the force model, scaled by mu.
            float slope = profile.LongitudinalGrip * BrushTireModel.LongitudinalSlope(profile, brakingSlip) *
                SurfaceGripScale(i, patch[i], tireSettings, wheel);
            longitudinalStiffness += weight * slope * loadScales[i] * normalLoad;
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

        float staticSpeed = MathF.Max(travelSpeed, MathF.Abs(treadSpeed));
        float transition = Math.Clamp((staticSpeed - 0.25f) / 0.5f, 0f, 1f);
        float parkedWeight = 1f - TireGripMath.SmoothUnit(transition);
        float staticBlend = staticCoverage > 0f ? parkedWeight : 0f;
        float slideSpeed = MathF.Sqrt(slipVelocity * slipVelocity + lateralSpeed * lateralSpeed);
        // Carcass states and combined brush in TangentDynamics.
        TangentResult tangent = StepTangent(wheel, patch, loadScales, profileBase, normalLoad, relativeLoad, longitudinalSpeed,
            lateralSpeed, treadSpeed, slipVelocity, inwardCamber, thermalGrip, lift, twistDelta, dt, patchYawRate);
        float forceX = tangent.ForceX, forceY = tangent.ForceY, limitX = tangent.LimitX, limitY = tangent.LimitY;
        float aligningMoment = tangent.AligningMoment, pneumaticTrail = tangent.PneumaticTrail, tangentTwist = tangent.TwistMoment;
        float saturation = tangent.Saturation;
        _tireSaturation[wheel] = saturation;
        float utilization = MathF.Min(1f, TireGripMath.GripUsage(forceX, forceY, limitX, limitY, 1f));
        // Discrete brush: the force peaks below mu*Fz (the rear of the patch slides first), so the usage against mu*Fz never reaches 1;
        // the sliding share of the patch load is the saturation of the tire.
        utilization = MathF.Max(utilization, MathF.Min(1f, saturation));
        // Slip work and carcass flex heat the tread; carcass response is slower. Brake power
        // goes to the disc (brake thermal model): the tyre only sees its own slip work, which
        // already covers braking slip and lock-ups.
        // Lateral carcass stiffness Calpha / sigma_y and longitudinal Ckappa / sigma_x.
        float lateralCarcass = tangent.LateralCarcass;
        float longitudinalCarcass = tangent.LongitudinalCarcass;
        float beltTangent = 0f;
        // Ceinture : la brosse porte la carcasse du patch ; la raideur totale (série avec le ressort ceinture/jante) reste celle du manifeste.
        if (_belt.RotationActive(wheel))
            longitudinalCarcass = BeltCarcass(wheel, longitudinalCarcass, saturation,
                EffectiveRollingRadius(rollingRadius, _specs.WheelRadius(wheel < 2)), dt, out beltTangent);
        bool threeNode = tireSettings.Thermal.HasValue;
        float casingFlexHeating = threeNode ? 0f : normalLoad * normalLoad /
            (2f * MathF.Max(1000f, tireSettings.CarcassStiffnessNPerM)) * speed * 0.01f;
        float hysteresisPower = threeNode
            ? TireThermalModel.HysteresisPowerW(tireSettings.Thermal!.Value.HysteresisLossFraction,
                MathF.Abs(treadSpeed), 2f * _specs.ContactPatchHalfLengthMeters,
                normalLoad, forceX, forceY, tireSettings.CarcassStiffnessNPerM, longitudinalCarcass, lateralCarcass)
            : 0f;
        float tireSlipHeating = MathF.Abs(forceX * slipVelocity) + MathF.Abs(forceY * lateralSpeed);
        _tireContamination.Step(wheel, patch[2].Weight, patch[3].Weight, patch[4].Weight, patch[5].Weight,
            patch[0].Weight + patch[1].Weight + patch[6].Weight, travelSpeed * dt, slideSpeed * dt,
            tireSlipHeating * dt, _surfaceCatalog.Contamination);
        if (threeNode)
        {
            float wearDrive = (MathF.Abs(slip) + MathF.Abs(effectiveAngle) * .7f) * MathF.Max(0f, normalLoad / 4000f) *
                Math.Clamp(footprintGrip, .2f, 1.5f);
            AccumulateTireLayers(wheel, dt, speed, _wheelAngularSpeed[wheel], tireSlipHeating * dt, hysteresisPower * dt, waterDepthMeters,
                wearDrive, inwardCamber);
            // Puissance de glissement de chaque bande de l'empreinte vers la bande thermique correspondante (empreinte en largeur seulement).
            if (_modelState.HasLaneSlipHeating)
            {
                Span<float> lanes = _modelState.TireLaneSlipJoules.AsSpan(3 * wheel, 3);
                float joules = tireSlipHeating * dt;
                lanes[0] += joules * tangent.LaneShare0;
                lanes[1] += joules * tangent.LaneShare1;
                lanes[2] += joules * tangent.LaneShare2;
            }
        }
        else
        {
            _tireSpatial.Step(wheel, dt, _tireAirC, speed, _wheelAngularSpeed[wheel],
                slip, effectiveAngle, tireSlipHeating + casingFlexHeating, normalLoad, footprintGrip, waterDepthMeters, tireSettings,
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
            if (threeNode) TireAccumulator.AddFlatSpot(TireAccumulator.Of(_modelState.TireAccumulated, wheel), spinFrom, spinTo, tireSlipHeating * dt);
            else _tireFlatSpot.Deposit(wheel, spinFrom, spinTo, _specs.ContactPatchHalfLengthMeters / _specs.WheelRadius(wheel < 2),
                tireSlipHeating * dt, in tireSettings, referenceArea);
        }
        float twistMoment = tangentTwist;
        return new TireForces(forceX, forceY, slip, slipAngle, effectiveAngle, utilization, staticBlend * staticCoverage,
            pneumaticTrail, aligningMoment + twistMoment, twistMoment, longitudinalCarcass, lateralCarcass, lift, waterDepthMeters,
            saturation, slideSpeed, tangent.RollingCoefficient, beltTangent);
    }
}
