using RacingGame.Physics.Contracts;
using System.Numerics;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>
/// Racine de composition du serveur de course. Local : la session l'avance dans son thread, après le pas du joueur. À chaque pas il vide sa
/// file, avance le monde des IA et publie leurs états. Sans IA il avance aussi (contre-la-montre).
/// </summary>
public sealed partial class RaceServer(IRaceConnection endpoint, AiWorld? ai, RaceDirector director) : ILocalCarServer, IRaceMessageSink, IDisposable
{
    public IRaceConnection Connection { get; } = endpoint ?? throw new ArgumentNullException(nameof(endpoint));

    public CarWorld? World => ai?.World;

    public RaceDirector Director { get; } = director ?? throw new ArgumentNullException(nameof(director));

    /// <summary>Pas du dernier état reçu du joueur local.</summary>
    public long LastPlayerStep { get; private set; } = -1;

    /// <summary>Identifiant du <paramref name="humanIndex"/>-ième humain : 0 pour le premier, puis le plus petit libre au-dessus des <paramref name="aiCount"/> IA (1 à N).</summary>
    public static ParticipantId HumanId(int humanIndex, int aiCount)
    {
        if (humanIndex < 0 || aiCount < 0 || aiCount + humanIndex >= ParticipantId.MaxParticipants) throw new ArgumentOutOfRangeException(nameof(humanIndex));
        return humanIndex == 0 ? ParticipantId.Local : new ParticipantId((byte)(aiCount + humanIndex));
    }

    // A human who arrived during the race: its description and last state (sent to the next arrivals), and the step its window without contact ends.
    private readonly CarDescriptionMessage[] _description = new CarDescriptionMessage[ParticipantId.MaxParticipants];
    private readonly CarStateMessage[] _state = new CarStateMessage[ParticipantId.MaxParticipants];
    private readonly bool[] _hasDescription = new bool[ParticipantId.MaxParticipants], _hasState = new bool[ParticipantId.MaxParticipants], _late = new bool[ParticipantId.MaxParticipants];
    private readonly long[] _ghostUntil = new long[ParticipantId.MaxParticipants];
    private int _hz;

    /// <summary>Fréquence du serveur en Hz : celle du monde des IA, ou celle posée par <see cref="UseRate"/>.</summary>
    public int Hz => _hz > 0 ? _hz : ai?.World.Rate.FrequencyHz ?? 0;

    /// <summary>Pose la fréquence du serveur quand il n'a pas d'IA.</summary>
    public void UseRate(int frequencyHz) => _hz = frequencyHz;

    /// <summary>Pas où se termine la fenêtre sans contact du participant arrivé en cours de course ; 0 s'il n'en a pas.</summary>
    public long GhostEndStep(ParticipantId participant) => participant.Value < _ghostUntil.Length ? _ghostUntil[participant.Value] : 0;

    private bool IsGhosted(ParticipantId participant) => participant.Value < _ghostUntil.Length && _step < _ghostUntil[participant.Value];

    // Plausibility checks of the humans (contrat-participants.md, section 5): network mode only, created at the first Reset.
    private Plausibility? _plausibility;

    /// <summary>Contrôles de vraisemblance des humains ; null hors poignée de main (solo, liaison mémoire) ou avant la première remise à zéro.</summary>
    public Plausibility? Plausibility => _plausibility;

    private ContactLedger? _ledger;
    private long _step;
    private bool _acceptContacts;

    public void UseLedger(ContactLedger ledger) => _ledger = ledger;

    // Track effects of the cars: journals of the current slot, posted every FlushSteps steps (contrat-piste.md). The spare batch takes the
    // effects while the pool has no free slot; they are dropped, and counted by the pool.
    private TrackEffectsPool? _effects;
    private TrackEffectsBatch? _spare;
    private int _slot = -1, _flushSteps = 1;

    public TrackEffectsPool? TrackEffects => _effects;

    // Network mode (contrat-piste.md, section 3): the server has its own track. The effects of the cars go to one batch, applied to that track and sent
    // serialized every FlushSteps steps; the journals of the clients are applied as they arrive and relayed; the changed cells are swept at every step.
    private ServerTrack? _track;
    private TrackEffectsBatch? _networkBatch;
    private TrackJournalWriter? _journalWriter;

