namespace RacingGame.Physics.Weather;

/// <summary>State of the track under the car, as the HUD names it.</summary>
public enum TrackWaterLevel { Dry, Damp, Wet, Soaked }

/// <summary>Trend of the rain intensity over the next <see cref="TrendWindowSeconds"/> of weather time.</summary>
public enum RainTrend { Rising, Steady, Falling }

/// <summary>Pure rules behind the HUD weather line (intensity, trend, track state); no Godot dependency.</summary>
public static class RainHudStatus
{
    public const double TrendWindowSeconds = 120.0;
    /// <summary>Intensity change (0 to 100 scale) under which the trend reads as steady.</summary>
    public const float TrendDeadband = 3f;
    public const float DryWetness = 0.1f, DampWetness = 0.6f, WetDepthMeters = 0.001f;

    /// <summary>Dry: w &lt; 0.1; Damp: w &lt; 0.6; Wet: h &lt; 1 mm; Soaked beyond. w = Wetness(h, referenceMeters).</summary>
    public static TrackWaterLevel Classify(float depthMeters, float wetnessReferenceMeters)
    {
        float h = float.IsFinite(depthMeters) ? Math.Max(0f, depthMeters) : 0f;
        float w = RacingGame.Physics.Track.TrackWaterState.Wetness(h, wetnessReferenceMeters);
        return w < DryWetness ? TrackWaterLevel.Dry : w < DampWetness ? TrackWaterLevel.Damp
            : h < WetDepthMeters ? TrackWaterLevel.Wet : TrackWaterLevel.Soaked;
    }

    public static string Label(TrackWaterLevel level) => level switch
    {
        TrackWaterLevel.Dry => "Sec", TrackWaterLevel.Damp => "Humide", TrackWaterLevel.Wet => "Mouillé", _ => "Détrempé"
    };

    /// <summary>Compares the intensity now and 2 minutes of weather time later (the simulated time is scaled by the timeline).</summary>
    public static RainTrend Trend(WeatherTimeline timeline, double simulatedSeconds)
    {
        double ahead = timeline.TimeScale > 0 ? TrendWindowSeconds / timeline.TimeScale : TrendWindowSeconds;
        float delta = timeline.Evaluate(simulatedSeconds + ahead).Intensity - timeline.Evaluate(simulatedSeconds).Intensity;
        return delta > TrendDeadband ? RainTrend.Rising : delta < -TrendDeadband ? RainTrend.Falling : RainTrend.Steady;
    }

    public static string Arrow(RainTrend trend) => trend switch { RainTrend.Rising => "↗", RainTrend.Falling => "↘", _ => "→" };

    /// <summary>Depth in metres stored in an <c>R8</c> cell: 255 · √(h / 5 mm).</summary>
    public static float DepthFromR8(byte value) { float r = value / 255f; return 0.005f * r * r; }
}
