namespace RacingGame.Host.Presentation;


/// <summary>Data-driven dashboard LEDs of a vehicle package (<c>dashboardLights</c> in vehicle.json).</summary>
public sealed record DashboardLightsConfiguration
{
    /// <summary>Everything is off while this signal is false or unavailable.</summary>
    public string MasterSignal { get; set; } = "engineRunning";
    /// <summary>Emission multiplier of a lit LED.</summary>
    public float OnIntensity { get; set; } = 1.5f;
    /// <summary>Emission multiplier of an unlit LED (0 keeps the dark lens tint).</summary>
    public float OffIntensity { get; init; }
    public List<DashboardElementConfiguration> Elements { get; set; } = [];
}

public static class DashboardElementKind
{
    public const string SegmentBar = "segmentBar";
    public const string CenterBar = "centerBar";
    public const string Indicator = "indicator";
    public const string StartupTest = "startupTest";
}

/// <summary>One typed element. Only the fields of its <see cref="Type"/> are read; the others must be left out.</summary>
public sealed record DashboardElementConfiguration
{
    public string Type { get; set; } = "";
    /// <summary>Model node paths, relative to the model root, in fill order (segmentBar, indicator).</summary>
    public List<string>? Nodes { get; init; }

    // segmentBar / indicator
    public string? Signal { get; init; }
    /// <summary>segmentBar: thresholds in the unit of the signal, one per node. Added to the value of <see cref="RelativeTo"/> when set.</summary>
    public float[]? Thresholds { get; init; }
    public string? RelativeTo { get; init; }
    /// <summary>segmentBar: replaces <see cref="Thresholds"/> for a gear ("1".."n").</summary>
    public Dictionary<string, float[]>? GearThresholds { get; init; }
    /// <summary>segmentBar: a segment turns off this far below its threshold.</summary>
    public float Hysteresis { get; set; } = 75f;
    /// <summary>segmentBar: one color per node (#RRGGBB); the last one is repeated. Default green, amber, red.</summary>
    public List<string>? Colors { get; init; }
    /// <summary>segmentBar: lit nodes are filled in the listed order, or in the reverse order.</summary>
    public string FillOrder { get; set; } = "inOrder";
    /// <summary>segmentBar: the whole bar blinks while this boolean signal is true.</summary>
    public string? BlinkSignal { get; init; }
    /// <summary>segmentBar: the whole bar blinks once the value reaches the reference plus this offset.</summary>
    public float? BlinkOffset { get; init; }

    // indicator
    /// <summary>"true" (boolean signal, default), "above", "below" or "equal" (to <see cref="Threshold"/>).</summary>
    public string Compare { get; set; } = "true";
    public float Threshold { get; init; }
    /// <summary>"steady" or "blink".</summary>
    public string Mode { get; set; } = "steady";
    public float MinHoldSeconds { get; init; }
    /// <summary>Highest priority wins when several elements drive the same node.</summary>
    public int Priority { get; init; }
    public string? Color { get; init; }
    /// <summary>indicator: blinks at <see cref="FastFrequencyHz"/> while this boolean signal is true.</summary>
    public string? FastSignal { get; init; }
    public float FastFrequencyHz { get; set; } = 6f;

    // segmentBar / indicator blinking
    public float FrequencyHz { get; set; } = 8f;

    // centerBar: gain and loss sides, listed from the centre outwards.
    public List<string>? GainNodes { get; init; }
    public List<string>? LossNodes { get; init; }
    public string? GainColor { get; init; }
    public string? LossColor { get; init; }
    /// <summary>centerBar: magnitude (signal unit) of the last segment.</summary>
    public float Scale { get; set; } = 1f;
    /// <summary>centerBar: magnitude under which nothing is lit.</summary>
    public float Deadband { get; set; } = 0.02f;

    // startupTest
    public float DurationSeconds { get; set; } = 0.8f;
}

