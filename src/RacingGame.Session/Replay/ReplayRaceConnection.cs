using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.Session.Replay;

/// <summary>
/// The other end of a replayed race: it delivers the states recorded in a hybrid replay, as the server would have. No car is simulated and
/// nothing is composed behind it. The sample k + 1 of a car is delivered at the step of the sample k, so that the receiver can interpolate
/// between the two. The car 0 (the player) is not delivered: its commands re-simulate it. What the session posts is ignored.
/// </summary>
public sealed class ReplayRaceConnection : IRaceConnection
{
    private readonly HybridReplayData _data;
    private readonly int[][] _samples;
    private readonly CarDescription?[] _descriptions = new CarDescription?[ParticipantId.MaxParticipants];
    private readonly int[] _next = new int[ParticipantId.MaxParticipants];
    private readonly bool[] _described = new bool[ParticipantId.MaxParticipants];

    public ReplayRaceConnection(HybridReplayData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        List<int>[] byCar = new List<int>[ParticipantId.MaxParticipants];
        for (int i = 0; i < _data.States.Length; i++)
        {
            int car = _data.States[i].Car;
            if (car == 0 || car >= byCar.Length) continue;
            (byCar[car] ??= []).Add(i);
        }
        _samples = new int[byCar.Length][];
        for (int car = 0; car < byCar.Length; car++) _samples[car] = byCar[car]?.ToArray() ?? [];
        foreach (HybridParticipant participant in _data.Participants)
            if (participant.ParticipantId is > 0 and < ParticipantId.MaxParticipants)
                _descriptions[participant.ParticipantId] = HybridParticipant.FromBytes(participant.CarDescription);
    }

    public ParticipantId Local => ParticipantId.Local;

    public int LatencySteps => 0;

    public long Dropped => 0;

    /// <summary>Numbers of the cars the replay shows (1 to 31) that have a description and at least one sample.</summary>
    public int CarCount
    {
        get
        {
            int count = 0;
            for (int car = 1; car < _samples.Length; car++)
                if (_samples[car].Length > 0 && _descriptions[car] is not null) count++;
            return count;
        }
    }

    /// <summary>Back to the start of the race: the next <see cref="Drain"/> delivers the descriptions and the first two samples again.</summary>
    public void Rewind()
    {
        Array.Clear(_next);
        Array.Clear(_described);
    }

    public void Post(in CarDescriptionMessage message) { }
    public void Post(in CarStateMessage message) { }
    public void Post(in ContactMessage message) { }
    public void Post(in TrackEffectsMessage message) { }
    public void Post(in RaceEventMessage message) { }
    public void Post(in StandingsMessage message) { }
    public void Post(in ClockMessage message) { }
    public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload) { }

    public int Drain(long step, IRaceMessageSink sink)
    {
        int delivered = 0;
        for (int car = 1; car < _samples.Length; car++)
        {
            int[] samples = _samples[car];
            if (samples.Length == 0 || _descriptions[car] is not { } description) continue;
            ParticipantId id = new((byte)car);
            if (!_described[car])
            {
                _described[car] = true;
                sink.OnCarDescription(new CarDescriptionMessage(new MessageHeader(id, ParticipantId.Broadcast, 0, step, 0), id, description));
                delivered++;
            }
            // The sample k is due at the step of the sample k - 1 (the first one at the start): the receiver always holds the pair around the step.
            while (_next[car] < samples.Length && (_next[car] == 0 || _data.States[samples[_next[car] - 1]].Step <= step))
            {
                ref readonly HybridStateSample sample = ref _data.States[samples[_next[car]++]];
                OpponentState state = sample.Dequantize(out Vector3 angularVelocity);
                MessageHeader header = new(id, ParticipantId.Broadcast, sample.Step, step, 0);
                CarStateMessage message = RaceStateCodec.ToMessage(in state, in header, id) with
                {
                    State = new VehicleState(state.PositionMeters, state.Orientation, state.LinearVelocityMps, angularVelocity, 0f, 0)
                };
                sink.OnCarState(in message);
                delivered++;
            }
        }
        return delivered;
    }
}
