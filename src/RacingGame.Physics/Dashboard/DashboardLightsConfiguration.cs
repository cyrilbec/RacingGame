namespace RacingGame.Physics.Dashboard;

/// <summary>Data-driven dashboard LEDs of a vehicle package (<c>dashboardLights</c> in vehicle.json).</summary>
public sealed class DashboardLightsConfiguration
{
    /// <summary>Everything is off while this signal is false or unavailable.</summary>
    public string MasterSignal { get; init; } = DashboardSignal.EngineRunning;
    /// <summary>Emission multiplier of a lit LED.</summary>
    public float OnIntensity { get; init; } = 1.5f;
    /// <summary>Emission multiplier of an unlit LED (0 keeps the dark lens tint).</summary>
    public float OffIntensity { get; init; }
    public List<DashboardElementConfiguration> Elements { get; init; } = [];

    public void Validate()
    {
        if (!DashboardSignal.TryGetIndex(MasterSignal, out _))
            throw Fail("dashboardLights.masterSignal", $"unknown signal '{MasterSignal}'");
        if (!(OnIntensity >= 0f) || !(OffIntensity >= 0f) || !float.IsFinite(OnIntensity) || !float.IsFinite(OffIntensity))
            throw Fail("dashboardLights", "onIntensity and offIntensity must be finite and not negative");
        if (Elements is null)
            throw Fail("dashboardLights.elements", "must be a list");
        for (int i = 0; i < Elements.Count; i++)
        {
            DashboardElementConfiguration element = Elements[i]
                ?? throw Fail($"dashboardLights.elements[{i}]", "must not be null");
            element.Validate($"dashboardLights.elements[{i}]");
        }
    }

    internal static InvalidDataException Fail(string where, string message) => new($"{where}: {message}.");
}

public static class DashboardElementKind
{
    public const string SegmentBar = "segmentBar";
    public const string CenterBar = "centerBar";
    public const string Indicator = "indicator";
    public const string StartupTest = "startupTest";
}

/// <summary>One typed element. Only the fields of its <see cref="Type"/> are read; the others must be left out.</summary>
public sealed class DashboardElementConfiguration
{
    public string Type { get; init; } = "";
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
    public float Hysteresis { get; init; } = 75f;
    /// <summary>segmentBar: one color per node (#RRGGBB); the last one is repeated. Default green, amber, red.</summary>
    public List<string>? Colors { get; init; }
    /// <summary>segmentBar: lit nodes are filled in the listed order, or in the reverse order.</summary>
    public string FillOrder { get; init; } = "inOrder";
    /// <summary>segmentBar: the whole bar blinks while this boolean signal is true.</summary>
    public string? BlinkSignal { get; init; }
    /// <summary>segmentBar: the whole bar blinks once the value reaches the reference plus this offset.</summary>
    public float? BlinkOffset { get; init; }

    // indicator
    /// <summary>"true" (boolean signal, default), "above", "below" or "equal" (to <see cref="Threshold"/>).</summary>
    public string Compare { get; init; } = "true";
    public float Threshold { get; init; }
    /// <summary>"steady" or "blink".</summary>
    public string Mode { get; init; } = "steady";
    public float MinHoldSeconds { get; init; }
    /// <summary>Highest priority wins when several elements drive the same node.</summary>
    public int Priority { get; init; }
    public string? Color { get; init; }
    /// <summary>indicator: blinks at <see cref="FastFrequencyHz"/> while this boolean signal is true.</summary>
    public string? FastSignal { get; init; }
    public float FastFrequencyHz { get; init; } = 6f;

    // segmentBar / indicator blinking
    public float FrequencyHz { get; init; } = 8f;

    // centerBar: gain and loss sides, listed from the centre outwards.
    public List<string>? GainNodes { get; init; }
    public List<string>? LossNodes { get; init; }
    public string? GainColor { get; init; }
    public string? LossColor { get; init; }
    /// <summary>centerBar: magnitude (signal unit) of the last segment.</summary>
    public float Scale { get; init; } = 1f;
    /// <summary>centerBar: magnitude under which nothing is lit.</summary>
    public float Deadband { get; init; } = 0.02f;

    // startupTest
    public float DurationSeconds { get; init; } = 0.8f;

    internal void Validate(string where)
    {
        string label = $"{where} ('{Type}')";
        switch (Type)
        {
            case DashboardElementKind.SegmentBar: ValidateSegmentBar(label); break;
            case DashboardElementKind.CenterBar: ValidateCenterBar(label); break;
            case DashboardElementKind.Indicator: ValidateIndicator(label); break;
            case DashboardElementKind.StartupTest:
                if (!(DurationSeconds > 0f && DurationSeconds <= 10f))
                    throw DashboardLightsConfiguration.Fail(label, "durationSeconds must be in ]0, 10]");
                break;
            default:
                throw DashboardLightsConfiguration.Fail(where,
                    $"unknown element type '{Type}'. Known types: segmentBar, centerBar, indicator, startupTest");
        }
    }

