using System.Numerics;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public readonly record struct StageSample(Vector3 PositionMeters, double SimulationTimeSeconds);

public readonly record struct StageStatus(
    bool IsRunning, bool IsFinished, int CheckpointsPassed, int CheckpointCount,
    double ElapsedSeconds, double? BestSeconds, float Progress)
{
    /// <summary>Elapsed time minus the best run's time at the same progress; null while timing or without a reference.</summary>
    public double? DeltaSeconds { get; init; }
}

/// <summary>Evaluates ordered stage crossings on consecutive states from one simulation attempt.</summary>
public sealed class StageTiming(StageCourse course) : RacingGame.Physics.Contracts.ISimulationStateStore
{
    private StageSample _previous;
    private int _checkpointsPassed;
    private double? _startTime;
    private double? _finishTime;
    private double? _bestTime;
    private const int ReferenceBins = 1000;
    // Elapsed time of the best run at every thousandth of the progress; kept in memory for the session, like BestSeconds.
    private float[]? _reference;
    // Stockage du meilleur tour de référence, alloué avec le chronomètre : aucune allocation à l'arrivée du joueur.
    private readonly float[] _referenceStore = new float[ReferenceBins + 1];
    private readonly float[] _recording = new float[ReferenceBins + 1];
    private int _recordedBin;
    private bool _commitReference;

    // Snapshot. Saved: every field above; `course` is configuration. The reference is written as a
    // flag plus its fixed-length array (zeros when absent) so that the size does not depend on the content.
    private static readonly float[] NoReference = new float[ReferenceBins + 1];

    public int StateSizeBytes { get { StateWriter measure = StateWriter.Measuring(); Save(ref measure); return measure.Position; } }

    public void SaveState(Span<byte> destination)
    {
        if (destination.Length < StateSizeBytes) throw new ArgumentException("The destination is smaller than StateSizeBytes.", nameof(destination));
        StateWriter writer = new(destination);
        Save(ref writer);
    }

    public void LoadState(ReadOnlySpan<byte> source)
    {
        if (source.Length < StateSizeBytes) throw new ArgumentException("The source is smaller than StateSizeBytes.", nameof(source));
        StateReader reader = new(source);
        Load(ref reader);
    }

    internal void Save(ref StateWriter w)
    {
        w.WriteStruct(_previous); w.Write(_checkpointsPassed);
        w.WriteNullable(_startTime); w.WriteNullable(_finishTime); w.WriteNullable(_bestTime);
        w.Write(_reference is not null); w.WriteArray(_reference ?? NoReference);
        w.WriteArray(_recording); w.Write(_recordedBin); w.Write(_commitReference);
    }

    internal void Load(ref StateReader r)
    {
        _previous = r.ReadStruct<StageSample>(); _checkpointsPassed = r.ReadInt32();
        _startTime = r.ReadNullable<double>(); _finishTime = r.ReadNullable<double>(); _bestTime = r.ReadNullable<double>();
        // The reference array is the store allocated with the timing; a load copies into it.
        if (r.ReadBoolean()) { r.ReadArray(_referenceStore); _reference = _referenceStore; }
        else { r.SkipSingles(ReferenceBins + 1); _reference = null; }
        r.ReadArray(_recording); _recordedBin = r.ReadInt32(); _commitReference = r.ReadBoolean();
    }

    public StageStatus Reset(in StageSample spawn)
    {
        _previous = spawn;
        _checkpointsPassed = 0;
        _startTime = _finishTime = null;
        _recordedBin = 0;
        _commitReference = false;
        return ReadStatus(in spawn);
    }

    public StageStatus Advance(in StageSample current)
    {
        double earliest = _previous.SimulationTimeSeconds;
        if (_startTime is null && TryCross(in _previous, in current, course.StartStation, out double startTime))
        {
            _startTime = startTime;
            earliest = startTime;
        }

        if (_startTime is double startedAt && _finishTime is null)
        {
            ReadOnlySpan<float> checkpoints = course.CheckpointStations;
            while (_checkpointsPassed < checkpoints.Length &&
                   TryCross(in _previous, in current, checkpoints[_checkpointsPassed], out double checkpointTime) && checkpointTime >= earliest)
            {
                _checkpointsPassed++;
                earliest = checkpointTime;
            }

            if (_checkpointsPassed == checkpoints.Length &&
                TryCross(in _previous, in current, course.FinishStation, out double finishTime) && finishTime >= earliest)
            {
                _finishTime = finishTime;
                double elapsed = finishTime - startedAt;
                _commitReference = _bestTime is not double previousBest || elapsed < previousBest;
                _bestTime = _bestTime is double best ? Math.Min(best, elapsed) : elapsed;
            }
        }

        _previous = current;
        return TrackDelta(ReadStatus(in current));
    }

