namespace RacingGame.Physics.Contracts;

/// <summary>Torque-distribution law of an axle differential (manifest key <c>differentials.&lt;axle&gt;.kind</c>).</summary>
public enum DifferentialKind : byte
{
    /// <summary>Clutch-pack or ramp limited slip (default).</summary>
    Clutch = 0,
    /// <summary>Locked axle: both wheels forced to the same speed.</summary>
    Spool = 1
}