    private void ValidateSegmentBar(string label)
    {
        RequireNodes(label, Nodes, nameof(Nodes));
        RequireSignal(label, Signal, "signal");
        if (RelativeTo is not null) RequireSignal(label, RelativeTo, "relativeTo");
        if (BlinkSignal is not null) RequireSignal(label, BlinkSignal, "blinkSignal");
        int count = Nodes!.Count;
        if (Thresholds is null || Thresholds.Length != count)
            throw DashboardLightsConfiguration.Fail(label, $"thresholds needs one value per node ({count})");
        if (Thresholds.Any(value => !float.IsFinite(value)))
            throw DashboardLightsConfiguration.Fail(label, "thresholds must be finite");
        if (GearThresholds is not null)
            foreach ((string gear, float[] values) in GearThresholds)
                if (!int.TryParse(gear, out int number) || number < 1 || values is null || values.Length != count ||
                    values.Any(value => !float.IsFinite(value)))
                    throw DashboardLightsConfiguration.Fail(label,
                        $"gearThresholds['{gear}'] must be a forward gear number with {count} finite values");
        if (!(Hysteresis >= 0f) || !float.IsFinite(Hysteresis))
            throw DashboardLightsConfiguration.Fail(label, "hysteresis must not be negative");
        if (FillOrder is not ("inOrder" or "reverse"))
            throw DashboardLightsConfiguration.Fail(label, "fillOrder must be 'inOrder' or 'reverse'");
        if (BlinkOffset is { } offset && !float.IsFinite(offset))
            throw DashboardLightsConfiguration.Fail(label, "blinkOffset must be finite");
        RequireFrequency(label, FrequencyHz, "frequencyHz");
        if (Colors is not null)
            foreach (string color in Colors) RequireColor(label, color, "colors");
    }

    private void ValidateCenterBar(string label)
    {
        RequireSignal(label, Signal, "signal");
        RequireNodes(label, GainNodes, "gainNodes");
        RequireNodes(label, LossNodes, "lossNodes");
        if (!(Scale > Deadband) || !(Deadband >= 0f) || !float.IsFinite(Scale))
            throw DashboardLightsConfiguration.Fail(label, "scale must exceed deadband, and deadband must not be negative");
        if (GainColor is not null) RequireColor(label, GainColor, "gainColor");
        if (LossColor is not null) RequireColor(label, LossColor, "lossColor");
    }

    private void ValidateIndicator(string label)
    {
        RequireNodes(label, Nodes, nameof(Nodes));
        RequireSignal(label, Signal, "signal");
        if (FastSignal is not null) RequireSignal(label, FastSignal, "fastSignal");
        if (Compare is not ("true" or "above" or "below" or "equal"))
            throw DashboardLightsConfiguration.Fail(label, "compare must be 'true', 'above', 'below' or 'equal'");
        if (Mode is not ("steady" or "blink"))
            throw DashboardLightsConfiguration.Fail(label, "mode must be 'steady' or 'blink'");
        if (!(MinHoldSeconds >= 0f) || MinHoldSeconds > 10f)
            throw DashboardLightsConfiguration.Fail(label, "minHoldSeconds must be in [0, 10]");
        if (!float.IsFinite(Threshold))
            throw DashboardLightsConfiguration.Fail(label, "threshold must be finite");
        RequireFrequency(label, Mode == "blink" ? FrequencyHz : 1f, "frequencyHz");
        RequireFrequency(label, FastFrequencyHz, "fastFrequencyHz");
        if (Color is not null) RequireColor(label, Color, "color");
    }

    private static void RequireNodes(string label, List<string>? nodes, string field)
    {
        if (nodes is null || nodes.Count == 0 || nodes.Any(string.IsNullOrWhiteSpace))
            throw DashboardLightsConfiguration.Fail(label, $"{char.ToLowerInvariant(field[0])}{field[1..]} needs at least one node path");
    }

    private static void RequireSignal(string label, string? id, string field)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw DashboardLightsConfiguration.Fail(label, $"{field} is required");
        if (!DashboardSignal.TryGetIndex(id, out _))
            throw DashboardLightsConfiguration.Fail(label,
                $"unknown signal '{id}' in {field}. Known signals: {string.Join(", ", DashboardSignal.All)}");
    }

    private static void RequireFrequency(string label, float hertz, string field)
    {
        if (!(hertz > 0f && hertz <= 30f))
            throw DashboardLightsConfiguration.Fail(label, $"{field} must be in ]0, 30] Hz");
    }

    private static void RequireColor(string label, string color, string field)
    {
        if (!DashboardColor.TryParse(color, out _))
            throw DashboardLightsConfiguration.Fail(label, $"{field} '{color}' is not a #RRGGBB or #RGB color");
    }
}

public readonly record struct DashboardColor(float R, float G, float B)
{
    public static DashboardColor White => new(1f, 1f, 1f);

    public static bool TryParse(string? text, out DashboardColor color)
    {
        color = White;
        if (text is null || text.Length is not (4 or 7) || text[0] != '#') return false;
        string hex = text.Length == 4 ? string.Concat(text[1], text[1], text[2], text[2], text[3], text[3]) : text[1..];
        if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out int value)) return false;
        color = new DashboardColor(((value >> 16) & 255) / 255f, ((value >> 8) & 255) / 255f, (value & 255) / 255f);
        return true;
    }
}
