using RacingGame.Race.Protocol;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>
/// Directeur de la course : les participants (au plus 32), <c>Joined</c> à leur arrivée et <c>Started</c> au premier pas. En course
/// (<see cref="Laps"/> &gt; 0, circuit bouclé), il suit les phases <c>Grid</c>, <c>Lights</c> puis <c>Racing</c>, émet les cinq feux et leur extinction
/// et lève la barrière de départ des IA (contrat-directeur.md). En partie libre il n'émet que <c>Started</c>.
/// </summary>
public sealed class RaceDirector
{
    private const int LightCount = 5;
    private const int GridSeconds = 2;

    private readonly int _hz;
    private int _participants;
    private bool _started;
    private long _origin;
    private int _lightsOn;
    private RacePhase _phase;

    /// <summary>Partie libre : ni phase, ni feux, ni barrière.</summary>
    public RaceDirector() { }

    /// <summary>Course en <paramref name="format"/> tours sur <paramref name="course"/> ; hors circuit bouclé le format est forcé à 0 (partie libre).</summary>
    public RaceDirector(RaceFormat format, StageCourse course, SimulationRate rate)
    {
        ArgumentNullException.ThrowIfNull(course);
        _hz = rate.FrequencyHz;
        Laps = course.Road.IsLoop ? format.Laps : 0;
        if (Laps > 0) Gate = new RaceStartGate();
    }

    /// <summary>Tours de la course ; 0 = partie libre.</summary>
    public int Laps { get; }

    /// <summary>Barrière de départ des IA ; null en partie libre.</summary>
    public RaceStartGate? Gate { get; }

    public RacePhase Phase => _phase;

    /// <summary>Feux allumés, de 0 à 5.</summary>
    public int LightsOn => _lightsOn;

    /// <summary>Pas d'allumage du premier feu, G = 2 × Hz.</summary>
    public long FirstLightStep => (long)GridSeconds * _hz;

    /// <summary>Pas de l'extinction des feux, S = G + 5 × Hz.</summary>
    public long StartStep => FirstLightStep + (long)LightCount * _hz;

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

    /// <summary>Announces the start at the first step after a <see cref="Reset"/>, then drives the phases of a race.</summary>
    public void OnStep(IRaceConnection server, long step)
    {
        if (!_started)
        {
            _started = true;
            _origin = step - 1;
            if (Laps > 0) _phase = RacePhase.Grid;
            Emit(server, step, RaceEventKind.Started, ParticipantId.Server, 0);
        }

        if (Laps == 0) return;
        long s = step - _origin;
        long first = FirstLightStep;
        if (s >= first && s < StartStep && (s - first) % _hz == 0)
        {
            _lightsOn = (int)((s - first) / _hz) + 1;
            _phase = RacePhase.Lights;
            Emit(server, step, RaceEventKind.LightOn, ParticipantId.Server, _lightsOn);
        }
        else if (s == StartStep)
        {
            _lightsOn = 0;
            _phase = RacePhase.Racing;
            Gate!.Released = true;
            Emit(server, step, RaceEventKind.LightsOut, ParticipantId.Server, 0);
        }
    }

    public void Reset()
    {
        _started = false;
        _participants = 0;
        _lightsOn = 0;
        _phase = RacePhase.Free;
        if (Gate is not null) Gate.Released = false;
    }

    private static void Emit(IRaceConnection server, long step, RaceEventKind kind, ParticipantId subject, int value) =>
        server.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), kind, subject, value));
}
