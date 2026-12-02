using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>
/// Opponent clustering of plan 35 (contrat-grappes.md). Two opponents share a cluster when a pair of their wheel contacts is closer
/// than <c>D = 2R·K + 2(|vi| + |vj|)·dt + 1 m</c>, transitively; the clusters then share no grid cell, so their steps do not interact.
/// </summary>
internal static class OpponentClusters
{
    /// <summary>
    /// Returns the number of clusters; <c>clusterOf[i]</c> is the cluster of opponent i, numbered by smallest index.
    /// Allocation-free: the union-find lives in <paramref name="clusterOf"/> itself (the root of a set is its smallest index).
    /// </summary>
    public static int Build(ReadOnlySpan<WheelFootprint> footprints, ReadOnlySpan<float> speedsMps,
        float reachMeters, float curvatureFactor, float dtSeconds, bool sharedTrack, Span<int> clusterOf)
    {
        int count = footprints.Length;
        if (count == 0) return 0;
        if (!sharedTrack)
        {
            for (int i = 0; i < count; i++) clusterOf[i] = i;
            return count;
        }
        // A wheel beyond the grids (or in the air) leaves its access unbounded: one cluster, that is a serial step.
        for (int i = 0; i < count; i++)
        {
            if (!footprints[i].OffGrid) continue;
            clusterOf.Slice(0, count).Clear();
            return 1;
        }

        for (int i = 0; i < count; i++) clusterOf[i] = i;
        float baseDistance = 2f * reachMeters * curvatureFactor + 1f;
        for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count; j++)
            {
                int a = Find(clusterOf, i), b = Find(clusterOf, j);
                if (a == b) continue;
                float distance = baseDistance + 2f * (MathF.Abs(speedsMps[i]) + MathF.Abs(speedsMps[j])) * dtSeconds;
                if (!WithinDistance(in footprints[i], in footprints[j], distance)) continue;
                if (a < b) clusterOf[b] = a; else clusterOf[a] = b;
            }

        // Pass 1: every entry points at its root, the smallest index of its set (a root is visited before its members).
        for (int i = 0; i < count; i++) clusterOf[i] = Find(clusterOf, i);
        // Pass 2: a root opens the next cluster number, a member copies the number of its root (already converted: root < member).
        int clusters = 0;
        for (int i = 0; i < count; i++)
        {
            int root = clusterOf[i];
            clusterOf[i] = root == i ? clusters++ : clusterOf[root];
        }
        return clusters;
    }

    private static int Find(Span<int> parent, int i)
    {
        while (parent[i] != i)
        {
            parent[i] = parent[parent[i]];
            i = parent[i];
        }
        return i;
    }

    private static bool WithinDistance(in WheelFootprint a, in WheelFootprint b, float distance)
    {
        float limit = distance * distance;
        for (int wa = 0; wa < 4; wa++)
        {
            Vector2 p = Wheel(in a, wa);
            for (int wb = 0; wb < 4; wb++)
                if (Vector2.DistanceSquared(p, Wheel(in b, wb)) <= limit) return true;
        }
        return false;
    }

    private static Vector2 Wheel(in WheelFootprint footprint, int index) => index switch
    {
        0 => footprint.FrontLeft,
        1 => footprint.FrontRight,
        2 => footprint.RearLeft,
        _ => footprint.RearRight
    };
}
