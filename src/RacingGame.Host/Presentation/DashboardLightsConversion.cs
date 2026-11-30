using PhysicsDashboard = RacingGame.Physics.Dashboard;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Jumelle de <see cref="DashboardLightsConfiguration"/> à partir de la configuration lue du manifeste (<c>dashboardLights</c>) :
/// le client reçoit le jumeau de l'hôte, jamais le type de <c>Physics</c>.
/// </summary>
internal static class DashboardLightsConversion
{
    public static DashboardLightsConfiguration? From(PhysicsDashboard.DashboardLightsConfiguration? source)
    {
        if (source is null) return null;
        return new DashboardLightsConfiguration
        {
            MasterSignal = source.MasterSignal,
            OnIntensity = source.OnIntensity,
            OffIntensity = source.OffIntensity,
            Elements = [.. source.Elements.Select(From)]
        };
    }

    private static DashboardElementConfiguration From(PhysicsDashboard.DashboardElementConfiguration e) => new()
    {
        Type = e.Type,
        Nodes = e.Nodes is null ? null : [.. e.Nodes],
        Signal = e.Signal,
        Thresholds = e.Thresholds is null ? null : [.. e.Thresholds],
        RelativeTo = e.RelativeTo,
        GearThresholds = e.GearThresholds is null ? null : e.GearThresholds.ToDictionary(pair => pair.Key, pair => (float[])pair.Value.Clone()),
        Hysteresis = e.Hysteresis,
        Colors = e.Colors is null ? null : [.. e.Colors],
        FillOrder = e.FillOrder,
        BlinkSignal = e.BlinkSignal,
        BlinkOffset = e.BlinkOffset,
        Compare = e.Compare,
        Threshold = e.Threshold,
        Mode = e.Mode,
        MinHoldSeconds = e.MinHoldSeconds,
        Priority = e.Priority,
        Color = e.Color,
        FastSignal = e.FastSignal,
        FastFrequencyHz = e.FastFrequencyHz,
        FrequencyHz = e.FrequencyHz,
        GainNodes = e.GainNodes is null ? null : [.. e.GainNodes],
        LossNodes = e.LossNodes is null ? null : [.. e.LossNodes],
        GainColor = e.GainColor,
        LossColor = e.LossColor,
        Scale = e.Scale,
        Deadband = e.Deadband,
        DurationSeconds = e.DurationSeconds
    };
}