    private StageStatus TrackDelta(StageStatus status)
    {
        if (status.IsFinished)
        {
            if (_commitReference)
            {
                Record(1f, (float)status.ElapsedSeconds);
                _recording.CopyTo(_referenceStore, 0);
                _reference = _referenceStore;
                _commitReference = false;
            }
            return status;
        }
        if (!status.IsRunning) return status;

        Record(status.Progress, (float)status.ElapsedSeconds);
        if (_reference is null) return status;
        float position = Math.Clamp(status.Progress, 0f, 1f) * ReferenceBins;
        int bin = Math.Min((int)position, ReferenceBins - 1);
        float referenceTime = float.Lerp(_reference[bin], _reference[bin + 1], position - bin);
        return status with { DeltaSeconds = status.ElapsedSeconds - referenceTime };
    }

    private void Record(float progress, float elapsed)
    {
        int bin = Math.Clamp((int)(progress * ReferenceBins), 0, ReferenceBins);
        if (bin <= _recordedBin && _recordedBin != 0) return;
        float from = _recording[_recordedBin];
        for (int i = _recordedBin + 1; i <= bin; i++)
            _recording[i] = float.Lerp(from, elapsed, (float)(i - _recordedBin) / (bin - _recordedBin));
        _recordedBin = bin;
    }

    private bool TryCross(in StageSample previous, in StageSample current, float gateStation, out double timeSeconds)
    {
        timeSeconds = 0;
        Vector3 from = previous.PositionMeters;
        Vector3 to = current.PositionMeters;
        RoadFrame gate = course.Road.At(gateStation);
        Vector2 fromGate = new(from.X - gate.Center.X, from.Y - gate.Center.Y);
        Vector2 toGate = new(to.X - gate.Center.X, to.Y - gate.Center.Y);
        double before = Vector2.Dot(fromGate, gate.Forward);
        double after = Vector2.Dot(toGate, gate.Forward);
        if (!(before < 0 && after >= 0)) return false;

        double fraction = -before / (after - before);
        Vector2 crossing = Vector2.Lerp(fromGate, toGate, (float)fraction);
        if (MathF.Abs(Vector2.Dot(crossing, gate.Left)) > course.GateHalfWidth) return false;
        if (MathF.Abs(float.Lerp(from.Z, to.Z, (float)fraction) - gate.Center.Z) > course.GateHalfHeight) return false;

        timeSeconds = previous.SimulationTimeSeconds +
            fraction * (current.SimulationTimeSeconds - previous.SimulationTimeSeconds);
        return true;
    }

    // Projection of the last position read: the car does not move between two steps of the solver that runs slower than the session (opponent cadence), and the projection is a
    // pure function of the point, so the same bits give the same station. A cache only: it is neither saved nor loaded.
    private int _projectedX, _projectedY;
    private float _projectedStation;
    private bool _hasProjection;

    private float StationAt(float x, float y)
    {
        int bitsX = BitConverter.SingleToInt32Bits(x), bitsY = BitConverter.SingleToInt32Bits(y);
        if (_hasProjection && bitsX == _projectedX && bitsY == _projectedY) return _projectedStation;
        float station = course.Road.Project(new(x, y)).Station;
        (_projectedX, _projectedY, _projectedStation, _hasProjection) = (bitsX, bitsY, station, true);
        return station;
    }

    private StageStatus ReadStatus(in StageSample sample)
    {
        ReadOnlySpan<float> checkpoints = course.CheckpointStations;
        bool isFinished = _finishTime.HasValue;
        double elapsed = _startTime is double start ? (_finishTime ?? sample.SimulationTimeSeconds) - start : 0;
        float previousGate = _checkpointsPassed == 0 ? course.StartStation : checkpoints[_checkpointsPassed - 1];
        float nextGate = _checkpointsPassed == checkpoints.Length ? course.FinishStation : checkpoints[_checkpointsPassed];
        float station = StationAt(sample.PositionMeters.X, sample.PositionMeters.Y);
        float cleared = Math.Clamp(station, previousGate, nextGate);
        float progress = isFinished ? 1f : (cleared - course.StartStation) / (course.FinishStation - course.StartStation);
        return new StageStatus(_startTime.HasValue && !isFinished, isFinished,
            _checkpointsPassed, checkpoints.Length, elapsed, _bestTime, progress);
    }
}
