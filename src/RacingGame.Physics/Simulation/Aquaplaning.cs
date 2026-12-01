namespace RacingGame.Physics.Simulation;

/// <summary>
/// Dynamic aquaplaning of one tyre (Horne): the speed at which the water wedge lifts the tread falls with the
/// pressure and rises as the film gets thinner. Initial constants of the contract, to be calibrated.
/// </summary>
public static class Aquaplaning
{
    /// <summary>Horne coefficient: v = 1.76 √p, p in kPa, v in m/s.</summary>
    public const float HorneCoefficient = 1.76f;
    /// <summary>Depth at which the film no longer rises the onset speed (m).</summary>
    public const float ReferenceDepthMeters = 0.003f;
    /// <summary>Depth scale of the lift saturation once the speed is past the onset: f(h) = 1 − exp(−h / scale) (m).</summary>
    public const float FullLiftDepthMeters = 0.0019f;
    public const float OnsetLow = 0.75f, OnsetHigh = 1.1f, MaxThinFilmFactor = 2.5f, ThinFilmExponent = 0.3f;
    /// <summary>Share of the grip lost at full lift.</summary>
    public const float GripLoss = 0.85f;
    /// <summary>Share of the pneumatic trail (brush half-length) lost at full lift.</summary>
    public const float TrailLoss = 0.8f;

    /// <summary>Speed at which the water wedge starts to lift a tread under a film of <paramref name="effectiveDepthMeters"/>
    /// (depth left once the grooves have cleared theirs), in m/s.</summary>
    public static float OnsetSpeed(float effectiveDepthMeters, float pressureKilopascals) =>
        HorneCoefficient * MathF.Sqrt(pressureKilopascals) *
        Math.Clamp(MathF.Pow(ReferenceDepthMeters / effectiveDepthMeters, ThinFilmExponent), 1f, MaxThinFilmFactor);

    /// <summary>Lift λ from 0 (tread on the road) to 1 (afloat).</summary>
    /// <param name="depthMeters">Water depth at the centre of the contact.</param>
    /// <param name="pressureKilopascals">Instantaneous tyre pressure.</param>
    /// <param name="speedMps">Ground speed of the contact.</param>
    /// <param name="evacuationMeters">Depth the tread grooves clear (0 for a slick), at full tread.</param>
    /// <param name="treadLeft01">Remaining tread, 1 minus the wear.</param>
    public static float Lift(float depthMeters, float pressureKilopascals, float speedMps, float evacuationMeters, float treadLeft01)
    {
        float effective = MathF.Max(0f, depthMeters - evacuationMeters * Math.Clamp(treadLeft01, 0f, 1f));
        if (!(effective > 0f) || !(pressureKilopascals > 0f) || !(speedMps > 0f)) return 0f;
        float onset = OnsetSpeed(effective, pressureKilopascals);
        float t = Math.Clamp((speedMps - OnsetLow * onset) / ((OnsetHigh - OnsetLow) * onset), 0f, 1f);
        return t * t * (3f - 2f * t) * (1f - MathF.Exp(-effective / FullLiftDepthMeters));
    }
}