    /// <summary>La piste propre du serveur en mode réseau, null sinon (les effets passent alors par le pool).</summary>
    public ServerTrack? Track => _track;

    /// <summary>Donne au serveur sa piste propre ; à appeler avant la première remise à zéro, la même piste étant celle du monde des IA.</summary>
    public void UseTrack(ServerTrack track)
    {
        _track = track ?? throw new ArgumentNullException(nameof(track));
        _journalWriter = new TrackJournalWriter();
    }

    /// <summary>Messages de journaux et octets de charge utile envoyés pour les effets des IA, depuis la construction.</summary>
    public long JournalMessages => _journalWriter?.Messages ?? 0;
    public long JournalBytes => _journalWriter?.Bytes ?? 0;

    /// <summary>Effets des IA perdus faute de place dans le lot du réseau, depuis la construction.</summary>
    public long TrackOverflow => _networkBatch?.Overflow ?? 0;

    /// <summary>Steps between two deliveries of the track effects.</summary>
    public int FlushSteps => _flushSteps;

    private void EnsureEffects()
    {
        if (_track is not null)
        {
            if (_networkBatch is not null || ai is null || !ai.World.HasTrackState) return;
            int rate = ai.World.Rate.FrequencyHz;
            _flushSteps = TrackEffectsPool.FlushStepsFor(rate);
            _networkBatch = new TrackEffectsBatch(CarWorld.MaxCars, TrackEffectsPool.EntriesPerCar(_flushSteps, rate, rate));
            ai.World.UseEffectsBatch(_networkBatch);
            return;
        }
        if (_effects is not null || ai is null || !ai.World.HasTrackState) return;
        int hz = ai.World.Rate.FrequencyHz;
        _flushSteps = TrackEffectsPool.FlushStepsFor(hz);
        int perCar = TrackEffectsPool.EntriesPerCar(_flushSteps, hz, hz);
        _effects = new TrackEffectsPool(TrackEffectsPool.SlotsFor(Connection.LatencySteps, _flushSteps), CarWorld.MaxCars, perCar);
        _spare = new TrackEffectsBatch(CarWorld.MaxCars, perCar);
        RentSlot();
    }

    private void RentSlot()
    {
        _slot = _effects!.Rent();
        ai!.World.UseEffectsBatch(_slot >= 0 ? _effects[_slot] : _spare);
    }

