namespace RacingGame.Physics.Contracts;

/// <summary>Estimated tire-specific multipliers for off-track friction.</summary>
public readonly record struct OffTrackGripFactors(float Grass = 1f, float Gravel = 1f, float Sand = 1f, float Dirt = 1f, float Curb = 1f)
{
    public OffTrackGripFactors() : this(1f, 1f, 1f, 1f, 1f) { }
    public bool IsValid => Grass is >= .5f and <= 1.5f && Gravel is >= .5f and <= 1.5f &&
        Sand is >= .5f and <= 1.5f && Dirt is >= .5f and <= 1.5f && Curb is >= .5f and <= 1.5f;
}

/// <summary>Per-axle tire calibration. Values are simulation estimates, not manufacturer data.</summary>
public readonly record struct TireModelSettings(
    float WidthMeters, float MassKg, float InertiaKgM2, float CarcassStiffnessNPerM, float HeatCapacityJPerC,
    float CarcassTimeSeconds, float NominalPressureBar, float OptimalMinC, float OptimalMaxC,
    float ColdGripFloor, float HotGripLoss, float PressureSensitivity, float WearRate,
    float WearGripLoss)
{
    public OffTrackGripFactors? OffTrackGrip { get; init; }
    /// <summary>Load at which the tyre gives its nominal friction coefficient; load sensitivity is relative to it.
    /// Zero uses a quarter of the vehicle weight, the historical behaviour.</summary>
    public float NominalLoadNewtons { get; init; }

    /// <summary>Depth dug per megajoule of sliding energy deposited on the same strip of tread (mm/MJ, 0 to 50; 0 = no flat spot).</summary>
    public float FlatSpotDepthMmPerMJ { get; init; }

    /// <summary>Maximum flat-spot depth (mm); 0, or 0.2 to 8 when the dig rate is positive.</summary>
    public float FlatSpotMaxDepthMm { get; init; }

    /// <summary>Camber (rad, positive = top outward, as <c>steering.camberRadians</c>) of a wheel without steering geometry
    /// (rear, or front without a steering block), added to the camber read from the wheel axle (-0.2 to 0.2, 0 by default).</summary>
    public float StaticCamberRadians { get; init; }

    /// <summary>Camber thrust: lateral force per unit load and radian of inward lean, towards the lean (rad^-1, 0 to 6; 0 = none).</summary>
    public float CamberThrustPerRad { get; init; }

    /// <summary>Inward lean at which the lateral friction peaks (rad, 0 to 0.15).</summary>
    public float CamberGripOptimumRadians { get; init; }

    /// <summary>Curvature of the lateral friction around the optimum lean (rad^-2, 0 to 400; 0 = camber does not change mu).</summary>
    public float CamberGripLossPerRad2 { get; init; }

    /// <summary>Share of the lane load moved to the inner tread band per radian of inward lean (rad^-1, 0 to 15; 0 = none).</summary>
    public float CamberLoadShiftPerRad { get; init; }

    /// <summary>Longitudinal relaxation length: distance rolled for the slip ratio seen by the tread to follow a step in the wheel slip (m, 0 to 1; 0 = no lag).</summary>
    public float LongitudinalRelaxationLengthMeters { get; init; }

    /// <summary>Damping ratio of the lateral carcass as a spring-damper in rolling coordinates, in place of the first-order filter
    /// (0.2 to 3; 0 = first-order filter). The natural length is the lateral relaxation length of the surface profile.</summary>
    public float CarcassLateralDampingRatio { get; init; }

    /// <summary>Thermal model of the axle (three nodes); null keeps the single-node heating of the tread and carcass.</summary>
    public TireThermalSettings? Thermal { get; init; }

    internal bool UsesCamber => CamberThrustPerRad != 0f || CamberGripLossPerRad2 != 0f || CamberLoadShiftPerRad != 0f;

    /// <summary>Lateral friction multiplier at an inward lean (rad): 1 at zero lean, peak at the optimum, clamped to 0.5-1.5.</summary>
    internal float CamberGripFactor(float inwardRad) => CamberGripLossPerRad2 == 0f ? 1f :
        Math.Clamp(1f + CamberGripLossPerRad2 * (2f * CamberGripOptimumRadians * inwardRad - inwardRad * inwardRad), .5f, 1.5f);

    /// <summary>Fraction of load moved from the outer to the inner band (±0.9).</summary>
    internal float CamberLaneShift(float inwardRad) => Math.Clamp(CamberLoadShiftPerRad * inwardRad, -.9f, .9f);

    public bool IsValid => (!OffTrackGrip.HasValue || OffTrackGrip.Value.IsValid) && LongitudinalRelaxationLengthMeters is >= 0f and <= 1f &&
        (CarcassLateralDampingRatio == 0f || CarcassLateralDampingRatio is >= .2f and <= 3f) && StaticCamberRadians is >= -.2f and <= .2f && CamberThrustPerRad is >= 0f and <= 6f &&
        CamberGripOptimumRadians is >= 0f and <= .15f && CamberGripLossPerRad2 is >= 0f and <= 400f &&
        CamberLoadShiftPerRad is >= 0f and <= 15f && (NominalLoadNewtons == 0f || NominalLoadNewtons is >= 500f and <= 15000f) &&
        ((FlatSpotDepthMmPerMJ == 0f && FlatSpotMaxDepthMm == 0f) ||
         (FlatSpotDepthMmPerMJ is > 0f and <= 50f && FlatSpotMaxDepthMm is >= .2f and <= 8f)) && WidthMeters is >= .12f and <= .45f && MassKg is >= 3f and <= 40f && InertiaKgM2 is > 0f and <= 8f &&
        CarcassStiffnessNPerM is >= 50000f and <= 500000f && HeatCapacityJPerC is >= 2000f and <= 30000f &&
        CarcassTimeSeconds is >= 2f and <= 90f && NominalPressureBar is >= 0.8f and <= 4f &&
        OptimalMinC is >= 25f and <= 120f && OptimalMaxC > OptimalMinC && OptimalMaxC <= 160f &&
        ColdGripFloor is >= 0.5f and <= 1f && HotGripLoss is >= 0f and <= .6f &&
        PressureSensitivity is >= 0f and <= .5f && WearRate is >= 0f and <= .01f &&
        WearGripLoss is >= 0f and <= .6f && (Thermal is not { } thermal ||
            (thermal.IsValid && HeatCapacityJPerC - thermal.SurfaceHeatCapacityJPerC >= 1000f));

    public static TireModelSettings Generic => new(.24f, 10f, 1.2f, 180000f, 9000f, 18f,
        2.1f, 70f, 105f, .995f, .32f, .09f, .002f, .32f);
}
