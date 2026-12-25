using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Configuration;

// Per-component sections of the physics manifest (engine, gearbox, suspension, tires, differentials, surfaces, aids).
public sealed class EngineConfiguration
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; set; }
    public float IdleRpm { get; init; }
    public float RedlineRpm { get; init; }
    public List<float[]> TorqueCurve { get; set; } = [];
    public TurboEngineSpecs Turbo { get; init; }
    public EngineDynamicsSpecs? Dynamics { get; init; }
    public EngineCylindersSpecs? Cylinders { get; init; }
    public EngineLimiterSpecs? Limiter { get; init; }
    // Blocs du plan 112 : internes pour rester hors de l'empreinte publique des manifestes (JsonContextScenarios).
    [JsonInclude] internal EngineFrictionConfiguration? Friction { get; init; }
    [JsonInclude] internal PushToPassConfiguration? PushToPass { get; init; }
    [JsonInclude] internal HybridConfiguration? Hybrid { get; init; }
}

/// <summary><c>engine.friction</c>: FMEP coefficients, pumping pressure and stroke. Every field is required.</summary>
public sealed class EngineFrictionConfiguration
{
    public float? FmepConstantBar { get; set; }
    public float? FmepPerPistonSpeedBar { get; set; }
    public float? FmepPerPistonSpeedSquaredBar { get; set; }
    public float? PmepClosedThrottleBar { get; set; }
    public float? StrokeMm { get; set; }
}

/// <summary><c>engine.pushToPass</c>: boost increase and quota. Every field is required; a zero maximum activation means no limit.</summary>
public sealed class PushToPassConfiguration
{
    public float? BoostIncreaseBar { get; set; }
    public float? TotalSeconds { get; set; }
    public float? MaximumActivationSeconds { get; set; }
    public float? CooldownSeconds { get; set; }
}

/// <summary><c>engine.hybrid</c>: electric motor, storage and efficiencies. Optional: initialChargeFraction (1), brakeRegenFraction (0), restartEnabled (false).</summary>
public sealed class HybridConfiguration
{
    public float? MotorMaxTorqueNm { get; set; }
    public float? MotorMaxPowerKw { get; set; }
    public float? RegenMaxPowerKw { get; set; }
    public float? StorageCapacityKj { get; set; }
    public float? InitialChargeFraction { get; set; }
    public float? DeployEfficiency { get; set; }
    public float? RegenEfficiency { get; set; }
    public float? BrakeRegenFraction { get; set; }
    public bool? RestartEnabled { get; set; }
}

/// <summary><c>physics.brakes</c>: only the <c>thermal</c> block for now.</summary>
public sealed class BrakesConfiguration
{
    /// <summary>Handbrake torque per rear wheel (N·m, finite, &gt;= 0); absent = 2400.</summary>
    public float? HandbrakeTorqueNm { get; set; }
    public BrakeThermalConfiguration? Thermal { get; set; }
}

public sealed class BrakeThermalConfiguration
{
    public BrakeDiscThermalConfiguration? Front { get; set; }
    public BrakeDiscThermalConfiguration? Rear { get; set; }
}

