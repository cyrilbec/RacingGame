using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>
/// Directeur de la course : les participants (au plus 32), <c>Joined</c> à leur arrivée et <c>Started</c> au premier pas. En course
/// (<see cref="Laps"/> &gt; 0, circuit bouclé), il suit les phases <c>Grid</c>, <c>Lights</c> puis <c>Racing</c>, émet les cinq feux et leur extinction
/// et lève la barrière de départ des IA (contrat-directeur.md). En partie libre il n'émet que <c>Started</c>.
/// </summary>
public sealed class RaceDirector : IRaceViewRaceSource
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
        Laps = LapLength(course, out double lapLength) ? format.Laps : 0;
        if (Laps == 0) return;
        Gate = new RaceStartGate();
        _tracker = new RaceTracker(course.Road, lapLength, course.StartStation, _hz, Laps);
        _standingsPeriod = Math.Max(1, _hz / 10);
        _minOffSteps = Math.Max(1, (int)Math.Round(0.2 * _hz));
        _chequeredStep = -1;
    }

    /// <summary>
    /// Longueur d'un tour : l'écart des stations de départ et d'arrivée quand leurs repères coïncident (une route dont le tracé déborde de la
    /// ligne, comme Sebring), sinon la longueur de la route si elle se referme ; faux hors circuit.
    /// </summary>
    internal static bool LapLength(StageCourse course, out double length)
    {
        RoadAlignment road = course.Road;
        length = course.FinishStation - course.StartStation;
        if (length > 0)
        {
            RoadFrame a = road.At(course.StartStation), b = road.At(course.FinishStation);
            if (System.Numerics.Vector3.Distance(a.Center, b.Center) < 1f && System.Numerics.Vector2.Dot(a.Forward, b.Forward) > .999f) return true;
        }
        length = road.Length;
        return road.IsLoop;
    }

    private const int FinishTimeoutSeconds = 120;
    private readonly RaceTracker? _tracker;
    private readonly int _standingsPeriod, _minOffSteps;
    private StandingsPool? _standings;
    private long _chequeredStep, _chequeredAbsolute = -1;
    private bool _changed;

    /// <summary>Pool des classements publiés (créé au premier pas d'une course) ; la session rend les créneaux après copie.</summary>
    public StandingsPool? Standings => _standings;

    /// <summary>Pose du participant (0 = joueur, 1 à n = IA) à ce pas, à fournir avant <see cref="OnStep"/> ; sans effet en partie libre.</summary>
    public void Observe(int participant, System.Numerics.Vector2 position, float speedMps = 0f, float offRoadShare01 = 0f)
    {
        if (_tracker is null || (uint)participant >= ParticipantId.MaxParticipants) return;
        _tracker.Observe(participant, position, speedMps, offRoadShare01);
    }

    /// <summary>Progression cumulée du participant en mètres (0 en partie libre ou s'il n'a pas été observé).</summary>
    public double ProgressOf(int participant) => _tracker?.Progress(participant) ?? 0;

    /// <summary>Avertissements cumulés du participant.</summary>
    public int WarningsOf(int participant) => _tracker?.Warnings(participant) ?? 0;

    /// <summary>Pénalité cumulée du participant, en ms.</summary>
    public int PenaltyMsOf(int participant) => _tracker?.PenaltyMs(participant) ?? 0;

    /// <summary>Tours finis du participant.</summary>
    public int LapsOf(int participant) => _tracker?.Laps(participant) ?? 0;

    /// <summary>Avertissement de limites de piste (prompt 04 : cumulé, rendu dans le classement).</summary>
    public void AddWarning(int participant) => _tracker?.AddWarning(participant);

    /// <summary>Pénalité en ms, comptée dans le classement final.</summary>
    public void AddPenaltyMs(int participant, int ms) => _tracker?.AddPenaltyMs(participant, ms);

    /// <summary>Les tours du participant sont vérifiés : un tour ne compte que s'il a été observé dans chacun des trois tiers et sans téléportation.</summary>
    public void Verify(int participant)
    {
        if ((uint)participant < ParticipantId.MaxParticipants) _tracker?.SetVerified(participant);
    }

    /// <summary>Le tour en cours du participant ne comptera pas (téléportation).</summary>
    public void VoidLap(int participant)
    {
        if ((uint)participant < ParticipantId.MaxParticipants) _tracker?.VoidLap(participant);
    }

    /// <summary>Le participant a franchi l'arrivée.</summary>
    public bool IsFinished(int participant) => (uint)participant < ParticipantId.MaxParticipants && _tracker?.IsFinished(participant) == true;

    /// <summary>
    /// Annule rétroactivement <paramref name="count"/> tours du participant, après la vérification de son replay : ses tours comptés baissent et le classement,
    /// final compris, repart au prochain pas (contrat-verification.md, section 2).
    /// </summary>
    public void VoidLaps(int participant, int count)
    {
        if ((uint)participant >= ParticipantId.MaxParticipants || count <= 0 || _tracker is null) return;
        _tracker.RevokeLaps(participant, count);
        _resend = true;
    }

    /// <summary>Les tours du participant n'ont pas pu être vérifiés (replay absent, refusé ou trop gros) : ils restent comptés, marqués dans le classement.</summary>
    public void MarkUnverified(int participant)
    {
        if ((uint)participant >= ParticipantId.MaxParticipants || _tracker is null) return;
        _tracker.MarkUnverified(participant);
        _resend = true;
    }

    /// <summary>Vrai si les tours du participant n'ont pas pu être vérifiés.</summary>
    public bool Unverified(int participant) => (uint)participant < ParticipantId.MaxParticipants && _tracker?.IsUnverified(participant) == true;

    private bool _resend;

    /// <summary>Phase de pénalité : la course est lancée.</summary>
    public bool IsRacing => _phase is RacePhase.Racing or RacePhase.Finishing;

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

    /// <summary>Registers a participant and announces it, emitted at <paramref name="step"/>. The announcement carries <c>Value = 1</c> for a human.</summary>
    public void Join(IRaceConnection server, ParticipantId id, long step, bool human = false, bool late = false)
    {
        if (_participants >= ParticipantId.MaxParticipants - 1) throw new InvalidOperationException("Too many participants.");
        _participants++;
        // Arrived during the race: no false start, laps counted from its own start (the tracker starts its progress at its first pose).
        if (late) _tracker?.ExemptFalseStart(id.Value);
        server.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), RaceEventKind.Joined, id, human ? 1 : 0));
    }

    /// <summary>
    /// A human left (silence or exclusion): it keeps its progress, but the flags, the rules and the end of the race ignore it. Nothing is posted:
    /// the server announces <c>Left</c> itself.
    /// </summary>
    public void Remove(int participant)
    {
        if ((uint)participant < ParticipantId.MaxParticipants) _tracker?.SetRemoved(participant, true);
    }

    /// <summary>A removed participant is back (reconnection by token): same identifier, progress kept.</summary>
    public void Restore(int participant)
    {
        if ((uint)participant < ParticipantId.MaxParticipants) _tracker?.SetRemoved(participant, false);
    }

    /// <summary>True for a participant removed by <see cref="Remove"/> and not restored.</summary>
    public bool IsRemoved(int participant) => (uint)participant < ParticipantId.MaxParticipants && _tracker?.IsRemoved(participant) == true;

    /// <summary>Announces the start at the first step after a <see cref="Reset"/>, then drives the phases of a race.</summary>
    public void OnStep(IRaceConnection server, long step)
    {
        _lastStep = step;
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

        if (_phase is RacePhase.Grid or RacePhase.Lights) CheckFalseStarts(server, step);
        if (_phase is RacePhase.Racing or RacePhase.Finishing) AdvanceRace(server, step, s);
        if (_resend)
        {
            _resend = false;
            _changed = true;
        }
        if (_phase != RacePhase.Finished || _changed) PostStandings(server, step, s);
    }

    private void CheckFalseStarts(IRaceConnection server, long step)
    {
        RaceTracker t = _tracker!;
        for (int i = 0; i < ParticipantId.MaxParticipants; i++)
        {
            if (!t.IsActive(i) || t.IsRemoved(i) || !t.CheckFalseStart(i)) continue;
            Emit(server, step, RaceEventKind.FalseStart, new ParticipantId((byte)i), t.PenaltyMs(i));
        }
    }

    private void AdvanceRace(IRaceConnection server, long step, long s)
    {
        RaceTracker t = _tracker!;
        for (int i = 0; i < ParticipantId.MaxParticipants; i++)
        {
            if (!t.IsActive(i) || t.IsFinished(i) || t.IsRemoved(i)) continue;
            t.UpdateMarks(i, s);
            t.UpdateSlow(i);
            int warnings = t.UpdateLimits(i, _minOffSteps);
            if (warnings > 0)
            {
                Emit(server, step, RaceEventKind.Warning, new ParticipantId((byte)i), warnings);
                if (warnings % RaceTracker.WarningsPerPenalty == 0)
                {
                    t.AddPenaltyMs(i, RaceTracker.PenaltyMsPerOffence);
                    Emit(server, step, RaceEventKind.TrackLimitsPenalty, new ParticipantId((byte)i), t.PenaltyMs(i));
                }
            }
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

    /// <summary>Mode réseau : le classement part sérialisé (<see cref="PayloadKind.Standings"/>) au lieu d'un créneau du pool.</summary>
    public bool SerializeStandings { get; set; }

    private StandingsTable? _scratch;
    private readonly byte[] _payload = new byte[StandingsTable.SerializedBytes];

    private void PostStandings(IRaceConnection server, long step, long s)
    {
        if (!_changed && s % _standingsPeriod != 0) return;
        RaceTracker t = _tracker!;
        if (SerializeStandings)
        {
            PostSerializedStandings(server, step, s, t);
            return;
        }
        _standings ??= new StandingsPool(server.LatencySteps / _standingsPeriod + 8);
        int slot = _standings.Rent();
        if (slot < 0) return;
        bool racing = _phase is RacePhase.Racing or RacePhase.Finishing or RacePhase.Finished;
        t.Sort(racing, _phase == RacePhase.Finished);
        StandingsTable table = _standings[slot];
        t.Fill(table);
        table.Phase = _phase;
        table.LightsOn = (byte)_lightsOn;
        table.LocalFlags = FlagsAt(t, s);
        table.TotalLaps = (short)Laps;
        table.Step = step;
        table.ChequeredStep = _chequeredAbsolute;
        long dropped = server.Dropped;
        server.Post(new StandingsMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), step, slot));
        if (server.Dropped != dropped) _standings.Return(slot);
    }

    /// <summary>Sends the current standings to the connection <paramref name="to"/> alone (a participant who arrives during the race); nothing in a free game.</summary>
    public void SendStandings(IRaceConnection server, long step, ParticipantId to)
    {
        if (_tracker is null) return;
        PostSerializedStandings(server, step, step - _origin, _tracker, to);
    }

    private void PostSerializedStandings(IRaceConnection server, long step, long s, RaceTracker t, ParticipantId? to = null)
    {
        StandingsTable table = _scratch ??= new StandingsTable();
        bool racing = _phase is RacePhase.Racing or RacePhase.Finishing or RacePhase.Finished;
        t.Sort(racing, _phase == RacePhase.Finished);
        t.Fill(table);
        table.Phase = _phase;
        table.LightsOn = (byte)_lightsOn;
        table.LocalFlags = FlagsAt(t, s);
        table.TotalLaps = (short)Laps;
        table.Step = step;
        table.ChequeredStep = _chequeredAbsolute;
        PayloadWriter writer = new(_payload);
        table.Write(ref writer);
        server.Post(new PayloadMessage(new MessageHeader(ParticipantId.Server, to ?? ParticipantId.Broadcast, step, 0, 0), PayloadKind.Standings, step, writer.Position), writer.Written);
    }

    // Drapeaux du joueur à ce pas : vert pendant 3 s après le départ, jaune, bleu, damier jusqu'à son arrivée (le pas d'arrivée compris).
    private byte FlagsAt(RaceTracker t, long s) => FlagsOf(t, 0, s);

    private byte FlagsOf(RaceTracker t, int participant, long s)
    {
        if (_phase is not (RacePhase.Racing or RacePhase.Finishing)) return 0;
        long start = StartStep;
        byte flags = t.Flags(participant, s >= start && s < start + 3L * _hz);
        if (_chequeredStep >= 0 && t.IsActive(participant) && (!t.IsFinished(participant) || t.IsFinishedAt(participant, s))) flags |= (byte)RaceFlags.Chequered;
        return flags;
    }

    /// <summary>Drapeaux du participant à ce pas (comme ceux du joueur dans le classement) ; 0 en partie libre ou hors course.</summary>
    public RaceFlags FlagsOf(int participant) =>
        _tracker is null || !_started || (uint)participant >= ParticipantId.MaxParticipants ? RaceFlags.None : (RaceFlags)FlagsOf(_tracker, participant, _lastStep - _origin);

    // Pas du dernier OnStep : les drapeaux et la vue de course se lisent à ce pas.
    private long _lastStep;

    /// <summary>
    /// Pose dans la vue de course la phase et, pour chaque participant actif, ses drapeaux, sa progression, sa place et son arrivée, tels que le dernier
    /// <see cref="OnStep"/> les a laissés. Sans allocation ; sans effet sur le reste en partie libre.
    /// </summary>
    public void FillRaceView(RaceView view, long step)
    {
        view.Phase = _phase;
        if (_tracker is not { } t || !_started) return;
        long s = step - 1 - _origin;
        bool racing = _phase is RacePhase.Racing or RacePhase.Finishing or RacePhase.Finished;
        for (int i = 0; i < ParticipantId.MaxParticipants; i++)
        {
            if (!t.IsActive(i)) continue;
            view.SetRace(i, new RaceViewRace((RaceFlags)FlagsOf(t, i, s), t.Progress(i), t.PositionOf(i, racing, _phase == RacePhase.Finished), t.IsFinished(i)));
        }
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
        _resend = false;
        if (Gate is not null) Gate.Released = false;
    }

    private static void Emit(IRaceConnection server, long step, RaceEventKind kind, ParticipantId subject, int value) =>
        server.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), kind, subject, value));
}
