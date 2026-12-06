namespace RacingGame.Physics.Configuration;

/// <summary>Tire node of each wheel for <c>visual.tireDeformation.tireMeshes</c>, relative to the imported wheel group.</summary>
public sealed class VehicleTireMeshes
{
    public string? FrontLeft { get; init; }
    public string? FrontRight { get; init; }
    public string? RearLeft { get; init; }
    public string? RearRight { get; init; }

    /// <summary>The four paths ordered front-left, front-right, rear-left, rear-right.</summary>
    public string? this[int wheel] => wheel switch
    {
        0 => FrontLeft, 1 => FrontRight, 2 => RearLeft, 3 => RearRight, _ => throw new ArgumentOutOfRangeException(nameof(wheel))
    };

    internal void Validate()
    {
        foreach ((string field, string? path) in new[]
                 { ("frontLeft", FrontLeft), ("frontRight", FrontRight), ("rearLeft", RearLeft), ("rearRight", RearRight) })
            if (!VehicleVisualConfiguration.IsRelativePath(path))
                throw new InvalidDataException($"visual.tireDeformation.tireMeshes.{field} must be a node path relative to the wheel group.");
    }
}