/// <summary>Thermal model of one disc; every field is required except maxTemperatureC (1200).</summary>
public sealed class BrakeDiscThermalConfiguration
{
    public float? DiscMassKg { get; set; }
    public float? DiscSpecificHeatJPerKgK { get; set; }
    public float? CoolingAreaM2 { get; set; }
    public float? ConvectionBaseWPerM2K { get; set; }
    public float? ConvectionSpeedCoefficient { get; set; }
    public float? Emissivity { get; set; }
    public float? HeatToDiscFraction { get; set; }
    public List<float[]>? FrictionCurve { get; set; }
    public float? NominalFriction { get; set; }
    public float? MaxTemperatureC { get; set; }
}
public sealed class GearboxConfiguration
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; set; }
    public List<float> ForwardRatios { get; set; } = [];
    public float ReverseRatio { get; init; }
    public float FinalDriveRatio { get; init; }
    public float TorqueConverterStallRpm { get; init; }
    public ClutchDynamicsSpecs? Clutch { get; init; }
    public TorqueConverterDynamicsSpecs? Converter { get; init; }
    public float? InputInertiaKgM2 { get; init; }
    public DriveshaftSpecs? Driveshafts { get; init; }
    public float? Efficiency { get; init; }
    public List<AutomaticGearShift>? ShiftSchedule { get; init; }
    public GearChangeSpecs? ShiftDynamics { get; init; }

    public int SelectForwardGear(int gear, float engineRpm, float speedMps, float throttle)
    {
        if (gear < 1 || gear > ForwardRatios.Count) return gear;
        if (ShiftSchedule is not { } schedule)
        {
            if (gear < ForwardRatios.Count && engineRpm >= 6350f) return gear + 1;
            if (gear > 1 && engineRpm > 0f && engineRpm <= 2450f && speedMps > 4f) return gear - 1;
            return gear;
        }

        float speedKph = speedMps * 3.6f;
        if (gear <= schedule.Count && speedKph >= schedule[gear - 1].UpshiftKph(throttle)) return gear + 1;
        if (gear > 1 && speedKph <= schedule[gear - 2].DownshiftKph(throttle)) return gear - 1;
        return gear;
    }
}

public readonly record struct AutomaticGearShift(float LightUpshiftKph, float FullUpshiftKph,
    float CoastDownshiftKph, float FullDownshiftKph)
{
    internal bool IsValid => float.IsFinite(FullUpshiftKph) && CoastDownshiftKph > 0f &&
        CoastDownshiftKph < LightUpshiftKph && LightUpshiftKph <= FullUpshiftKph &&
        CoastDownshiftKph <= FullDownshiftKph && FullDownshiftKph < FullUpshiftKph;

    internal float UpshiftKph(float throttle) => LightUpshiftKph + (FullUpshiftKph - LightUpshiftKph) * throttle;
    internal float DownshiftKph(float throttle) => CoastDownshiftKph + (FullDownshiftKph - CoastDownshiftKph) * throttle;
}
/// <summary><c>physics.chassis</c>: the torsion of the body for now (<c>torsion</c>: <c>stiffnessNmPerDegree</c>, <c>dampingNmsPerDegree</c>, <c>frontInertiaShare</c>).</summary>
internal sealed class ChassisConfiguration
{
    public ChassisTorsionSpecs? Torsion { get; set; }
}

public sealed class SuspensionConfiguration
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; set; }
    public float TravelMeters { get; init; }
    public float SpringRateNPerMeter { get; init; }
    public float DampingNsPerMeter { get; init; }
    public HydraulicDamperSpecs HydraulicDampers { get; init; }
    public UnsprungWheelSpecs? UnsprungWheel { get; init; }
    public AxleSuspensionConfiguration? Front { get; init; }
    public AxleSuspensionConfiguration? Rear { get; init; }
}

public sealed class AxleSuspensionConfiguration
{
    public float? TravelMeters { get; init; }
    public float? SpringRateNPerMeter { get; init; }
    public float? DampingNsPerMeter { get; init; }
    public HydraulicDamperSpecs? HydraulicDampers { get; init; }
    public UnsprungWheelSpecs? UnsprungWheel { get; init; }
    public float AntiRollRateNPerMeter { get; init; }
    /// <summary>Anchor points of the suspension; absent = wheel sliding on the vertical axis of the chassis.</summary>
    public SuspensionKinematicsConfiguration? Kinematics { get; init; }
    /// <summary>Third (heave) spring of the axle (<c>rateNPerMeter</c>, <c>dampingNsPerMeter</c>, <c>gapMeters</c>); absent = none. Requires
    /// <c>kinematics</c>. Internal: outside the public fingerprint of the manifests.</summary>
    [JsonInclude] internal HeaveSpringSpecs? HeaveSpring { get; init; }
    /// <summary>Dry friction of the dampers (<c>forceN</c>, <c>preSlidingMeters</c>); absent = none. Internal: outside the public fingerprint.</summary>
    [JsonInclude] internal DamperFrictionSpecs? DamperFriction { get; init; }

