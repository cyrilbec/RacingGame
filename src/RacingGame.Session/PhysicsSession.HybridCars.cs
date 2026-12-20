using System.Numerics;
using RacingGame.Session.Race;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>The states of the other cars in the hybrid recording: one every interval, plus the two states around a sudden change of velocity or position (a collision between two cars).</summary>
public sealed partial class PhysicsSession
{
    // Change of velocity between two states of a car above which it is a collision, not a drive: 0.1 m/s, 100 m/s² at 1 kHz (10 g). The replay
    // interpolates between the samples; a jump of velocity between two of them would be smoothed over an interval (a few cm at 5 m/s).
    private const float KinkVelocityMps = .1f;

    // Or a jump of the position that the velocities do not explain (the shift that pulls two cars apart): above 4 mm.
    private const float KinkPositionMeters = .004f;

    private static bool IsKink(in OpponentState before, in OpponentState after, float seconds)
    {
        if ((after.LinearVelocityMps - before.LinearVelocityMps).LengthSquared() > KinkVelocityMps * KinkVelocityMps) return true;
        Vector3 residual = after.PositionMeters - before.PositionMeters - .5f * (before.LinearVelocityMps + after.LinearVelocityMps) * seconds;
        return residual.LengthSquared() > KinkPositionMeters * KinkPositionMeters;
    }

    private OpponentState[] _seenState = [];
    private Vector3[] _seenAngular = [];
    private long[] _seenLabel = [], _recordedLabel = [];

    private void ResetHybridCars()
    {
        if (_seenState.Length != CarWorld.MaxCars)
        {
            _seenState = new OpponentState[CarWorld.MaxCars];
            _seenAngular = new Vector3[CarWorld.MaxCars];
            _seenLabel = new long[CarWorld.MaxCars];
            _recordedLabel = new long[CarWorld.MaxCars];
        }
        Array.Fill(_seenLabel, -1L);
        Array.Fill(_recordedLabel, -1L);
    }

    // A car that did not step at the emission holds an older state: its sample carries the step of that state (step - lag), so that the replay
    // interpolates in the time of the car. A state already recorded is not recorded again.
    private void RecordHybridCars(long step, bool regular)
    {
        if (_remote is not { } remote) return;
        HybridReplayRecorder recorder = _hybrid!;
        if (_seenLabel.Length == 0) ResetHybridCars();
        for (int i = 0; i < remote.Count; i++)
        {
            if (!remote.IsPresent(i)) continue;
            long label = step - remote.LagOf(i);
            OpponentState state = remote.StateOf(i);
            Vector3 angular = remote.AngularVelocityOf(i);
            byte car = (byte)(i + 1);
            if (label > _seenLabel[i])
            {
                if (_seenLabel[i] >= 0 && IsKink(in _seenState[i], in state, (label - _seenLabel[i]) * Rate.StepDeltaSeconds))
                {
                    // Sudden change: the state before it and the state after it, so that the replay does not smooth the jump over the interval.
                    if (_seenLabel[i] > _recordedLabel[i]) recorder.RecordState(_seenLabel[i], car, in _seenState[i], _seenAngular[i]);
                    recorder.RecordState(label, car, in state, angular);
                    _recordedLabel[i] = label;
                }
                _seenState[i] = state;
                _seenAngular[i] = angular;
                _seenLabel[i] = label;
            }
            if (regular && label > _recordedLabel[i])
            {
                recorder.RecordState(label, car, in state, angular);
                _recordedLabel[i] = label;
            }
        }
    }
}
