using System.Numerics;

namespace RacingGame.Host.Presentation;

/// <summary>Plume settings; defaults are the contract constants (plan 40).</summary>
internal readonly record struct SprayPlumeSettings
{
    public const float DefaultGrooveDrainageM2PerS = 0.05f, DefaultMistFractionMax = 0.05f;
    public const float DefaultDropDiameterMeters = 1e-3f, DefaultCriticalWeber = 12f;
    public const float DefaultAirDensityKgPerM3 = 1.2f, DefaultSurfaceTensionNPerM = 0.072f;
    public const float DefaultEmitIntervalSeconds = 0.1f, DefaultMinPuffKg = 0.01f;
    public const float DefaultWakeCarryRatio = 0.6f, DefaultVelocityDecaySeconds = 0.8f;
    public const float DefaultInitialRadiusMeters = 0.5f, DefaultTurbulentDiffusivityM2PerS = 0.5f;
    public const float DefaultMassDecaySeconds = 2.5f, DefaultMaxAgeSeconds = 6f, DefaultRiseRatio = 0.5f;
    public const float DefaultExtinctionM2PerKg = 30f, DefaultCollectionEfficiency = 0.5f;

    public SprayPlumeSettings() { }

    public float GrooveDrainageM2PerS { get; init; } = DefaultGrooveDrainageM2PerS;
    public float MistFractionMax { get; init; } = DefaultMistFractionMax;
    public float DropDiameterMeters { get; init; } = DefaultDropDiameterMeters;
    public float CriticalWeber { get; init; } = DefaultCriticalWeber;
    public float AirDensityKgPerM3 { get; init; } = DefaultAirDensityKgPerM3;
    public float SurfaceTensionNPerM { get; init; } = DefaultSurfaceTensionNPerM;
    public float EmitIntervalSeconds { get; init; } = DefaultEmitIntervalSeconds;
    public float MinPuffKg { get; init; } = DefaultMinPuffKg;
    public float WakeCarryRatio { get; init; } = DefaultWakeCarryRatio;
    public float VelocityDecaySeconds { get; init; } = DefaultVelocityDecaySeconds;
    public float InitialRadiusMeters { get; init; } = DefaultInitialRadiusMeters;
    public float TurbulentDiffusivityM2PerS { get; init; } = DefaultTurbulentDiffusivityM2PerS;
    public float MassDecaySeconds { get; init; } = DefaultMassDecaySeconds;
    public float MaxAgeSeconds { get; init; } = DefaultMaxAgeSeconds;
    public float RiseRatio { get; init; } = DefaultRiseRatio;
    public float ExtinctionM2PerKg { get; init; } = DefaultExtinctionM2PerKg;
    public float CollectionEfficiency { get; init; } = DefaultCollectionEfficiency;
}

/// <summary>One car's input for a plume step; wheels ordered FL, FR, RL, RR.</summary>
internal readonly record struct SprayCarInput(Vector3 PositionMeters, Quaternion Orientation, Vector3 VelocityMps,
    Vector3 RearEmitterBodyMeters, Vector4 SprayKgPerS, Vector4 WaterDepthMeters);

internal readonly record struct SprayRates(float BowKgPerS, float JetKgPerS, float MistKgPerS);

internal readonly record struct SprayPuff(Vector3 CenterMeters, Vector3 VelocityMps, float RadiusMeters,
    float MassKg, float OpticalDepth, float AgeSeconds);

/// <summary>Spray plume of the cars: bow wave / jet / mist split, wake puffs, concentration, windscreen intake. Skeleton: formulas in prompt 02.</summary>
internal sealed class SprayPlume
{
    public const int MaxCars = 32, PuffsPerCar = 64;

    public SprayPlume(SprayPlumeSettings settings) => throw new NotImplementedException();

    public static SprayRates Split(float sprayKgPerS, float waterDepthMeters, float speedMps, in SprayPlumeSettings s) => throw new NotImplementedException();

    public void Reset() => throw new NotImplementedException();

    /// <summary>Index 0 = player, i + 1 = opponent i.</summary>
    public void Step(float dt, ReadOnlySpan<SprayCarInput> cars) => throw new NotImplementedException();

    public SprayRates Rates(int car, int wheel) => throw new NotImplementedException();

    public int PuffCount(int car) => throw new NotImplementedException();

    /// <summary>k = 0: oldest puff.</summary>
    public SprayPuff Puff(int car, int k) => throw new NotImplementedException();

    public float Concentration(Vector3 pointMeters, int excludedCar) => throw new NotImplementedException();

    public float WindscreenIntake(Vector3 pointMeters, Vector3 velocityMps, int excludedCar) => throw new NotImplementedException();
}