    internal AxleSuspensionSpecs ToSpec(SuspensionConfiguration shared) => new(
        TravelMeters ?? shared.TravelMeters, SpringRateNPerMeter ?? shared.SpringRateNPerMeter,
        DampingNsPerMeter ?? shared.DampingNsPerMeter, HydraulicDampers ?? shared.HydraulicDampers, AntiRollRateNPerMeter,
        Kinematics?.ToSpec()) { HeaveSpring = HeaveSpring, DamperFriction = DamperFriction };
}
public sealed class TireConfiguration
{
    public float? WidthMeters { get; init; }
    public TireModelSettings? FrontModel { get; init; }
    public TireModelSettings? RearModel { get; init; }
    /// <summary>Compound per axle; absent = surfaces carry absolute coefficients (legacy).</summary>
    public TireCompoundSetConfiguration? Compound { get; init; }
    /// <summary>Several compounds (slick, wet...) chosen when the simulation is created; replaces <c>compound</c> and
    /// <c>physics.surfaces</c>, which then move into each entry.</summary>
    public TireCompoundCatalogConfiguration? Compounds { get; init; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalSpecs { get; set; }
    public float RadiusMeters { get; init; }
    public float LongitudinalGrip { get; init; }
    public float LateralGrip { get; init; }
    public float RollingResistance { get; init; }
    public float ContactPatchHalfLengthMeters { get; init; }
    public float ContactPatchHalfWidthMeters { get; init; }
    public float? WheelInertiaKgM2 { get; init; }
    public float? StaticStiffness { get; init; }
    public float? StaticVelocityDamping { get; init; }
    public float? LongitudinalSlipStiffness { get; init; }
}
public sealed class DifferentialSetConfiguration { public DifferentialConfiguration Front { get; set; } = new(); public DifferentialConfiguration Center { get; set; } = new(); public DifferentialConfiguration Rear { get; set; } = new(); }
public sealed class DifferentialConfiguration
{
    public float PreloadNm { get; init; }
    public float AccelerationLockPercent { get; init; }
    public float DecelerationLockPercent { get; init; }
    public float ThrottleSensitivity { get; init; }
    public float BrakeSensitivity { get; init; }
    public float SteeringSensitivity { get; init; }
    public float AxleSpeedDifferenceSensitivity { get; init; }
    public float HandbrakeDisengageThreshold { get; init; }
    public float ViscousCouplingNmPerRadPerSec { get; init; }
    /// <summary>Autobloquant à rampes de l'essieu ; exclusif de preloadNm, des verrouillages et de la sensibilité au régime.</summary>
    public RampLsdConfiguration? RampLsd { get; init; }
    /// <summary>Torque-distribution law of the axle (<c>clutch</c> by default); ignored by the centre differential.</summary>
    public DifferentialKind Kind { get; init; }
    /// <summary>Fraction of the axle torque locked by the clutch-pack ramp (0 to 1) when the axle has no <c>rampLsd</c>. Default 0.3. Internal: outside the public fingerprint of the manifests; <c>set</c> keeps the initializer when absent.</summary>
    [JsonInclude] internal float ClutchRampLockFraction { get; set; } = 0.3f;
    /// <summary>Fraction of the total torque locked by the centre differential (0 to 1). Default 0.25.</summary>
    [JsonInclude] internal float CenterLockFraction { get; set; } = 0.25f;
    /// <summary>Centre lock gain per rad/s of front-rear speed difference (0 to 1). Default 0.03.</summary>
    [JsonInclude] internal float CenterSpeedGain { get; set; } = 0.03f;
    /// <summary>Upper bound of the centre lock speed correction (0 to 1). Default 0.2.</summary>
    [JsonInclude] internal float CenterSpeedCorrectionMax { get; set; } = 0.2f;
    public ActiveDiffConfig ToSpec() => new(PreloadNm, AccelerationLockPercent, DecelerationLockPercent,
        ThrottleSensitivity, BrakeSensitivity, SteeringSensitivity, AxleSpeedDifferenceSensitivity, RampLsd?.ToSpec(), Kind)
    {
        ClutchRampLockFraction = ClutchRampLockFraction, CenterLockFraction = CenterLockFraction,
        CenterSpeedGain = CenterSpeedGain, CenterSpeedCorrectionMax = CenterSpeedCorrectionMax
    };
}
/// <summary>Bloc <c>rampLsd</c> du manifeste. Toutes les bornes sont dans <see cref="RampLimitedSlipSpecs"/>.</summary>
public sealed class RampLsdConfiguration
{
    public float PreloadNm { get; init; }
    public float PowerRampDeg { get; init; }
    public float CoastRampDeg { get; init; }
    public int FrictionFaces { get; init; }
    public float FrictionCoefficient { get; init; }
    public float FrictionRadiusMeters { get; init; }
    public float RampRadiusMeters { get; init; }
    public RampLimitedSlipSpecs ToSpec() => RampLimitedSlipSpecs.Create(PreloadNm, PowerRampDeg, CoastRampDeg,
        FrictionFaces, FrictionCoefficient, FrictionRadiusMeters, RampRadiusMeters);
}
public sealed class SurfaceSetConfiguration
{
    public SurfaceProfileConfiguration TarmacDry { get; set; } = new();
    public SurfaceProfileConfiguration TarmacWet { get; set; } = new();
}
/// <summary>
/// <c>physics.tires.compound</c>: what the rubber does, per axle (<c>front</c>, and <c>rear</c> which defaults to
/// the front one). Peak friction coefficients, slip response, drag and sliding behaviour; surfaces only scale it.
/// </summary>
public sealed class TireCompoundSetConfiguration
{
    public TireCompoundConfiguration Front { get; set; } = new();
    public TireCompoundConfiguration? Rear { get; init; }
}

/// <summary><c>physics.tires.compounds</c>: the compounds a car can be fitted with and the one used by default.</summary>
public sealed class TireCompoundCatalogConfiguration
{
    /// <summary>Name of the compound used when none is requested; null = the first of the list.</summary>
    public string? Default { get; init; }
    public List<TireCompoundVariantConfiguration>? List { get; init; }

