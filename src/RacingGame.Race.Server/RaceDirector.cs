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
        if (Laps == 0) return;
        Gate = new RaceStartGate();
        _tracker = new RaceTracker(course.Road, course.StartStation, _hz, Laps);
        _standingsPeriod = Math.Max(1, _hz / 10);
        _chequeredStep = -1;
    }

    private const int FinishTimeoutSeconds = 120;
    private readonly RaceTracker? _tracker;
    private readonly int _standingsPeriod;
    private StandingsPool? _standings;
    private long _chequeredStep, _chequeredAbsolute = -1;
    private bool _changed;

    /// <summary>Pool des classements publiés (créé au premier pas d'une course) ; la session rend les créneaux après copie.</summary>
    public StandingsPool? Standings => _standings;

    /// <summary>Pose du participant (0 = joueur, 1 à n = IA) à ce pas, à fournir avant <see cref="OnStep"/> ; sans effet en partie libre.</summary>
    public void Observe(int participant, System.Numerics.Vector2 position)
    {
        if (_tracker is null || (uint)participant >= ParticipantId.MaxParticipants) return;
        _tracker.Observe(participant, position);
    }

    /// <summary>Progression cumulée du participant en mètres (0 en partie libre ou s'il n'a pas été observé).</summary>
    public double ProgressOf(int participant) => _tracker?.Progress(participant) ?? 0;

    /// <summary>Tours finis du participant.</summary>
    public int LapsOf(int participant) => _tracker?.Laps(participant) ?? 0;

    /// <summary>Avertissement de limites de piste (prompt 04 : cumulé, rendu dans le classement).</summary>
    public void AddWarning(int participant) => _tracker?.AddWarning(participant);

    /// <summary>Pénalité en ms, comptée dans le classement final.</summary>
    public void AddPenaltyMs(int participant, int ms) => _tracker?.AddPenaltyMs(participant, ms);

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
        _changed = false;
        if (s >= first && s < StartStep && (s - first) % _hz == 0)
        {
            _lightsOn = (int)((s - first) / _hz) + 1;
            _phase = RacePhase.Lights;
            _changed = true;
            Emit(server, step, RaceEventKind.LightOn, ParticipantId.Server, _lightsOn);
        }
        else if (s == StartStep)
        {
            _lightsOn = 0;
            _phase = RacePhase.Racing;
            _changed = true;
            Gate!.Released = true;
            Emit(server, step, RaceEventKind.LightsOut, ParticipantId.Server, 0);
        }

        if (_phase is RacePhase.Racing or RacePhase.Finishing) AdvanceRace(server, step, s);
        if (_phase != RacePhase.Finished || _changed) PostStandings(server, step, s);
    }

    private void AdvanceRace(IRaceConnection server, long step, long s)
    {
        RaceTracker t = _tracker!;
        for (int i = 0; i < ParticipantId.MaxParticipants; i++)
        {
            if (!t.IsActive(i) || t.IsFinished(i)) continue;
            t.UpdateMarks(i, s);
            int laps = t.RaiseLaps(i);
            if (laps < 0) continue;
            Emit(server, step, RaceEventKind.LapCompleted, new ParticipantId((byte)i), laps);
            if (_phase == RacePhase.Racing)
            {
                if (laps < Laps) continue;
                _phase = RacePhase.Finishing;
                _chequeredStep = s;
                _chequeredAbsolute = step;
                _changed = true;
                Emit(server, step, RaceEventKind.Chequered, new ParticipantId((byte)i), 0);
            }
            _changed = true;
            Emit(server, step, RaceEventKind.Finished, new ParticipantId((byte)i), t.Finish(i, s));
        }
        if (_phase != RacePhase.Finishing) return;
        if (t.FinishedCount >= t.ActiveCount || s - _chequeredStep >= (long)FinishTimeoutSeconds * _hz)
        {
            _phase = RacePhase.Finished;
            _changed = true;
            Emit(server, step, RaceEventKind.RaceOver, ParticipantId.Server, 0);
        }
    }

    private void PostStandings(IRaceConnection server, long step, long s)
    {
        if (!_changed && s % _standingsPeriod != 0) return;
        RaceTracker t = _tracker!;
        _standings ??= new StandingsPool(server.LatencySteps / _standingsPeriod + 8);
        int slot = _standings.Rent();
        if (slot < 0) return;
        bool racing = _phase is RacePhase.Racing or RacePhase.Finishing or RacePhase.Finished;
        t.Sort(racing, _phase == RacePhase.Finished);
        StandingsTable table = _standings[slot];
        t.Fill(table);
        table.Phase = _phase;
        table.LightsOn = (byte)_lightsOn;
        table.LocalFlags = 0;
        table.TotalLaps = (short)Laps;
        table.Step = step;
        table.ChequeredStep = _chequeredAbsolute;
        long dropped = server.Dropped;
        server.Post(new StandingsMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), step, slot));
        if (server.Dropped != dropped) _standings.Return(slot);
    }

    public void Reset()
    {
        _started = false;
        _participants = 0;
        _lightsOn = 0;
        _phase = RacePhase.Free;
        _tracker?.Reset();
        _standings?.Reset();
        _chequeredStep = -1;
        _chequeredAbsolute = -1;
        if (Gate is not null) Gate.Released = false;
    }

    private static void Emit(IRaceConnection server, long step, RaceEventKind kind, ParticipantId subject, int value) =>
        server.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), kind, subject, value));
}
