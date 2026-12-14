using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>Résultat de l'étape 4 d'une roue en mode nouveau : efforts de contact, moment d'auto-alignement et raideurs de carcasse publiées.</summary>
internal readonly record struct TangentResult(float ForceX, float ForceY, float AligningMoment, float TwistMoment, float PneumaticTrail,
    float Saturation, float LimitX, float LimitY, float LongitudinalCarcass, float LateralCarcass);

/// <summary>Une surface du contact, déjà évaluée par le solveur : poids, profil, échelle de grip (charge, aquaplanage) et chaussée.</summary>
internal struct TireSurfaceContact
{
    public float Weight;
    public SurfacePhysicsProfile Profile;
    public float GripScale;
    public bool Paved;
}

/// <summary>Entrées d'une roue pour <see cref="TireTangentModel.Step"/> : surfaces évaluées et grandeurs du début du pas.</summary>
internal readonly ref struct TireTangentInput(ReadOnlySpan<TireSurfaceContact> surfaces, float normalLoad, float longitudinalSpeed,
    float lateralSpeed, float treadSpeed, float slipVelocity, float inwardCamber, float thermalGrip, float lift, float twistDelta, float dt,
    float wheelRadius, float tireRateNPerMeter, bool hasSteering, float pressureRatio = 0f)
{
    public readonly ReadOnlySpan<TireSurfaceContact> Surfaces = surfaces;
    public readonly float NormalLoad = normalLoad, LongitudinalSpeed = longitudinalSpeed, LateralSpeed = lateralSpeed, TreadSpeed = treadSpeed,
        SlipVelocity = slipVelocity, InwardCamber = inwardCamber, ThermalGrip = thermalGrip, Lift = lift, TwistDelta = twistDelta, Dt = dt,
        WheelRadius = wheelRadius, TireRateNPerMeter = tireRateNPerMeter;
    public readonly bool HasSteering = hasSteering;
    /// <summary>Pression relative <c>dp = (p - p0) / p0</c> (0 hors brosse discrétisée).</summary>
    public readonly float PressureRatio = pressureRatio;
}

/// <summary>
/// Étape 4 du pas du mode nouveau (contrat C4) pour une roue en contact : raideurs dérivées de l'empreinte (<c>a = √(2 r ρ)</c>,
/// <c>ρ = F_z / k_z</c>), mise à jour exacte de <c>e</c> et brosse combinée par <c>TangentDynamics.Step</c>,
/// chasse <c>t_0 = a / 3</c> par la forme de chasse existante, torsion à l'arrêt <see cref="TangentDynamics.TorsionStep"/>. Les effets de
/// sol, d'eau, de température, d'usure, de charge et de carrossage multiplient <c>μ</c> avant l'étape, sans état propre. Les entrées
/// viennent du début du pas (vitesse de roue du pas précédent) ; la sortie est appliquée une fois par l'appelant. Les tableaux de carcasse
/// sont ceux de <c>PhysicsModelState</c> (même instance) : le bloc du mode les écrit.
/// </summary>
internal sealed class TireTangentModel(float[] carcassDeflection, float[] carcassTwist)
{
    internal TangentResult Step(int wheel, in TireTangentInput input, PhysicsModelAxleSpecs axle)
    {
        bool front = wheel < 2;
        ReadOnlySpan<TireSurfaceContact> patch = input.Surfaces;
        float longitudinalSpeed = input.LongitudinalSpeed, lateralSpeed = input.LateralSpeed, slipVelocity = input.SlipVelocity;
        float speed = MathF.Abs(longitudinalSpeed);

        // Friction of the patch: sum over the surfaces of the weighted mu per unit load (same grip scales as the historical path).
        double muX = 0d, muY = 0d, sliding = 0d, slidingX = 0d, velocityScale = 0d, gripMean = 0d, rolling = 0d, totalWeight = 0d;
        bool braking = longitudinalSpeed * slipVelocity < 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            SurfacePhysicsProfile profile = patch[i].Profile;
            float gripScale = patch[i].GripScale;
            totalWeight += weight;
            muX += weight * profile.LongitudinalGrip * gripScale * input.ThermalGrip;
            muY += weight * profile.LateralGrip * gripScale * input.ThermalGrip;
            double lateralKinetic = profile.LateralSlidingGripFraction > 0f ? profile.LateralSlidingGripFraction : .7f;
            sliding += weight * lateralKinetic;
            slidingX += weight * (braking ? profile.BrakeSlip?.LockedGripFraction ?? lateralKinetic : profile.TractionSlip?.SpinningGripFraction ?? lateralKinetic);
            velocityScale += weight * (profile.SlidingVelocityScaleMps > 0f ? profile.SlidingVelocityScaleMps : 4f);
            gripMean += weight * gripScale * input.ThermalGrip;
            if (patch[i].Paved && speed > .15f) rolling += weight * profile.RollingResistance;
        }
        if (axle.CamberCurvaturePerRad2 is { } curvature)
            muY = TangentDynamics.CamberMu(muY, input.InwardCamber, axle.CamberOptimumRad ?? 0f, curvature);
        if (!(totalWeight > 0d) || !(muX > 1e-9) || !(muY > 1e-9))
        {
            ReleaseCarcass(wheel, input.Dt);
            return default;
        }

