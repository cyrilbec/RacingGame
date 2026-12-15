using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>Résultat de l'étape 4 d'une roue en mode nouveau : efforts de contact, moment d'auto-alignement et raideurs de carcasse publiées. <c>RollingCoefficient</c> : Crr pondéré des surfaces revêtues (sans unité), appliqué par le solveur en moment sur la roue.</summary>
internal readonly record struct TangentResult(float ForceX, float ForceY, float AligningMoment, float TwistMoment, float PneumaticTrail,
    float Saturation, float LimitX, float LimitY, float LongitudinalCarcass, float LateralCarcass, float RollingCoefficient = 0f);

/// <summary>Une surface du contact, déjà évaluée par le solveur : poids, profil, échelle de grip (charge, aquaplanage) et chaussée.</summary>
internal struct TireSurfaceContact
{
    public float Weight;
    public SurfacePhysicsProfile Profile;
    public float GripScale;
    public bool Paved;
}

/// <summary>Entrées d'une roue pour <see cref="DiscreteBrushModel.Step"/> : surfaces évaluées et grandeurs du début du pas.</summary>
internal readonly ref struct TireTangentInput(ReadOnlySpan<TireSurfaceContact> surfaces, float normalLoad, float longitudinalSpeed,
    float lateralSpeed, float treadSpeed, float slipVelocity, float inwardCamber, float thermalGrip, float lift, float twistDelta, float dt,
    float wheelRadius, float tireRateNPerMeter, bool hasSteering, float pressureRatio = 0f)
{
    public readonly ReadOnlySpan<TireSurfaceContact> Surfaces = surfaces;
    public readonly float NormalLoad = normalLoad, LongitudinalSpeed = longitudinalSpeed, LateralSpeed = lateralSpeed, TreadSpeed = treadSpeed,
        SlipVelocity = slipVelocity, InwardCamber = inwardCamber, ThermalGrip = thermalGrip, Lift = lift, TwistDelta = twistDelta, Dt = dt,
        WheelRadius = wheelRadius, TireRateNPerMeter = tireRateNPerMeter;
    public readonly bool HasSteering = hasSteering;
    /// <summary>Pression relative <c>dp = (p - p0) / p0</c>.</summary>
    public readonly float PressureRatio = pressureRatio;
}
