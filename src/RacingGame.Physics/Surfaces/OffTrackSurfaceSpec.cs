namespace RacingGame.Physics.Surfaces;

/// <summary>Propriétés d'un sol hors piste, indépendantes du circuit et du véhicule ; unités SI.</summary>
public readonly record struct OffTrackSurfaceSpec(
    float PeakFriction, float SlidingFrictionFraction, float SlidingVelocityScaleMps,
    float PeakSlipRatio, float PeakSlipAngleDegrees, float WetFrictionFactor,
    float LayerDepthMeters, float SinkageExponent, float CohesiveModulus, float FrictionalModulus,
    float SpeedReliefMps, float SlipSinkageGain, float SinkTimeConstantSeconds,
    float BulldozingCoefficient, float SoilDensityKgM3, float ChassisFriction,
    float Roughness, float RoughnessLoadAmplitude, float RoughnessWavelengthMeters,
    float SoilInertiaCoefficient = 0f);

public readonly record struct CurbSurfaceSpec(float DryGripFactor, float WetGripFactor, float SlidingFrictionFraction);

public readonly record struct TireContaminationSpec(float PickupPerJoule, float PickupPerMeter,
    float MaxGripLoss, float CleanDistanceMeters, float SlideCleaningGain);
