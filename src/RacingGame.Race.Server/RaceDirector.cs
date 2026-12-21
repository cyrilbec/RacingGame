using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

/// <summary>Minimal director of the race: the participants (at most 32), <c>Joined</c> at their arrival and <c>Started</c> at the first step. The ranking comes later.</summary>
public sealed class RaceDirector
{
    private int _participants;
    private bool _started;

    /// <summary>Number of participants, the local player excluded.</summary>
    public int ParticipantCount => _participants;

    public bool Started => _started;

    /// <summary>Registers a participant and announces it, emitted at <paramref name="step"/>.</summary>
    public void Join(IRaceConnection server, ParticipantId id, long step)
    {
        if (_participants >= ParticipantId.MaxParticipants - 1) throw new InvalidOperationException("Too many participants.");
        _participants++;
        server.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), RaceEventKind.Joined, id, 0));
    }

    /// <summary>Announces the start at the first step after a <see cref="Reset"/>.</summary>
    public void OnStep(IRaceConnection server, long step)
    {
        if (_started) return;
        _started = true;
        server.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), RaceEventKind.Started, ParticipantId.Server, 0));
    }

    public void Reset()
    {
        _started = false;
        _participants = 0;
    }
}