    /// <summary>Squeal character of the named compound; the defaults when it declares none.</summary>
    internal TireSquealSpecs Squeal(string name) =>
        List?.FirstOrDefault(variant => string.Equals(variant.Name, name, StringComparison.OrdinalIgnoreCase))?.Squeal?.ToSpecs() ?? TireSquealSpecs.Default;
}

/// <summary>One fitted compound: rubber, surface multipliers, tread, and the tire-model fields that differ from
/// <c>frontModel</c>/<c>rearModel</c>.</summary>
public sealed class TireCompoundVariantConfiguration
{
    public string? Name { get; init; }
    public string? Label { get; init; }
    public TireCompoundSetConfiguration? Compound { get; init; }
    public SurfaceSetConfiguration? Surfaces { get; init; }
    /// <summary>Tread depth of the new tire (mm); 0 for a slick.</summary>
    public float TreadDepthMm { get; init; }
    /// <summary>Water depth the grooves clear at full tread (mm, at most the tread depth); 0 for a slick.</summary>
    public float EvacuationMm { get; init; }
    /// <summary>Tire-model fields (names of <c>frontModel</c>) replaced for both axles; the other fields are kept.</summary>
    public Dictionary<string, JsonElement>? ModelOverrides { get; init; }
    /// <summary>As <see cref="ModelOverrides"/>, for the front axle only (applied after it).</summary>
    public Dictionary<string, JsonElement>? FrontModelOverrides { get; init; }
    /// <summary>As <see cref="ModelOverrides"/>, for the rear axle only (applied after it).</summary>
    public Dictionary<string, JsonElement>? RearModelOverrides { get; init; }
    /// <summary>Squeal character of this compound; null = <see cref="TireSquealSpecs.Default"/> (racing slick).</summary>
    public TireSquealConfiguration? Squeal { get; init; }
}

/// <summary><c>squeal</c> of a compound entry; an absent field keeps its value of <see cref="TireSquealSpecs.Default"/>.</summary>
public sealed class TireSquealConfiguration
{
    public float? OnsetSaturation { get; init; }
    public float? FullSaturation { get; init; }
    public float? OnsetSlideSpeedMps { get; init; }
    public float? FullSlideSpeedMps { get; init; }

