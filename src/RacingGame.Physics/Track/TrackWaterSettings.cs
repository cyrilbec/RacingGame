namespace RacingGame.Physics.Track;

public enum InitialTrackWater : byte { Dry, Damp, Wet, Soaked, FromWeather }

/// <summary>Constants of the water on the track (initial values, to be calibrated).</summary>
public sealed record TrackWaterSettings
{
    /// <summary>Depth at which the surface counts as 63 % wet (H0 of <see cref="TrackWaterState.Wetness"/>).</summary>
    public float WetnessReferenceMeters { get; init; } = 0.00028f;
    /// <summary>Manning roughness of the asphalt.</summary>
    public float ManningN { get; init; } = 0.015f;
    /// <summary>Depth held by the macrotexture of the surface: below it the water does not run off, it only evaporates.</summary>
    public float TextureRetentionMeters { get; init; } = 0.00013f;
    /// <summary>Lower bound of the slope driving the runoff (flooded flats spill over their rim).</summary>
    public float MinHydraulicSlope { get; init; } = 0.003f;
    public float EvaporationMmPerHourAt20C { get; init; } = 0.6f;
    /// <summary>Rain rate at which evaporation stops (saturated air): linear fade from the dry value.</summary>
    public float EvaporationRainSuppressionMmPerHour { get; init; } = 1f;
    /// <summary>Share of the water under the tyre removed per cell crossed at 30 m/s and more (proportional below).</summary>
    public float WheelClearFraction { get; init; } = 0.6f;
    /// <summary>Share of the removed water carried onto the neighbouring cells beside the tyre.</summary>
    public float WheelLateralShare { get; init; } = 0.3f;
    /// <summary>Maximum depth held beyond the band.</summary>
    public float OffRoadHoldMeters { get; init; } = 0.002f;
    /// <summary>Period in which the whole grid is updated, slice by slice.</summary>
    public float SliceSeconds { get; init; } = 0.25f;
    public float PublishIntervalSeconds { get; init; } = 0.25f;
    /// <summary>Water soaking into the ground beyond the band.</summary>
    public float OffRoadInfiltrationMmPerHour { get; init; } = 3f;

    public void Validate()
    {
        static bool Ok(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
        if (!Ok(WetnessReferenceMeters, 1e-6f, .01f)) throw new ArgumentOutOfRangeException(nameof(WetnessReferenceMeters));
        if (!Ok(ManningN, .005f, .2f)) throw new ArgumentOutOfRangeException(nameof(ManningN));
        if (!Ok(TextureRetentionMeters, 0f, .002f)) throw new ArgumentOutOfRangeException(nameof(TextureRetentionMeters));
        if (!Ok(MinHydraulicSlope, 1e-5f, .1f)) throw new ArgumentOutOfRangeException(nameof(MinHydraulicSlope));
        if (!Ok(EvaporationMmPerHourAt20C, 0f, 20f)) throw new ArgumentOutOfRangeException(nameof(EvaporationMmPerHourAt20C));
        if (!Ok(EvaporationRainSuppressionMmPerHour, .01f, 100f)) throw new ArgumentOutOfRangeException(nameof(EvaporationRainSuppressionMmPerHour));
        if (!Ok(WheelClearFraction, 0f, 1f)) throw new ArgumentOutOfRangeException(nameof(WheelClearFraction));
        if (!Ok(WheelLateralShare, 0f, 1f)) throw new ArgumentOutOfRangeException(nameof(WheelLateralShare));
        if (!Ok(OffRoadHoldMeters, 0f, .05f)) throw new ArgumentOutOfRangeException(nameof(OffRoadHoldMeters));
        if (!Ok(SliceSeconds, .01f, 10f)) throw new ArgumentOutOfRangeException(nameof(SliceSeconds));
        if (!Ok(PublishIntervalSeconds, .01f, 10f)) throw new ArgumentOutOfRangeException(nameof(PublishIntervalSeconds));
        if (!Ok(OffRoadInfiltrationMmPerHour, 0f, 100f)) throw new ArgumentOutOfRangeException(nameof(OffRoadInfiltrationMmPerHour));
    }
}
