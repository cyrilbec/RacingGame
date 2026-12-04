using System.Numerics;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Per-frame average of the hood camera support: (pitch, roll, heave) = (Sum - previous Sum) / (Steps - previous Steps).
/// Skeleton: <see cref="Sample"/> returns zero for now.
/// </summary>
public sealed class HoodMountSampler
{
    /// <summary>Average over the physics steps since the previous call; instantaneous on the first call, a new attempt or non-increasing steps; zero when <paramref name="p"/> is null.</summary>
    public Vector3 Sample(in HoodMountPresentation? p, long attempt) => Vector3.Zero;
}
