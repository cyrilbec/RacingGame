namespace RacingGame.Physics.Components.Systems;

/// <summary>
/// Dynamic aquaplaning of one tyre (Horne): the speed at which the water wedge lifts the tread falls with the
/// pressure and rises as the film gets thinner. Initial constants, to be calibrated.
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

    /// <summary>Water left under the tread once the grooves have cleared theirs: <c>h_eff = max(0, h − k_d φ_v d_t)</c>
    /// (<paramref name="drainage"/> k_d dimensionless, <paramref name="grooveRatio"/> φ_v the cut rate 0..1,
    /// <paramref name="treadDepthMeters"/> d_t the remaining tread depth; a slick has d_t = 0). Zero water gives zero.</summary>
    public static float EffectiveDepth(float depthMeters, float drainage, float grooveRatio, float treadDepthMeters) =>
        MathF.Max(0f, depthMeters - drainage * Math.Clamp(grooveRatio, 0f, 1f) * MathF.Max(0f, treadDepthMeters));

    /// <summary>Horne onset speed before the thin-film modulation: <c>1,76 √p</c>, p in kPa.</summary>
    public static float HorneSpeed(float pressureKilopascals) => HorneCoefficient * MathF.Sqrt(pressureKilopascals);

    /// <summary>Grip factor at lift λ: <c>1 − 0,85 λ</c>.</summary>
    public static float GripFactor(float lift) => 1f - GripLoss * lift;

    /// <summary>Pneumatic trail factor at lift λ: <c>1 − 0,8 λ</c>.</summary>
    public static float TrailFactor(float lift) => 1f - TrailLoss * lift;

    /// <summary>Lift λ from 0 (tread on the road) to 1 (afloat).</summary>
    /// <param name="depthMeters">Water depth at the centre of the contact.</param>
    /// <param name="pressureKilopascals">Instantaneous tyre pressure.</param>
    /// <param name="speedMps">Ground speed of the contact.</param>
    /// <param name="evacuationMeters">Depth the tread grooves clear (0 for a slick), at full tread.</param>
    /// <param name="treadLeft01">Remaining tread, 1 minus the wear.</param>
    public static float Lift(float depthMeters, float pressureKilopascals, float speedMps, float evacuationMeters, float treadLeft01)
    {
        float effective = EffectiveDepth(depthMeters, 1f, 1f, evacuationMeters * Math.Clamp(treadLeft01, 0f, 1f));
        if (!(effective > 0f) || !(pressureKilopascals > 0f) || !(speedMps > 0f)) return 0f;
        float onset = OnsetSpeed(effective, pressureKilopascals);
        float t = Math.Clamp((speedMps - OnsetLow * onset) / ((OnsetHigh - OnsetLow) * onset), 0f, 1f);
        return t * t * (3f - 2f * t) * (1f - MathF.Exp(-effective / FullLiftDepthMeters));
    }
}
