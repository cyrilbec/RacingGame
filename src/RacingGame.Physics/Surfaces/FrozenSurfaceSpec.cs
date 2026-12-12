namespace RacingGame.Physics.Surfaces;

/// <summary>Coefficient de pneu d'un sol gelé, linéaire en la température entre la fusion et le froid, borné à ces deux valeurs.</summary>
public readonly record struct TemperatureFriction(float MeltCelsius, float MeltFriction, float ColdCelsius, float ColdFriction)
{
    /// <summary>Coefficient à <paramref name="celsius"/> : <c>MeltFriction</c> à la fusion et au-dessus, <c>ColdFriction</c> au froid et en dessous.</summary>
    public float At(float celsius) => ColdCelsius >= MeltCelsius ? MeltFriction
        : float.Lerp(MeltFriction, ColdFriction, Math.Clamp((MeltCelsius - celsius) / (MeltCelsius - ColdCelsius), 0f, 1f));
}

/// <summary>Neige tassée ou glace : coefficient dépendant de la température et paramètres de cisaillement de Janosi–Hanamoto
/// (cohésion, angle de frottement, module K) ; module de Bekker nul pour la glace (sol non enfonçable).</summary>
public readonly record struct FrozenSurfaceSpec(
    TemperatureFriction TemperatureDependent, float SlidingFrictionFraction,
    float CohesionPa, float FrictionAngleDegrees, float ShearModulusMeters,
    float SinkageExponent, float CohesiveModulus, float FrictionalModulus);
