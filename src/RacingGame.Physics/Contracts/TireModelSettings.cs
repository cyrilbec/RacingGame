namespace RacingGame.Physics.Contracts;

/// <summary>Per-axle tire calibration. Values are simulation estimates, not manufacturer data.</summary>
public readonly record struct TireModelSettings(
    float WidthMeters, float MassKg, float InertiaKgM2, float CarcassStiffnessNPerM, float HeatCapacityJPerC,
    float CarcassTimeSeconds, float NominalPressureBar, float OptimalMinC, float OptimalMaxC,
    float ColdGripFloor, float HotGripLoss, float PressureSensitivity, float WearRate,
    float WearGripLoss)
{
    /// <summary>Load at which the tyre gives its nominal friction coefficient; load sensitivity is relative to it.
    /// Zero uses a quarter of the vehicle weight, the historical behaviour.</summary>
    public float NominalLoadNewtons { get; init; }

    /// <summary>Depth dug per megajoule of sliding energy deposited on the same strip of tread (mm/MJ, 0 to 50; 0 = no flat spot).</summary>
    public float FlatSpotDepthMmPerMJ { get; init; }

    /// <summary>Maximum flat-spot depth (mm); 0, or 0.2 to 8 when the dig rate is positive.</summary>
    public float FlatSpotMaxDepthMm { get; init; }

    public bool IsValid => (NominalLoadNewtons == 0f || NominalLoadNewtons is >= 500f and <= 15000f) &&
        ((FlatSpotDepthMmPerMJ == 0f && FlatSpotMaxDepthMm == 0f) ||
         (FlatSpotDepthMmPerMJ is > 0f and <= 50f && FlatSpotMaxDepthMm is >= .2f and <= 8f)) && WidthMeters is >= .12f and <= .45f && MassKg is >= 3f and <= 40f && InertiaKgM2 is > 0f and <= 8f &&
        CarcassStiffnessNPerM is >= 50000f and <= 500000f && HeatCapacityJPerC is >= 2000f and <= 30000f &&
        CarcassTimeSeconds is >= 2f and <= 90f && NominalPressureBar is >= 0.8f and <= 4f &&
        OptimalMinC is >= 25f and <= 120f && OptimalMaxC > OptimalMinC && OptimalMaxC <= 160f &&
        ColdGripFloor is >= 0.5f and <= 1f && HotGripLoss is >= 0f and <= .6f &&
        PressureSensitivity is >= 0f and <= .5f && WearRate is >= 0f and <= .01f &&
        WearGripLoss is >= 0f and <= .6f;

    public static TireModelSettings Generic => new(.24f, 10f, 1.2f, 180000f, 9000f, 18f,
        2.1f, 70f, 105f, .995f, .32f, .09f, .002f, .32f);
}