    internal void Validate(string compound)
    {
        if (!ToSpecs().IsValid)
            throw new InvalidDataException($"physics.tires.compounds '{compound}': squeal requires onsetSaturation in [0.2, 5] below fullSaturation (at most 10) and onsetSlideSpeedMps in [0, 20] below fullSlideSpeedMps (at most 60).");
    }

    internal TireSquealSpecs ToSpecs()
    {
        TireSquealSpecs defaults = TireSquealSpecs.Default;
        return new(OnsetSaturation ?? defaults.OnsetSaturation, FullSaturation ?? defaults.FullSaturation,
            OnsetSlideSpeedMps ?? defaults.OnsetSlideSpeedMps, FullSlideSpeedMps ?? defaults.FullSlideSpeedMps);
    }
}

/// <summary>
/// Squeal character of a compound. The level rises with the brush saturation of the tyre (<c>WheelTelemetry.TireSaturation</c>:
/// 1 = the whole contact patch slides, i.e. the tyre's own peak slip angle or slip ratio) and with the speed of the tread over the road.
/// </summary>
/// <param name="OnsetSaturation">Saturation at which the squeal starts (0.2 to 5).</param>
/// <param name="FullSaturation">Saturation of the full squeal (above the onset, at most 10).</param>
/// <param name="OnsetSlideSpeedMps">Tread sliding speed at which the squeal starts (m/s, 0 to 20).</param>
/// <param name="FullSlideSpeedMps">Tread sliding speed of the full squeal (m/s, above the onset, at most 60).</param>
public readonly record struct TireSquealSpecs(float OnsetSaturation, float FullSaturation, float OnsetSlideSpeedMps, float FullSlideSpeedMps)
{
    /// <summary>A racing slick: quiet until its whole contact patch slides. A treaded or harder tyre starts earlier.</summary>
    public static TireSquealSpecs Default => new(1.15f, 2.5f, 1.5f, 8f);

    public bool IsValid => OnsetSaturation is >= .2f and <= 5f && FullSaturation > OnsetSaturation && FullSaturation <= 10f &&
        OnsetSlideSpeedMps is >= 0f and <= 20f && FullSlideSpeedMps > OnsetSlideSpeedMps && FullSlideSpeedMps <= 60f;
}

/// <summary>Compound of one axle. Units and meaning follow <see cref="SurfacePhysicsProfile"/>; 0 = unset.</summary>
public sealed class TireCompoundConfiguration
{
    public float LongitudinalGrip { get; init; }
    public float LateralGrip { get; init; }
    public float PeakSlipAngleDegrees { get; init; }
    public float LoadSensitivity { get; init; }
    public float LateralRelaxationLengthMeters { get; init; }
    public float StaticGripMultiplier { get; init; }
    public float LateralSlidingGripFraction { get; init; }
    public float SlidingVelocityScaleMps { get; init; }
    public float RollingResistance { get; init; }
    public BrakeSlipCurve? BrakeSlip { get; init; }
    public TractionSlipCurve? TractionSlip { get; init; }
    internal bool IsValid => LongitudinalGrip > 0f && LateralGrip > 0f && PeakSlipAngleDegrees > 0f &&
        float.IsFinite(LongitudinalGrip + LateralGrip + PeakSlipAngleDegrees + RollingResistance);
}

public sealed class SurfaceProfileConfiguration
{
    /// <summary>Absolute peak coefficients (legacy, without a compound). With a compound, use the multipliers.</summary>
    public float LongitudinalGrip { get; init; }
    public float LateralGrip { get; init; }
    /// <summary>Scale of the compound's longitudinal / lateral grip on this surface; setting either makes the
    /// surface inherit the compound (grip, slip response, drag) for every field it does not set itself.</summary>
    public float? LongitudinalGripMultiplier { get; init; }
    public float? LateralGripMultiplier { get; init; }
    /// <summary>Scale of the compound's rolling resistance on this surface (default 1).</summary>
    public float? RollingResistanceMultiplier { get; init; }
    public float WaterDepthMeters { get; init; }
    public float AquaplaningSpeedMps { get; init; }
    public float SurfaceRoughness { get; init; }
    public float RoughnessLoadAmplitude { get; init; }
    // The fields below override the compound when set (an explicit 0 included); unset = compound value, or 0 without one.
    public float? PeakSlipAngleDegrees { get; init; }
    public float? RollingResistance { get; init; }
    public float? LoadSensitivity { get; init; }
    public float? LateralRelaxationLengthMeters { get; init; }
    public BrakeSlipCurve? BrakeSlip { get; init; }
    public TractionSlipCurve? TractionSlip { get; init; }
    public float? StaticGripMultiplier { get; init; }
    public float? LateralSlidingGripFraction { get; init; }
    public float? SlidingVelocityScaleMps { get; init; }

