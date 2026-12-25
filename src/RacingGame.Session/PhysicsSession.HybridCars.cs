using System.Numerics;
using RacingGame.Session.Race;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>
/// The states of the other cars in the hybrid recording: those without which the replay, interpolating between two samples, would stand away from the race
/// (a collision between two cars), and at least one every interval and a half for what the tolerances do not watch (steering, wheels, spray).
/// </summary>
public sealed partial class PhysicsSession
{
    // Per car, the states since its last sample: that sample first, then every state seen after it. The interpolation from the first to the last
    // gives back those in between (RemoteCarBody.ReplayGives); when a new state breaks that, the one before it becomes a sample.
    private RemoteCarSample[] _carWindow = [];
    private int[] _carWindowCount = [];
    private int _carWindowLength, _carSampleSteps;

    private void ResetHybridCars()
    {
        int interval = _hybrid!.StateIntervalSteps;
        _carSampleSteps = interval + interval / 2;
        // The last sample and one state a step until the next one is due.
        int length = _carSampleSteps + 1;
        if (_carWindowLength != length)
        {
            _carWindowLength = length;
            _carWindow = new RemoteCarSample[CarWorld.MaxCars * length];
            _carWindowCount = new int[CarWorld.MaxCars];
        }
        Array.Clear(_carWindowCount);
    }

    // A car that did not step at the emission holds an older state: its sample carries the step of that state (step - lag), so that the replay
    // interpolates in the time of the car. A state already recorded is not recorded again. With <paramref name="close"/>, the newest state of
    // every car is recorded: the attempt ends there.
    private void RecordHybridCars(long step, bool close)
    {
        if (_remote is not { } remote) return;
        HybridReplayRecorder recorder = _hybrid!;
        if (_carWindowLength == 0) ResetHybridCars();
        for (int i = 0; i < remote.Count; i++)
        {
            if (!remote.IsPresent(i)) continue;
            long label = step - remote.LagOf(i);
            byte car = (byte)(i + 1);
            Span<RemoteCarSample> window = _carWindow.AsSpan(i * _carWindowLength, _carWindowLength);
            ref int count = ref _carWindowCount[i];
            if (count == 0 || label > window[count - 1].Step)
            {
                RemoteCarSample seen = new(label, remote.StateOf(i), remote.AngularVelocityOf(i));
                if (count == 0) Record(recorder, car, in seen);
                else if (count > 1 && remote.Body(i) is { } body && !body.ReplayGives(in window[0], in seen, window[1..count]))
                {
                    // The state before this one closes the segment: the replay keeps what happened up to it.
                    Record(recorder, car, in window[count - 1]);
                    window[0] = window[count - 1];
                    count = 1;
                }
                window[count++] = seen;
            }
            if (count > 1 && (close || window[count - 1].Step - window[0].Step >= _carSampleSteps))
            {
                Record(recorder, car, in window[count - 1]);
                window[0] = window[count - 1];
                count = 1;
            }
        }
    }

    private static void Record(HybridReplayRecorder recorder, byte car, in RemoteCarSample sample)
    {
        OpponentState state = sample.State;
        recorder.RecordState(sample.Step, car, in state, sample.AngularVelocity);
    }
}