        double fz = input.NormalLoad, wheelRadius = input.WheelRadius;
        double compression = Math.Min(fz / (double)input.TireRateNPerMeter, .5d * wheelRadius);
        double halfLength = TangentDynamics.ContactHalfLength(wheelRadius, compression);
        CarcassStiffness stiffness = new(TangentDynamics.SlipStiffness(axle.BrushStiffnessLongitudinalNPerM2, halfLength),
            TangentDynamics.SlipStiffness(axle.BrushStiffnessLateralNPerM2, halfLength),
            axle.CarcassLongitudinalStiffnessNPerM, axle.CarcassLateralStiffnessNPerM, 0d, 0d);
        CarcassState state = new() { Ex = carcassDeflection[2 * wheel], Ey = carcassDeflection[2 * wheel + 1] };
        double rollingSpeed = Math.Abs((double)input.TreadSpeed);
        (double fx, double fy) = TangentDynamics.Step(ref state, in stiffness, slipVelocity, -lateralSpeed, rollingSpeed, fz, muX, muY,
            sliding / totalWeight, slidingX / totalWeight, Math.Sqrt((double)slipVelocity * slipVelocity + (double)lateralSpeed * lateralSpeed),
            velocityScale / totalWeight, TangentDynamics.DefaultVn, input.Dt, out double saturation);
        carcassDeflection[2 * wheel] = (float)state.Ex;
        carcassDeflection[2 * wheel + 1] = (float)state.Ey;

        if (axle.CamberThrustPerRad is { } thrust)
            fy += TangentDynamics.CamberThrust(thrust, input.InwardCamber, fz, (wheel & 1) == 0) * gripMean;
        if (rolling > 0d) fx -= MathF.Sign(longitudinalSpeed) * rolling * fz;
        float forceX = (float)fx, forceY = (float)fy, limitX = (float)(muX * fz), limitY = (float)(muY * fz);
        TireGripMath.ClampGrip(ref forceX, ref forceY, limitX, limitY);

        // Pneumatic trail: nominal a / 3 shaped by the existing decay on the saturation u; it fades in the parked speed range, where psi carries Mz.
        float rollingDirection = MathF.CopySign(TireGripMath.SmoothUnit(speed / 0.75f), longitudinalSpeed);
        float trailLength = 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            if (patch[i].Weight <= 0f) continue;
            SurfacePhysicsProfile profile = patch[i].Profile;
            if (profile.PneumaticTrail is not { } trail) continue;
            float nominal = (float)TangentDynamics.NominalTrail(halfLength);
            if (input.Lift > 0f && patch[i].Paved) nominal *= 1f - Aquaplaning.TrailLoss * input.Lift;
            trailLength += patch[i].Weight * nominal * BrushTireModel.TrailShape((float)saturation, trail.DecayExponent, trail.SlidingTrailFraction);
        }
        float signedTrail = trailLength / (float)totalWeight * rollingDirection;

        float twistMoment = 0f;
        if (front && input.HasSteering)
        {
            // The patch rotates against the pivot (omega_psi = -d(theta)/dt); the equivalent footprint radius is a.
            double psi = carcassTwist[wheel];
            twistMoment = (float)TangentDynamics.TorsionStep(ref psi, -input.TwistDelta / input.Dt, rollingSpeed,
                TangentDynamics.RelaxationLength(stiffness.Cy, stiffness.CarcassY), axle.CarcassTorsionalStiffnessNmPerRad, 0d, fz,
                Math.Min(muX, muY), halfLength, TangentDynamics.DefaultVn, input.Dt);
            carcassTwist[wheel] = (float)psi;
        }
        else carcassTwist[wheel] = 0f;
        return new TangentResult(forceX, forceY, -signedTrail * forceY + twistMoment, twistMoment, signedTrail, (float)saturation,
            limitX, limitY, axle.CarcassLongitudinalStiffnessNPerM, axle.CarcassLateralStiffnessNPerM);
    }

    /// <summary>Roue déchargée ou hors contact (mode nouveau) : <c>e</c> et <c>ψ</c> reviennent vers 0 avec <see cref="TangentDynamics.UnloadedTau"/>.</summary>
    internal void ReleaseCarcass(int wheel, float dt)
    {
        for (int axis = 0; axis < 2; axis++)
            carcassDeflection[2 * wheel + axis] =
                (float)TangentDynamics.ReleaseDeflection(carcassDeflection[2 * wheel + axis], TangentDynamics.UnloadedTau, dt);
        carcassTwist[wheel] = (float)TangentDynamics.ReleaseDeflection(carcassTwist[wheel], TangentDynamics.UnloadedTau, dt);
    }
}