    internal bool UsesCompound => LongitudinalGrip <= 0f && LateralGrip <= 0f &&
        (LongitudinalGripMultiplier is not null || LateralGripMultiplier is not null);

    public SurfacePhysicsProfile ToSpec(TireCompoundConfiguration? compound = null)
    {
        TireCompoundConfiguration? source = UsesCompound ? compound : null;
        TireCompoundConfiguration c = source ?? new();
        bool inherit = source is not null;
        float longitudinal = inherit ? c.LongitudinalGrip * (LongitudinalGripMultiplier ?? 1f) : LongitudinalGrip;
        float lateral = inherit ? c.LateralGrip * (LateralGripMultiplier ?? 1f) : LateralGrip;
        float rolling = RollingResistance ?? (inherit ? c.RollingResistance * (RollingResistanceMultiplier ?? 1f) : 0f);
        return new(longitudinal, lateral,
            (PeakSlipAngleDegrees ?? c.PeakSlipAngleDegrees) * (MathF.PI / 180f),
            rolling, WaterDepthMeters, AquaplaningSpeedMps,
            SurfaceRoughness, RoughnessLoadAmplitude)
        {
            LoadSensitivity = LoadSensitivity ?? c.LoadSensitivity,
            LateralRelaxationLengthMeters = LateralRelaxationLengthMeters ?? c.LateralRelaxationLengthMeters,
            BrakeSlip = BrakeSlip ?? c.BrakeSlip,
            TractionSlip = TractionSlip ?? c.TractionSlip,
            StaticGripMultiplier = StaticGripMultiplier ?? c.StaticGripMultiplier,
            LateralSlidingGripFraction = LateralSlidingGripFraction ?? c.LateralSlidingGripFraction,
            SlidingVelocityScaleMps = SlidingVelocityScaleMps ?? c.SlidingVelocityScaleMps
        };
    }
}

public sealed class DriverAidsConfiguration
{
    public AbsSpecs? Abs { get; init; }
    public TractionControlSpecs? TractionControl { get; init; }
}
