namespace RacingGame.Physics.Configuration;

/// <summary>Night lamps of a vehicle: anchors are top-level nodes of <c>model.tscn</c> (Godot) and sockets (Unreal).</summary>
public sealed class VehicleLampsConfiguration
{
    public HeadlightsConfiguration? Headlights { get; init; }
    public TailLampsConfiguration? Tail { get; init; }
    public RainLampConfiguration? Rain { get; init; }
    public LampDashboardConfiguration? Dashboard { get; init; }
}

public sealed class HeadlightsConfiguration
{
    public List<string> Anchors { get; init; } = [];
    /// <summary>Intensity per headlight (cd).</summary>
    public double Candela { get; init; }
    public double InnerConeDeg { get; init; }
    public double OuterConeDeg { get; init; }
    public double PitchDownDeg { get; init; }
    public double ColorK { get; init; } = 5600;
    public List<string> Lens { get; init; } = [];
}

public sealed class TailLampsConfiguration
{
    public List<string> Anchors { get; init; } = [];
    public List<string> Lens { get; init; } = [];
    public double LuminanceNits { get; init; }
    public double BrakeLuminanceNits { get; init; }
    public List<double> Color { get; init; } = [];
}

public sealed class RainLampConfiguration
{
    public List<string> Anchors { get; init; } = [];
    public List<string> Lens { get; init; } = [];
    public double LuminanceNits { get; init; }
}

public sealed class LampDashboardConfiguration
{
    public double NightDim { get; init; }
}