    // At the end of step s, every FlushSteps steps: the window of effects goes out, a new slot takes the next ones.
    private void FlushTrackEffects(long step)
    {
        if (_track is { } track)
        {
            if (_networkBatch is not { } window || step % _flushSteps != 0 || window.IsEmpty) return;
            window.FlushStep = step;
            _journalWriter!.Send(Connection, ParticipantId.Server, ParticipantId.Broadcast, step, step, 1, window.Water, window.Rubber);
            track.Apply(window, step);
            return;
        }
        if (_effects is not { } pool || step % _flushSteps != 0) return;
        if (_slot < 0)
        {
            _spare!.Clear();
            RentSlot();
            return;
        }
        TrackEffectsBatch batch = pool[_slot];
        if (batch.IsEmpty) return;
        batch.FlushStep = step;
        long dropped = Connection.Dropped;
        Connection.Post(new TrackEffectsMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, step, 0, 0), step, _slot));
        if (Connection.Dropped != dropped) pool.Return(_slot);
        RentSlot();
    }

    // A restart or a restored snapshot leaves the effects of the old run behind.
    private void ResetEffects()
    {
        EnsureEffects();
        if (_track is not null) { _networkBatch?.Clear(); return; }
        if (_effects is null) return;
        _effects.Reset();
        _spare!.Clear();
        RentSlot();
    }

    public void AdvanceStep(long step)
    {
        _step = step;
        _acceptContacts = true;
        Connection.Drain(step, this);
        CheckSilence();
        EnsureEffects();
        if (_track is not null && ai is not null) _track.StepWater(step, ai.World.Rate.StepDeltaSeconds);
        BuildRaceView(step);
        ai?.Advance(step);
        ObserveCars();
        Director.OnStep(Connection, step);
        StepVerification();
        ai?.PostStates(Connection, step);
        FlushTrackEffects(step);
        int cells = _track?.Sweep(Connection, step) ?? 0;
        cells += ServeSnapshots(step, ServerTrack.MaxCellMessagesPerStep - cells);
        if (cells > MaxCellMessagesInStep) MaxCellMessagesInStep = cells;
    }

    // The view of the race the drivers read, built here (server thread) before the step: the humans seen, still present, and described by a state.
    private readonly bool[] _viewActive = new bool[ParticipantId.MaxParticipants];

    private void BuildRaceView(long step)
    {
        if (ai?.ViewBuilder is not { } builder || !builder.Due(step) || !ai.World.WantsRaceView) return;
        builder.RaceSource ??= Director;
        for (int id = 0; id < _viewActive.Length; id++)
        {
            ParticipantId participant = new((byte)id);
            _viewActive[id] = _seen[id] && _hasState[id] && !HasLeft(participant) && IsHuman(participant);
        }
        builder.Build(step, ai.World, _state, _viewActive);
    }

    /// <summary>Pool des classements du directeur ; null en partie libre.</summary>
    public StandingsPool? Standings => Director.Standings;

    // The humans, by identifier: last pose received, state seen since the Reset, description received (the human then introduced itself to the server).
    private readonly Vector2[] _position = new Vector2[ParticipantId.MaxParticipants];
    private readonly float[] _speed = new float[ParticipantId.MaxParticipants], _offRoad = new float[ParticipantId.MaxParticipants];
    private readonly bool[] _seen = new bool[ParticipantId.MaxParticipants], _introduced = new bool[ParticipantId.MaxParticipants];

    // The poses the director tracks: the cars as the step left them (what PostStates publishes), the player as last received.
    private void ObserveCars()
    {
        if (Director.Laps == 0) return;
        if (ai is not null)
        {
            for (int i = 0; i < ai.Count; i++)
            {
                ref readonly VehicleStepResult r = ref ai.World.Result(i);
                System.Numerics.Vector3 p = r.State.PositionMeters;
                Director.Observe(i + 1, new Vector2(p.X, p.Y), r.State.LinearVelocityMps.Length(), r.OffRoadShare01);
            }
        }
        for (int id = 0; id < _seen.Length; id++)
            if (_seen[id]) Director.Observe(id, _position[id], _speed[id], _offRoad[id]);
    }

    public void Reset(long attempt)
    {
        Array.Clear(_seen);
        Array.Clear(_introduced);
        Array.Clear(_late);
        Array.Clear(_hasDescription);
        Array.Clear(_hasState);
        Array.Clear(_ghostUntil);
        Array.Clear(_snapshotActive);
        Array.Clear(_left);
        Array.Clear(_lastHeard);
        if (_secrets is not null && Hz > 0) (_plausibility ??= new Plausibility(Hz)).Reset();
        if (_secrets is not null) _snapshotTrack ??= _track ?? (Hz > 0 ? new ServerTrack(null, null, Hz) : null);
        _acceptContacts = false;
        _step = 0;
        Connection.Drain(long.MaxValue, this);
        ai?.Reset(attempt);
        if (ai?.ViewBuilder is { } viewBuilder)
        {
            viewBuilder.View.Clear();
            viewBuilder.View.BuiltAtStep = -1;
        }
        _track?.Reset();
        ResetEffects();
        Director.Reset();
        ResetVerification();
        LastPlayerStep = -1;
        // Everything is emitted so as to be delivered at step 0: the session reads the cars at their spawn when its Reset returns.
        long step = -Connection.LatencySteps;
        if (ai is not null)
        {
            for (int i = 0; i < ai.Count; i++) Director.Join(Connection, new ParticipantId((byte)(i + 1)), step);
            ai.PostDescriptions(Connection, step);
            ai.PostStates(Connection, step);
        }
    }

    public void Republish()
    {
        _acceptContacts = false;
        Connection.Drain(long.MaxValue, this);
        ai?.ForgetSampleLag();
        ResetEffects();
        ai?.PostStates(Connection, -Connection.LatencySteps);
    }

    // A human is the participant 0 or an identifier above the AI (1 to N): any other identifier is not one.
    private bool IsHuman(ParticipantId car) => car.Value < ParticipantId.MaxParticipants && (car.Value == 0 || car.Value > (ai?.Count ?? 0));

    // A human introduces itself with its description: the director registers it once, and every client receives the description. A human who arrived
    // during the race (contrat-participants.md, section 3) is introduced at its first state instead: it is invisible until then.
    public void OnCarDescription(in CarDescriptionMessage message)
    {
        int id = message.Car.Value;
        if (!Accept(message.Header.From, message.Car, out ParticipantId from) || !IsHuman(message.Car)) return;
        _description[id] = message;
        _hasDescription[id] = true;
        ai?.ViewBuilder?.SetExtent(id, message.Description);
        if (_late[id]) return;
        if (!_introduced[id])
        {
            _introduced[id] = true;
            Director.Join(Connection, message.Car, _step, human: true);
        }
        Connection.Post(message with { Header = new MessageHeader(from, ParticipantId.Broadcast, message.Header.EmitStep, 0, 0) });
    }

    // The first state of a human who arrived during the race: it joins the director, everyone receives its description, and it has no contact for a few seconds.
    private void IntroduceLate(int id, ParticipantId from)
    {
        _late[id] = false;
        _introduced[id] = true;
        Director.Join(Connection, new ParticipantId((byte)id), _step, human: true, late: true);
        CarDescriptionMessage description = _description[id];
        Connection.Post(description with { Header = new MessageHeader(from, ParticipantId.Broadcast, description.Header.EmitStep, 0, 0) });
        long until = _step + (long)PhysicsSession.GhostSeconds * Hz;
        _ghostUntil[id] = until;
        Connection.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, _step, 0, 0), RaceEventKind.Ghosted, new ParticipantId((byte)id), (int)until));
    }

    // The state of a human is observed by the director; one that introduced itself is relayed to everyone with the step of its emission.
    public void OnCarState(in CarStateMessage message)
    {
        int id = message.Car.Value;
        if (!Accept(message.Header.From, message.Car, out ParticipantId from) || !IsHuman(message.Car)) return;
        if (_late[id])
        {
            if (!_hasDescription[id]) return;
            IntroduceLate(id, from);
        }
        if (_plausibility is not null && !CheckPlausible(id, in message)) return;
        if (id == 0) LastPlayerStep = message.Header.EmitStep;
        _position[id] = new Vector2(message.State.PositionMeters.X, message.State.PositionMeters.Y);
        _speed[id] = message.State.LinearVelocityMps.Length();
        _offRoad[id] = message.Appearance.OffRoadShare01;
        _seen[id] = true;
        _state[id] = message;
        _hasState[id] = true;
        KeepState(id, in message);
        if (_introduced[id])
            Connection.Post(message with { Header = new MessageHeader(from, ParticipantId.Broadcast, message.Header.EmitStep, 0, 0) });
    }

    // A state that breaks a rule is counted: three in 10 s warn the human (and penalise it during the race), ten exclude it. False when it is excluded.
    private bool CheckPlausible(int id, in CarStateMessage message)
    {
        Director.Verify(id);
        Plausibility plausibility = _plausibility!;
        // The emission step is chosen by the client: out of [server step - 2 s ; server step + latency + 0.1 s] the state is dropped and counted.
        if (!plausibility.EmitStepInBounds(message.Header.EmitStep, _step, Connection.LatencySteps))
            return Sanction(id, plausibility.Reject(id, PlausibilityViolation.EmitStep, _step), false);
        if (plausibility.IsStale(id, message.Header.EmitStep)) return false;
        PlausibilitySanction sanction = plausibility.Check(id, message.Header.EmitStep, message.State.PositionMeters, message.State.LinearVelocityMps, _step, out PlausibilityViolation violation);
        if ((violation & PlausibilityViolation.Teleport) != 0) Director.VoidLap(id);
        return Sanction(id, sanction, true);
    }

    // The follow-up of a violation: a warning (and a penalty during the race), or the exclusion. Returns whether the state is kept.
    private bool Sanction(int id, PlausibilitySanction sanction, bool keep)
    {
        switch (sanction)
        {
            case PlausibilitySanction.Warning:
                Director.AddWarning(id);
                if (Director.IsRacing) Director.AddPenaltyMs(id, RaceTracker.PenaltyMsPerOffence);
                Connection.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, _step, 0, 0), RaceEventKind.Warning, new ParticipantId((byte)id), 100 + _plausibility!.Violations(id)));
                break;
            case PlausibilitySanction.Exclusion:
                _excluded[id] = true;
                Depart(id, 1);
                return false;
        }
        return keep;
    }

    // The impulses still in flight when the attempt restarts or the state is restored are stale: the drains of Reset and Republish drop them.
    // Between two humans the server only relays: the target applies the impulse of the resolver (contrat-contacts.md, section 1).
    public void OnContact(in ContactMessage message)
    {
        if (!Accept(message.Header.From, message.Resolver, out ParticipantId from) || !_acceptContacts) return;
        if (IsGhosted(from) || IsGhosted(message.Target) || HasLeft(message.Target)) return;
        if (IsHuman(message.Target))
        {
            Connection.Post(message with { Header = message.Header with { From = from, To = Route(message.Target) } });
            // The excuse exists only for a contact the server relayed (it targets that human); the resolver is involved too.
            if (_plausibility is { } relayed) { relayed.ContactRelayed(message.Target.Value, _step); relayed.ContactRelayed(from.Value, _step); }
            return;
        }
        if (ai is null) return;
        // An impulse from a human to an AI is bounded by the mass and inertia of the target (|J| <= m * 30 m/s, |dL| <= I * 30 rad/s).
        if (!ai.ImpulseWithinBounds(in message))
        {
            if (_plausibility is { } rejected) Sanction(from.Value, rejected.Reject(from.Value, PlausibilityViolation.Impulse, _step), false);
            return;
        }
        if (ai.ApplyContact(in message, _step, _ledger) && _plausibility is { } applied) applied.ContactRelayed(from.Value, _step);
    }

    public void OnTrackEffects(in TrackEffectsMessage message) { }

    // The journals of a client are applied to the track of the server and relayed to everyone (the clients ignore their own). A JoinRequest is the handshake.
    public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        if (message.Kind == PayloadKind.JoinRequest) { OnJoinRequest(message.Header.From, payload); return; }
        if (!Accept(message.Header.From, null, out ParticipantId from)) return;
        if (message.Kind is PayloadKind.ReplayChunk or PayloadKind.ReplayDone)
        {
            if (IsHuman(from)) OnReplayPayload(in message, payload, from);
            return;
        }
        if (_track is not { } track || !_acceptContacts || message.Kind != PayloadKind.TrackJournals || !IsHuman(from)) return;
        // Only the journals of the car of the connection are applied and relayed: another car's blocks (an AI's, another human's) or a malformed message are dropped.
        switch (TrackJournalReader.Inspect(payload, from.Value))
        {
            case JournalCheck.Malformed: MalformedPayloads++; return;
            case JournalCheck.ForeignCar: Spoofed++; return;
        }
        track.ApplyJournals(from, _step, payload);
        Connection.Post(message with { Header = new MessageHeader(from, ParticipantId.Broadcast, message.Header.EmitStep, 0, 0) }, payload);
    }

    // The acknowledgement of a contact goes from the target to the resolver it names.
    public void OnRaceEvent(in RaceEventMessage message)
    {
        if (!Accept(message.Header.From, null, out ParticipantId from)) return;
        if (_acceptContacts && message.Kind == RaceEventKind.ContactApplied && IsHuman(message.Subject) && !HasLeft(message.Subject))
            Connection.Post(message with { Header = message.Header with { From = from, To = Route(message.Subject) } });
    }

    // The clock of a client: the Ping is answered at once with the current step of the server.
    public void OnClock(in ClockMessage message)
    {
        if (Accept(message.Header.From, null, out _) && message.Kind == ClockKind.Ping) Connection.Post(ClockSync.Reply(in message, _step));
    }

    public void Dispose()
    {
        DisposeVerification();
        ai?.Dispose();
    }
}
