namespace RacingGame.Host.Presentation;

/// <summary>Validation des voyants du tableau de bord (la donnée est dans le contrat, la règle reste dans l'hôte).</summary>
internal static class DashboardLightsValidation
{
    internal static void Validate(DashboardLightsConfiguration c)
    {
        if (!DashboardSignal.TryGetIndex(c.MasterSignal, out _))
            throw Fail("dashboardLights.masterSignal", $"unknown signal '{c.MasterSignal}'");
        if (!(c.OnIntensity >= 0f) || !(c.OffIntensity >= 0f) || !float.IsFinite(c.OnIntensity) || !float.IsFinite(c.OffIntensity))
            throw Fail("dashboardLights", "onIntensity and offIntensity must be finite and not negative");
        if (c.Elements is null)
            throw Fail("dashboardLights.elements", "must be a list");
        for (int i = 0; i < c.Elements.Count; i++)
        {
            DashboardElementConfiguration element = c.Elements[i]
                ?? throw Fail($"dashboardLights.elements[{i}]", "must not be null");
            Validate(element, $"dashboardLights.elements[{i}]");
        }
    }

    internal static InvalidDataException Fail(string where, string message) => new($"{where}: {message}.");


    internal static void Validate(DashboardElementConfiguration e, string where)
    {
        string label = $"{where} ('{e.Type}')";
        switch (e.Type)
        {
            case DashboardElementKind.SegmentBar: ValidateSegmentBar(e, label); break;
            case DashboardElementKind.CenterBar: ValidateCenterBar(e, label); break;
            case DashboardElementKind.Indicator: ValidateIndicator(e, label); break;
            case DashboardElementKind.StartupTest:
                if (!(e.DurationSeconds > 0f && e.DurationSeconds <= 10f))
                    throw Fail(label, "durationSeconds must be in ]0, 10]");
                break;
            default:
                throw Fail(where,
                    $"unknown element type '{e.Type}'. Known types: segmentBar, centerBar, indicator, startupTest");
        }
    }

    private static void ValidateSegmentBar(DashboardElementConfiguration e, string label)
    {
        RequireNodes(label, e.Nodes, nameof(e.Nodes));
        RequireSignal(label, e.Signal, "signal");
        if (e.RelativeTo is not null) RequireSignal(label, e.RelativeTo, "relativeTo");
        if (e.BlinkSignal is not null) RequireSignal(label, e.BlinkSignal, "blinkSignal");
        int count = e.Nodes!.Count;
        if (e.Thresholds is null || e.Thresholds.Length != count)
            throw Fail(label, $"thresholds needs one value per node ({count})");
        if (e.Thresholds.Any(value => !float.IsFinite(value)))
            throw Fail(label, "thresholds must be finite");
        if (e.GearThresholds is not null)
            foreach ((string gear, float[] values) in e.GearThresholds)
                if (!int.TryParse(gear, out int number) || number < 1 || values is null || values.Length != count ||
                    values.Any(value => !float.IsFinite(value)))
                    throw Fail(label,
                        $"gearThresholds['{gear}'] must be a forward gear number with {count} finite values");
        if (!(e.Hysteresis >= 0f) || !float.IsFinite(e.Hysteresis))
            throw Fail(label, "hysteresis must not be negative");
        if (e.FillOrder is not ("inOrder" or "reverse"))
            throw Fail(label, "fillOrder must be 'inOrder' or 'reverse'");
        if (e.BlinkOffset is { } offset && !float.IsFinite(offset))
            throw Fail(label, "blinkOffset must be finite");
        RequireFrequency(label, e.FrequencyHz, "frequencyHz");
        if (e.Colors is not null)
            foreach (string color in e.Colors) RequireColor(label, color, "colors");
    }

    private static void ValidateCenterBar(DashboardElementConfiguration e, string label)
    {
        RequireSignal(label, e.Signal, "signal");
        RequireNodes(label, e.GainNodes, "gainNodes");
        RequireNodes(label, e.LossNodes, "lossNodes");
        if (!(e.Scale > e.Deadband) || !(e.Deadband >= 0f) || !float.IsFinite(e.Scale))
            throw Fail(label, "scale must exceed deadband, and deadband must not be negative");
        if (e.GainColor is not null) RequireColor(label, e.GainColor, "gainColor");
        if (e.LossColor is not null) RequireColor(label, e.LossColor, "lossColor");
    }

    private static void ValidateIndicator(DashboardElementConfiguration e, string label)
    {
        RequireNodes(label, e.Nodes, nameof(e.Nodes));
        RequireSignal(label, e.Signal, "signal");
        if (e.FastSignal is not null) RequireSignal(label, e.FastSignal, "fastSignal");
        if (e.Compare is not ("true" or "above" or "below" or "equal"))
            throw Fail(label, "compare must be 'true', 'above', 'below' or 'equal'");
        if (e.Mode is not ("steady" or "blink"))
            throw Fail(label, "mode must be 'steady' or 'blink'");
        if (!(e.MinHoldSeconds >= 0f) || e.MinHoldSeconds > 10f)
            throw Fail(label, "minHoldSeconds must be in [0, 10]");
        if (!float.IsFinite(e.Threshold))
            throw Fail(label, "threshold must be finite");
        RequireFrequency(label, e.Mode == "blink" ? e.FrequencyHz : 1f, "frequencyHz");
        RequireFrequency(label, e.FastFrequencyHz, "fastFrequencyHz");
        if (e.Color is not null) RequireColor(label, e.Color, "color");
    }

    private static void RequireNodes(string label, List<string>? nodes, string field)
    {
        if (nodes is null || nodes.Count == 0 || nodes.Any(string.IsNullOrWhiteSpace))
            throw Fail(label, $"{char.ToLowerInvariant(field[0])}{field[1..]} needs at least one node path");
    }

    private static void RequireSignal(string label, string? id, string field)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw Fail(label, $"{field} is required");
        if (!DashboardSignal.TryGetIndex(id, out _))
            throw Fail(label,
                $"unknown signal '{id}' in {field}. Known signals: {string.Join(", ", DashboardSignal.All)}");
    }

    private static void RequireFrequency(string label, float hertz, string field)
    {
        if (!(hertz > 0f && hertz <= 30f))
            throw Fail(label, $"{field} must be in ]0, 30] Hz");
    }

    private static void RequireColor(string label, string color, string field)
    {
        if (!DashboardColor.TryParse(color, out _))
            throw Fail(label, $"{field} '{color}' is not a #RRGGBB or #RGB color");
    }
}
