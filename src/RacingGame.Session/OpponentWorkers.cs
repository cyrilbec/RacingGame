using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>Opponent workers of plan 35 (contrat-travailleurs.md, contrat-grappes.md): clusters, execution order and water journal. Still one thread.</summary>
public sealed partial class PhysicsSession
{
    private int _opponentWorkers;
    private long _parallelOpponentSteps, _serialOpponentSteps;

    // Clusters (contrat-grappes.md). Buffers allocated by the first AddOpponent; R and K derived once by the Configure* calls.
    private WheelFootprint[] _footprints = [];
    private float[] _opponentSpeeds = [];
    private int[] _clusterOf = [], _opponentOrder = [], _clusterStart = [];
    private WheelVolumeJournal[] _opponentJournals = [];
    private float _clusterReachMeters, _clusterCurvatureFactor = 1f;
    // Footprints are read after each step for the next one: unusable after a Reset or a LoadState (the cars have moved).
    private bool _footprintsStale = true;

    /// <summary>0 keeps the serial path. Call before the first <see cref="Reset"/>, never during a batch.</summary>
    public void ConfigureOpponentWorkers(int workers) => _opponentWorkers = Math.Max(0, workers);

    /// <summary>Opponent steps done in parallel since construction.</summary>
    public long ParallelOpponentSteps => _parallelOpponentSteps;

    /// <summary>Opponent steps done serially since construction.</summary>
    public long SerialOpponentSteps => _serialOpponentSteps;

    private void AllocateOpponentBuffers()
    {
        _footprints = new WheelFootprint[MaxOpponents];
        _opponentSpeeds = new float[MaxOpponents];
        _clusterOf = new int[MaxOpponents];
        _opponentOrder = new int[MaxOpponents];
        _clusterStart = new int[MaxOpponents + 1];
        _opponentJournals = new WheelVolumeJournal[MaxOpponents];
        for (int i = 0; i < MaxOpponents; i++) _opponentJournals[i] = new WheelVolumeJournal();
    }

    /// <summary>
    /// R = max of the access reaches of the rubber and water grids, K = 1 + (half width + R)·κmax with κmax the largest route curvature
    /// (the road coordinates stretch in a bend): computed once, at configuration.
    /// </summary>
    private void RefreshClusterGeometry()
    {
        float reach = 0f, half = 0f;
        RoadAlignment? road = null;
        if (_trackRubber is { } rubber) { reach = rubber.AccessReachMeters; half = rubber.Grid.HalfWidthMeters; road = rubber.Road; }
        if (_trackWater is { } water)
        {
            reach = MathF.Max(reach, water.AccessReachMeters);
            half = MathF.Max(half, water.Layout.HalfWidthMeters);
            road ??= water.Road;
        }
        float maxCurvature = 0f;
        if (road is not null)
            for (int i = 0; i < road.Frames.Count; i++) maxCurvature = MathF.Max(maxCurvature, MathF.Abs(road.Frames[i].Curvature));
        _clusterReachMeters = reach;
        _clusterCurvatureFactor = 1f + (half + reach) * maxCurvature;
    }

    /// <summary>
    /// Fills <see cref="_opponentOrder"/>: opponents by index when no cluster applies (no worker, a shared track the sources read or
    /// calibrate on, or stale footprints), else cluster by cluster and by index inside a cluster. Equal to the index order for the
    /// state of the grids because two clusters share no cell. Returns true for the index order.
    /// </summary>
    private bool BuildOpponentOrder()
    {
        int count = _opponentCount;
        bool clustered = _opponentWorkers > 0 && !_footprintsStale && (_trackRubber is not null || _trackWater is not null)
            && _trackRubber?.DepositObserved is null;
        for (int i = 0; clustered && i < count; i++) clustered = !_opponentSources[i].ReadsSharedTrackState;
        int clusters = 1;
        if (clustered)
        {
            for (int i = 0; i < count; i++) _opponentSpeeds[i] = _opponentResults[i].State.LinearVelocityMps.Length();
            clusters = OpponentClusters.Build(_footprints.AsSpan(0, count), _opponentSpeeds.AsSpan(0, count), _clusterReachMeters,
                _clusterCurvatureFactor, Rate.StepDeltaSeconds, sharedTrack: true, _clusterOf.AsSpan(0, count));
        }
        if (!clustered || clusters <= 1)
        {
            for (int i = 0; i < count; i++) _opponentOrder[i] = i;
            return true;
        }
        // Stable counting sort on the cluster number: clusters by smallest index, indices increasing inside a cluster.
        Span<int> start = _clusterStart.AsSpan(0, clusters + 1);
        start.Clear();
        for (int i = 0; i < count; i++) start[_clusterOf[i] + 1]++;
        for (int c = 0; c < clusters; c++) start[c + 1] += start[c];
        for (int i = 0; i < count; i++) _opponentOrder[start[_clusterOf[i]]++] = i;
        return false;
    }

    /// <summary>Reads the footprint of opponent <paramref name="i"/> after its step; a solver without it forces the serial order.</summary>
    private void ReadOpponentFootprint(int i)
    {
        if (_opponentStepSources[i] is { } source) source.ReadFootprint(out _footprints[i]);
        else _footprints[i] = new WheelFootprint { OffGrid = true };
    }
}
