using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Components;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Résultat de l'étape 4 d'une roue en mode nouveau : efforts de contact, moment d'auto-alignement et raideurs de carcasse publiées.</summary>
    private readonly record struct TangentResult(float ForceX, float ForceY, float AligningMoment, float TwistMoment, float PneumaticTrail,
        float Saturation, float LimitX, float LimitY, float LongitudinalCarcass, float LateralCarcass);

    /// <summary>
    /// Étape 4 du pas du mode nouveau (contrat C4) pour une roue en contact : raideurs dérivées de l'empreinte (<c>a = √(2 r ρ)</c>,
    /// <c>ρ = F_z / k_z</c>), mise à jour exacte de <c>e</c> et brosse combinée par <c>TangentDynamics.Step</c>,
    /// chasse <c>t_0 = a / 3</c> par la forme de chasse existante, torsion à l'arrêt <see cref="TangentDynamics.TorsionStep"/>. Les effets de
    /// sol, d'eau, de température, d'usure, de charge et de carrossage multiplient <c>μ</c> avant l'étape, sans état propre. Les entrées
    /// viennent du début du pas (vitesse de roue du pas précédent) ; la sortie est appliquée une fois par l'appelant.
    /// </summary>
    private TangentResult StepTangent(int wheel, ReadOnlySpan<TireSurface> patch, ReadOnlySpan<float> loadScales, int profileBase,
        float normalLoad, float relativeLoad, float longitudinalSpeed, float lateralSpeed, float treadSpeed, float slipVelocity,
        float inwardCamber, float thermalGrip, float lift, float twistDelta, float dt)
    {
        PhysicsModelState model = _modelState;
        bool front = wheel < 2;
        PhysicsModelAxleSpecs axle = front ? _specs.PhysicsModel!.Front : _specs.PhysicsModel!.Rear;
        TireModelSettings tireSettings = _specs.GetTireModel(front);
        float speed = MathF.Abs(longitudinalSpeed);

        // Friction of the patch: sum over the surfaces of the weighted mu per unit load (same grip scales as the historical path).
        double muX = 0d, muY = 0d, sliding = 0d, slidingX = 0d, velocityScale = 0d, gripMean = 0d, rolling = 0d, totalWeight = 0d;
        bool braking = longitudinalSpeed * slipVelocity < 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            SurfacePhysicsProfile profile = SurfaceProfile(profileBase, i, patch[i], relativeLoad);
            float gripScale = SurfaceGripScale(i, patch[i], tireSettings, wheel) * loadScales[i];
            gripScale *= AquaplaningScale(in profile, in patch[i], i, speed, lift);
            totalWeight += weight;
            muX += weight * profile.LongitudinalGrip * gripScale * thermalGrip;
            muY += weight * profile.LateralGrip * gripScale * thermalGrip;
            double lateralKinetic = profile.LateralSlidingGripFraction > 0f ? profile.LateralSlidingGripFraction : .7f;
            sliding += weight * lateralKinetic;
            slidingX += weight * (braking ? profile.BrakeSlip?.LockedGripFraction ?? lateralKinetic : profile.TractionSlip?.SpinningGripFraction ?? lateralKinetic);
            velocityScale += weight * (profile.SlidingVelocityScaleMps > 0f ? profile.SlidingVelocityScaleMps : 4f);
            gripMean += weight * gripScale * thermalGrip;
            if (IsPaved(i) && speed > .15f) rolling += weight * profile.RollingResistance;
        }
        if (axle.CamberCurvaturePerRad2 is { } curvature)
            muY = TangentDynamics.CamberMu(muY, inwardCamber, axle.CamberOptimumRad ?? 0f, curvature);
        if (!(totalWeight > 0d) || !(muX > 1e-9) || !(muY > 1e-9))
        {
            ReleaseCarcass(wheel, dt);
            return default;
        }

        double fz = normalLoad, wheelRadius = _specs.WheelRadius(front);
        double compression = Math.Min(fz / (double)_specs.GetUnsprungWheel(front)!.Value.TireRateNPerMeter, .5d * wheelRadius);
        double halfLength = TangentDynamics.ContactHalfLength(wheelRadius, compression);
        CarcassStiffness stiffness = new(TangentDynamics.SlipStiffness(axle.BrushStiffnessLongitudinalNPerM2, halfLength),
            TangentDynamics.SlipStiffness(axle.BrushStiffnessLateralNPerM2, halfLength),
            axle.CarcassLongitudinalStiffnessNPerM, axle.CarcassLateralStiffnessNPerM, 0d, 0d);
        CarcassState state = new() { Ex = model.CarcassDeflectionMeters[2 * wheel], Ey = model.CarcassDeflectionMeters[2 * wheel + 1] };
        double rollingSpeed = Math.Abs((double)treadSpeed);
        (double fx, double fy) = TangentDynamics.Step(ref state, in stiffness, slipVelocity, -lateralSpeed, rollingSpeed, fz, muX, muY,
            sliding / totalWeight, slidingX / totalWeight, Math.Sqrt((double)slipVelocity * slipVelocity + (double)lateralSpeed * lateralSpeed),
            velocityScale / totalWeight, TangentDynamics.DefaultVn, dt, out double saturation);
        model.CarcassDeflectionMeters[2 * wheel] = (float)state.Ex;
        model.CarcassDeflectionMeters[2 * wheel + 1] = (float)state.Ey;

        if (axle.CamberThrustPerRad is { } thrust)
            fy += TangentDynamics.CamberThrust(thrust, inwardCamber, fz, (wheel & 1) == 0) * gripMean;
        if (rolling > 0d) fx -= MathF.Sign(longitudinalSpeed) * rolling * fz;
        float forceX = (float)fx, forceY = (float)fy, limitX = (float)(muX * fz), limitY = (float)(muY * fz);
        ClampGrip(ref forceX, ref forceY, limitX, limitY);

        // Pneumatic trail: nominal a / 3 shaped by the existing decay on the saturation u; it fades in the parked speed range, where psi carries Mz.
        float rollingDirection = MathF.CopySign(SmoothUnit(speed / 0.75f), longitudinalSpeed);
        float trailLength = 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            if (patch[i].Weight <= 0f) continue;
            SurfacePhysicsProfile profile = SurfaceProfile(profileBase, i, patch[i], relativeLoad);
            if (profile.PneumaticTrail is not { } trail) continue;
            float nominal = (float)TangentDynamics.NominalTrail(halfLength);
            if (lift > 0f && IsPaved(i)) nominal *= 1f - Aquaplaning.TrailLoss * lift;
            trailLength += patch[i].Weight * nominal * BrushTireModel.TrailShape((float)saturation, trail.DecayExponent, trail.SlidingTrailFraction);
        }
        float signedTrail = trailLength / (float)totalWeight * rollingDirection;

        float twistMoment = 0f;
        if (front && _specs.Steering.HasValue)
        {
            // The patch rotates against the pivot (omega_psi = -d(theta)/dt); the equivalent footprint radius is a.
            double psi = model.CarcassTwistRadians[wheel];
            twistMoment = (float)TangentDynamics.TorsionStep(ref psi, -twistDelta / dt, rollingSpeed,
                TangentDynamics.RelaxationLength(stiffness.Cy, stiffness.CarcassY), axle.CarcassTorsionalStiffnessNmPerRad, 0d, fz,
                Math.Min(muX, muY), halfLength, TangentDynamics.DefaultVn, dt);
            model.CarcassTwistRadians[wheel] = (float)psi;
        }
        else model.CarcassTwistRadians[wheel] = 0f;
        return new TangentResult(forceX, forceY, -signedTrail * forceY + twistMoment, twistMoment, signedTrail, (float)saturation,
            limitX, limitY, axle.CarcassLongitudinalStiffnessNPerM, axle.CarcassLateralStiffnessNPerM);
    }

    /// <summary>Roue déchargée ou hors contact (mode nouveau) : <c>e</c> et <c>ψ</c> reviennent vers 0 avec <see cref="TangentDynamics.UnloadedTau"/>.</summary>
    private void ReleaseCarcass(int wheel, float dt)
    {
        PhysicsModelState model = _modelState;
        for (int axis = 0; axis < 2; axis++)
            model.CarcassDeflectionMeters[2 * wheel + axis] =
                (float)TangentDynamics.ReleaseDeflection(model.CarcassDeflectionMeters[2 * wheel + axis], TangentDynamics.UnloadedTau, dt);
        model.CarcassTwistRadians[wheel] = (float)TangentDynamics.ReleaseDeflection(model.CarcassTwistRadians[wheel], TangentDynamics.UnloadedTau, dt);
    }
}
