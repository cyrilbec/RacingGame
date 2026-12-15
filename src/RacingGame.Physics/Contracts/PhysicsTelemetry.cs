using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Contracts;

public struct PhysicsTelemetry
{
    public long SimulationTick;
    public float SpeedMps;
    public float EngineRpm;
    public EngineTelemetry Engine;
    /// <summary>Throttle the combustion sees, in [0, 1]: pedal after shaping, traction control and pit limiter, or the downshift blip; 0 during a shift cut.</summary>
    public float EngineThrottle01;
    public DrivetrainTelemetry Drivetrain;
    public GearChangeTelemetry GearChange;
    /// <summary>Current total vehicle mass in kg (empty vehicle, driver, fuel and ballast).</summary>
    public float VehicleMassKg;
    public Vector3 TotalForceNewtons;
    public Vector3 TotalMomentNm;
    public uint FaultFlags;
    public int ChassisContactCount;
    public bool ChassisSoilContact;
    public Vector3 ChassisImpulseNewtonSeconds;
    public WheelTelemetry FrontLeft;
    public WheelTelemetry FrontRight;
    public WheelTelemetry RearLeft;
    public WheelTelemetry RearRight;
    public ForceFeedbackOutput? ForceFeedback;
    public AeroTelemetry? Aero;
    /// <summary>ABS brake pressure fraction per wheel (FL, FR, RL, RR); 1 when the ABS is idle or absent.</summary>
    public Vector4 AbsBrakePressure;
    /// <summary>Cycling ABS modulator state; zero without a <c>cycle</c> section.</summary>
    public AbsModulatorTelemetry AbsModulator;
    /// <summary>Engine torque demand kept by traction control; 1 when idle or absent.</summary>
    public float TractionTorqueFraction;
    /// <summary>Fuel left in kg, 0 without a <c>fuel</c> section.</summary>
    public float FuelLevelKg;
    public float WaterTempC;
    public float OilTempC;
    /// <summary>Throttle share left by the pit limiter; 1 when idle or absent.</summary>
    public float PitLimiterThrottleCap;
    /// <summary>Energy stored by the hybrid system (kJ); 0 without an <c>engine.hybrid</c> section.</summary>
    public float HybridEnergyKj;
    /// <summary>Mechanical power of the electric motor (kW), positive when deploying, negative when regenerating.</summary>
    public float HybridPowerKw;
    /// <summary>Energy stored by the hybrid system as a fraction of the capacity (0 to 1); 0 without an <c>engine.hybrid</c> section.</summary>
    public float HybridEnergyFraction;
    /// <summary>Remaining push-to-pass quota (s); 0 without an <c>engine.pushToPass</c> section.</summary>
    public float PushToPassRemainingSeconds;
    /// <summary>Push-to-pass is active.</summary>
    public bool PushToPassActive;
    /// <summary>Delay before the push-to-pass can be activated again (s).</summary>
    public float PushToPassCooldownSeconds;
}

/// <summary>Openness in manifest order, with up to four devices. Unused positions are zero.</summary>
public readonly record struct ActiveAeroState(int Count, Vector4 Openings);

/// <summary>Aerodynamic loads in chassis-local ISO 8855 axes, about the sprung centre of mass.</summary>
public readonly record struct AeroTelemetry(
    float AirDensityKgPerM3, float DynamicPressurePa, Vector3 LocalAirVelocityMps, float BetaRadians,
    Vector4 CornerRideHeightsMeters, byte GroundSampleMask, float FrontRideHeightMeters, float RearRideHeightMeters,
    float DragNewtons, float FrontDownforceNewtons, float RearDownforceNewtons, float SideForceNewtons,
    float? FrontBalance01, Vector3 ForceNewtons, Vector3 MomentNm, float Stall01,
    float FlexFactor, ActiveAeroState ActiveAero);

/// <summary>Forces use the steered wheel's forward and left axes on the contact plane.</summary>
public readonly record struct WheelTelemetry(
    bool HasContact, SurfaceType Surface, float NormalLoadNewtons,
    float LongitudinalForceNewtons, float LateralForceNewtons,
    float LongitudinalSlipRatio, float SlipAngleRadians,
    float SuspensionCompressionMeters, float GripUtilization, float DriveTorqueNm, float EffectiveSlipAngleRadians)
{
    public float DominantSurfaceWeight { get; init; }
    public float SinkageMeters { get; init; }
    public float SoilResistanceNewtons { get; init; }
    public float StaticGripWeight { get; init; }
    public float TireDeflectionMeters { get; init; }
    /// <summary>Depth of the tyre's flat spot (max - min of the circumferential profile), m.</summary>
    public float FlatSpotDepthMeters { get; init; }
    /// <summary>Deflection removed from the tyre this step by the flat spot under the patch (>= 0 when the radius is smaller), m.</summary>
    public float FlatSpotDeficitMeters { get; init; }
    /// <summary>Contamination of the tread, from 0 to 1.</summary>
    public float TireContamination { get; init; }
    /// <summary>Emission rates of the last step (smoke, steam, spray, dust, debris), zero without contact.</summary>
    public TireEmissionRates Emission { get; init; }
    public float SuspensionSpeedMps { get; init; }
    public float SuspensionForceNewtons { get; init; }
    public float PneumaticTrailMeters { get; init; }
    public float AligningMomentNm { get; init; }
    public float StaticTwistMomentNm { get; init; }
    /// <summary>Aquaplaning lift of the tyre, from 0 (on the road) to 1 (afloat); zero without water on the track.</summary>
    public float AquaplaningLift01 { get; init; }
    /// <summary>Mean water depth under the tread (m), from the water state or the track sample.</summary>
    public float WaterDepthMeters { get; init; }
    /// <summary>Brush saturation of the tyre: 0 at rest, 1 when the whole contact patch slides (peak force), above 1 past the peak; zero without contact.</summary>
    public float TireSaturation { get; init; }
    /// <summary>Speed of the tread over the road (m/s), longitudinal and lateral slip combined; zero without contact.</summary>
    public float SlideSpeedMps { get; init; }
    public float SteeringPivotMomentNm { get; init; }
    public float NormalForcePivotMomentNm { get; init; }
    public float LongitudinalForcePivotMomentNm { get; init; }
    public float LateralForcePivotMomentNm { get; init; }
    public float RollingAligningPivotMomentNm { get; init; }
    public float StaticTwistPivotMomentNm { get; init; }
    /// <summary>Gyroscopic moment of the wheel spin about the steering pivot (N.m, sign of the other pivot moments); part of <see cref="SteeringPivotMomentNm"/>.</summary>
    public float GyroscopicPivotMomentNm { get; init; }
    public float WheelToColumnRatio { get; init; }
    public float SteeringAngleRadians { get; init; }
    public float CamberAngleRadians { get; init; }
    public Vector3 ContactPositionMeters { get; init; }
    /// <summary>Normalized contact patch weights in enum order: dry, wet, gravel, mud, snow, ice, dirt.</summary>
    /// <summary>Sec, mouillé, herbe, gravier.</summary>
    public Vector4 SurfaceWeights0To3 { get; init; }
    /// <summary>Sable, terre, vibreur.</summary>
    public Vector3 SurfaceWeights4To6 { get; init; }
}
