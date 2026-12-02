using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>Opponent clustering of plan 35 (contrat-grappes.md). Skeleton: one cluster per opponent (serial behaviour).</summary>
internal static class OpponentClusters
{
    /// <summary>Returns the number of clusters; <c>clusterOf[i]</c> is the cluster of opponent i, numbered by smallest index.</summary>
    public static int Build(ReadOnlySpan<WheelFootprint> footprints, ReadOnlySpan<float> speedsMps,
        float reachMeters, float curvatureFactor, float dtSeconds, bool sharedTrack, Span<int> clusterOf)
    {
        for (int i = 0; i < footprints.Length; i++) clusterOf[i] = i;
        return footprints.Length;
    }
}
