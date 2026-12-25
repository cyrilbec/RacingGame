using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Race;

public sealed partial class CarWorld
{
    private int _opponentWorkers;
    private long _parallelOpponentSteps, _serialOpponentSteps;

    // Clusters. Buffers allocated by the first AddOpponent; R and K derived once by the Configure* calls.
    private WheelFootprint[] _footprints = [];
    private float[] _opponentSpeeds = [];
    // _clusterEnd[c] = end, in _opponentOrder, of cluster c; cluster c starts where cluster c - 1 ends.
    private int[] _clusterOf = [], _opponentOrder = [], _clusterEnd = [];
    private int _clusterCount;
    private WheelVolumeJournal[] _opponentJournals = [];
    private float _clusterReachMeters, _clusterCurvatureFactor = 1f;
    // Footprints are read after each step for the next one: unusable after a Reset or a LoadState (the cars have moved).
    private bool _footprintsStale = true;

    /// <summary>0 keeps the serial path. Call before the first <see cref="Reset"/> (which creates the threads), never during a batch.</summary>
    public void ConfigureWorkers(int workers) { _opponentWorkers = Math.Max(0, workers); _footprintsStale = true; }

    /// <summary>Default composition: half the logical processors minus two (the simulation, the force feedback and the main thread), at most 6; none below 4 opponents.</summary>
    public static int DefaultWorkers(int cars) =>
        cars < 4 ? 0 : Math.Clamp(Environment.ProcessorCount / 2 - 2, 0, 6);

    /// <summary>Opponent steps done in parallel since construction.</summary>
    public long ParallelOpponentSteps => _parallelOpponentSteps;

    /// <summary>Opponent steps done serially since construction.</summary>
    public long SerialOpponentSteps => _serialOpponentSteps;

    private void AllocateBuffers()
    {
        _footprints = new WheelFootprint[MaxCars];
        _opponentSpeeds = new float[MaxCars];
        _clusterOf = new int[MaxCars];
        _opponentOrder = new int[MaxCars];
        _clusterEnd = new int[MaxCars + 1];
        _faultFields = new string?[MaxCars];
        _faultExceptions = new Exception?[MaxCars];
        _opponentJournals = new WheelVolumeJournal[MaxCars];
        for (int i = 0; i < MaxCars; i++) _opponentJournals[i] = new WheelVolumeJournal();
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
    private bool BuildOpponentOrder(in DriverStep step)
    {
        int count = _opponentCount;
        bool grids = _trackRubber is not null || _trackWater is not null;
        bool clustered = _opponentWorkers > 0 && (!grids || !_footprintsStale) && _trackRubber?.DepositObserved is null;
        for (int i = 0; clustered && i < count; i++) clustered = !ReadsSharedTrackAt(i, in step);
        int clusters = 1;
        if (clustered && grids)
        {
            for (int i = 0; i < count; i++) _opponentSpeeds[i] = _opponentResults[i].State.LinearVelocityMps.Length();
            clusters = OpponentClusters.Build(_footprints.AsSpan(0, count), _opponentSpeeds.AsSpan(0, count), _clusterReachMeters,
                _clusterCurvatureFactor, rate.StepDeltaSeconds, sharedTrack: true, _clusterOf.AsSpan(0, count));
        }
        else if (clustered)
        {
            // No shared rubber or water: nothing couples the cars, one cluster each.
            clusters = count;
            for (int i = 0; i < count; i++) _clusterOf[i] = i;
        }
        _clusterCount = clusters;
        if (!clustered || clusters <= 1)
        {
            for (int i = 0; i < count; i++) _opponentOrder[i] = i;
            return true;
        }
        // Stable counting sort on the cluster number: clusters by smallest index, indices increasing inside a cluster.
        Span<int> end = _clusterEnd.AsSpan(0, clusters + 1);
        end.Clear();
        for (int i = 0; i < count; i++) end[_clusterOf[i] + 1]++;
        for (int c = 0; c < clusters; c++) end[c + 1] += end[c];
        // Here end[c] is the start of cluster c; filling advances it to the end of cluster c.
        for (int i = 0; i < count; i++) _opponentOrder[end[_clusterOf[i]]++] = i;
        return false;
    }

    /// <summary>Whether the command asked to opponent <paramref name="i"/> at this tick may read the shared track: none is asked when it does not advance.</summary>
    private bool ReadsSharedTrackAt(int i, in DriverStep step)
    {
        if (_scheduler is not { } scheduler || !scheduler.IsScheduled(i)) return _opponentSources[i].ReadsSharedTrackStateAt(in step);
        if (!scheduler.WillAdvance(i, out int ticks)) return false;
        DriverStep carStep = step with { DeltaSeconds = ticks * rate.StepDeltaSeconds };
        return _opponentSources[i].ReadsSharedTrackStateAt(in carStep);
    }

    /// <summary>Reads the footprint of opponent <paramref name="i"/> after its step; a solver without it forces the serial order.</summary>
    private void ReadOpponentFootprint(int i)
    {
        if (_opponentStepSources[i] is { } source) source.ReadFootprint(out _footprints[i]);
        else _footprints[i] = new WheelFootprint { OffGrid = true };
    }
}
