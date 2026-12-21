using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>
/// The cars simulated elsewhere, as the session sees them: 31 slots allocated once, given by increasing identifier without the local one
/// (<c>Value - 1</c> for the participant 0, the solo and the first human). Each holds
/// the ghost body (<see cref="RemoteCarBody"/>), the last published state and a presence flag. It is the sink of the messages drained from the
/// connection; <see cref="Fill"/> publishes the last states without prediction.
/// </summary>
public sealed class RemoteCarSet : IRaceMessageSink
{
    private readonly RemoteCarBody?[] _bodies = new RemoteCarBody?[CarWorld.MaxCars];
    private readonly OpponentState[] _states = new OpponentState[CarWorld.MaxCars];
    private readonly bool[] _present = new bool[CarWorld.MaxCars];
    private readonly bool[] _human = new bool[CarWorld.MaxCars];
    private readonly System.Numerics.Vector3[] _angular = new System.Numerics.Vector3[CarWorld.MaxCars];
    private readonly long[] _lag = new long[CarWorld.MaxCars];
    private readonly SimulationRate _rate;
    // Identifier -> slot (-1: the local car or an identifier outside the participants), 32 entries.
    private readonly int[] _slotOfId = new int[ParticipantId.MaxParticipants];
    private readonly ParticipantId _local;
    private readonly bool _predict;
    private int _count;

    /// <param name="predict">True under simulated network conditions: the ghosts extrapolate with a <see cref="RemoteCarPredictor"/> and <see cref="Fill"/> publishes their smoothed display pose.</param>
    public RemoteCarSet(SimulationRate rate, ParticipantId local = default, bool predict = false)
    {
        _rate = rate;
        _local = local;
        _predict = predict;
        for (int id = 0; id < _slotOfId.Length; id++) _slotOfId[id] = id == local.Value ? -1 : id < local.Value ? id : id - 1;
    }

    /// <summary>Slot of a participant, -1 for the local car (ignored) and for an identifier that is not a participant.</summary>
    public int SlotOf(ParticipantId id) => id.Value < _slotOfId.Length ? _slotOfId[id.Value] : -1;

    /// <summary>Identifier of the participant held by a slot.</summary>
    public ParticipantId IdOf(int slot) => new((byte)(slot < _local.Value ? slot : slot + 1));

    /// <summary>Number of published cars: the highest present slot + 1 (identifiers are consecutive).</summary>
    public int Count => _count;

    /// <summary>True for a slot announced as a human (the <c>Joined</c> event of the server carries <c>Value = 1</c>): its contacts with the player have one resolver.</summary>
    public bool IsHuman(int slot) => (uint)slot < (uint)_human.Length && _human[slot];

    public bool IsPresent(int slot) => (uint)slot < (uint)_present.Length && _present[slot];

    /// <summary>Last received state of a slot (valid when <see cref="IsPresent"/>) and its angular velocity.</summary>
    public OpponentState StateOf(int slot) => _states[slot];

    public System.Numerics.Vector3 AngularVelocityOf(int slot) => _angular[slot];

    /// <summary>Steps between the last received state of a slot and the step of its emission: the car did not step at the emission step (see <see cref="CarStateMessage.SampleLagSteps"/>).</summary>
    public long LagOf(int slot) => _lag[slot];

    /// <summary>Where the descriptions of the cars are noted for a hybrid replay; null: ignored.</summary>
    internal RacingGame.Session.Replay.HybridReplayRecorder? Hybrid { get; set; }

    /// <summary>Drops the impulses in flight of every ghost: the cars they were sent to were restored, or the messages dropped.</summary>
    internal void ClearInFlight()
    {
        for (int i = 0; i < _bodies.Length; i++) _bodies[i]?.ClearInFlight();
    }

    public RemoteCarBody? Body(int slot) => (uint)slot < (uint)_bodies.Length ? _bodies[slot] : null;

    /// <summary>
    /// Writes the state of each present car, in slot order: the last received one, or, for a predicted ghost, the same with the pose shown
    /// (prediction plus smoothed correction) and the predicted velocity.
    /// </summary>
    public void Fill(Span<OpponentState> destination)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_predict && _present[i] && _bodies[i] is { HasDisplay: true } body)
                destination[i] = _states[i] with { PositionMeters = body.DisplayReferencePositionMeters, Orientation = body.DisplayOrientation, LinearVelocityMps = body.PredictedReferenceVelocityMps };
            else destination[i] = _states[i];
        }
    }

    public void OnCarDescription(in CarDescriptionMessage message)
    {
        int slot = SlotOf(message.Car);
        if (slot < 0) return;
        _bodies[slot] = new RemoteCarBody(message.Description, _rate, _predict);
        CarDescription description = message.Description;
        Hybrid?.NoteDescription(message.Car.Value, in description);
        Mark(slot);
    }

    public void OnCarState(in CarStateMessage message)
    {
        int slot = SlotOf(message.Car);
        if (slot < 0) return;
        _states[slot] = RaceStateCodec.ToOpponentState(in message);
        _angular[slot] = message.State.AngularVelocityRadPerSec;
        _lag[slot] = message.SampleLagSteps;
        if (_window is not null) PushReplaySample(slot, in message);
        else _bodies[slot]?.SetSample(message.Header.EmitStep - message.SampleLagSteps, message.State, message.AppliedContactSequence, message.Controls.SteerRoadWheelRad);
        Mark(slot);
    }

    // ---- Replay mode: the states come from a recording (ReplayRaceConnection), two samples per car around the step, interpolated at each step.
    private ReplayWindow[]? _window;

    private struct ReplayWindow
    {
        public long Step0, Step1;
        public OpponentState A, B;
        public System.Numerics.Vector3 AngularA, AngularB;
        public bool HasSample;
    }

    /// <summary>True when the states delivered are samples of a recording, interpolated by <see cref="InterpolateTo"/>.</summary>
    internal bool ReplayMode
    {
        get => _window is not null;
        set => _window = value ? _window ?? new ReplayWindow[CarWorld.MaxCars] : null;
    }

    /// <summary>Restart of the replay: no car is present until the connection delivers them again.</summary>
    internal void ResetReplay()
    {
        if (_window is null) return;
        Array.Clear(_window);
        Array.Clear(_present);
        Array.Clear(_bodies);
        _count = 0;
    }

    private void PushReplaySample(int slot, in CarStateMessage message)
    {
        ref ReplayWindow w = ref _window![slot];
        OpponentState state = _states[slot];
        long step = message.Header.EmitStep;
        if (w.HasSample)
        {
            w.A = w.B; w.AngularA = w.AngularB; w.Step0 = w.Step1;
        }
        w.B = state; w.AngularB = message.State.AngularVelocityRadPerSec; w.Step1 = step;
        if (!w.HasSample)
        {
            w.A = w.B; w.AngularA = w.AngularB; w.Step0 = w.Step1;
            w.HasSample = true;
        }
        _bodies[slot]?.PushReplaySample(step, message.State);
    }

    /// <summary>Replay mode: the state of every present car at the end of <paramref name="step"/> (pose by Hermite and Slerp, the other fields linearly).</summary>
    internal void InterpolateTo(long step)
    {
        if (_window is null) return;
        for (int slot = 0; slot < _count; slot++)
        {
            if (!_present[slot]) continue;
            ref ReplayWindow w = ref _window[slot];
            if (!w.HasSample) continue;
            long span = w.Step1 - w.Step0;
            float t = span <= 0 ? 1f : Math.Clamp((step - w.Step0) / (float)span, 0f, 1f);
            ref readonly OpponentState a = ref w.A;
            ref readonly OpponentState b = ref w.B;
            System.Numerics.Vector3 position, linear;
            System.Numerics.Quaternion orientation;
            if (_bodies[slot] is { } body)
            {
                body.InterpolateTo(step);
                position = body.ReferencePositionMeters;
                orientation = body.Orientation;
            }
            else
            {
                position = System.Numerics.Vector3.Lerp(a.PositionMeters, b.PositionMeters, t);
                orientation = System.Numerics.Quaternion.Slerp(a.Orientation, b.Orientation, t);
            }
            linear = System.Numerics.Vector3.Lerp(a.LinearVelocityMps, b.LinearVelocityMps, t);
            DamageZoneValues crush = default;
            for (int zone = 0; zone < DamageZoneValues.Length; zone++) crush[zone] = float.Lerp(a.CrushMeters[zone], b.CrushMeters[zone], t);
            ref readonly OpponentState nearest = ref (t < .5f ? ref a : ref b);
            _states[slot] = new OpponentState(position, orientation, linear,
                System.Numerics.Vector4.Lerp(a.WheelSpeedsRadPerSec, b.WheelSpeedsRadPerSec, t),
                System.Numerics.Vector4.Lerp(a.WheelSteerRad, b.WheelSteerRad, t),
                System.Numerics.Vector4.Lerp(a.SuspensionMeters, b.SuspensionMeters, t))
            {
                WaterSprayKgPerS = System.Numerics.Vector4.Lerp(a.WaterSprayKgPerS, b.WaterSprayKgPerS, t),
                WaterDepthMeters = System.Numerics.Vector4.Lerp(a.WaterDepthMeters, b.WaterDepthMeters, t),
                OffRoadShare01 = float.Lerp(a.OffRoadShare01, b.OffRoadShare01, t),
                WetTarmac = nearest.WetTarmac, BrakeLightOn = nearest.BrakeLightOn, CrushMeters = crush,
                BrokenWheelMask = nearest.BrokenWheelMask, SplitterDetached = nearest.SplitterDetached, WingDetached = nearest.WingDetached,
            };
            _angular[slot] = System.Numerics.Vector3.Lerp(w.AngularA, w.AngularB, t);
        }
    }

    /// <summary>Receives the contact impulses the server relays to the player (a human target); null: they are ignored.</summary>
    internal delegate void ContactReceiver(in ContactMessage message);

    internal ContactReceiver? Contacts { get; set; }

    public void OnContact(in ContactMessage message) => Contacts?.Invoke(in message);

    /// <summary>Where the track effects delivered by the server go; null: they are ignored.</summary>
    internal TrackEffectsApplier? Effects { get; set; }

    public void OnTrackEffects(in TrackEffectsMessage message) => Effects?.Apply(in message);

    /// <summary>Where the standings and the events of the race go; null: they are ignored.</summary>
    internal RaceStatusTracker? Race { get; set; }

    public void OnStandings(in StandingsMessage message) => Race?.OnStandings(in message);

    public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        Race?.OnPayload(in message, payload);
        Effects?.OnPayload(in message, payload);
    }

    // Cars that arrived during the race: no contact until this step (in local steps), per slot, and for the local car.
    private readonly long[] _ghostUntil = new long[CarWorld.MaxCars];

    /// <summary>End step of the window without contact of the local car, <see cref="long.MinValue"/> when none was announced.</summary>
    public long LocalGhostUntil { get; private set; } = long.MinValue;

    /// <summary>True while the car of the slot has no contact at <paramref name="step"/>.</summary>
    public bool IsGhosted(int slot, long step) => (uint)slot < (uint)_ghostUntil.Length && step < _ghostUntil[slot];

    /// <summary>True once the server announced the arrival of the local car (<see cref="RaceEventKind.Finished"/>): the client then sends its replay.</summary>
    public bool LocalFinished { get; internal set; }

    public void OnRaceEvent(in RaceEventMessage message)
    {
        Race?.OnRaceEvent(in message);
        if (message.Kind == RaceEventKind.Finished && message.Subject == _local) LocalFinished = true;
        if (message.Kind == RaceEventKind.Ghosted)
        {
            if (SlotOf(message.Subject) is var ghost and >= 0) _ghostUntil[ghost] = Math.Max(_ghostUntil[ghost], message.Value);
            else if (message.Subject == _local) LocalGhostUntil = Math.Max(LocalGhostUntil, message.Value);
        }
        if (message.Kind == RaceEventKind.Joined && SlotOf(message.Subject) is var joined and >= 0) _human[joined] = message.Value == 1;
        if (message.Kind == RaceEventKind.ContactApplied && SlotOf(message.Header.From) is var target and >= 0)
            _bodies[target]?.Acknowledge((uint)message.Value, message.Header.EmitStep);
        if (message.Kind == RaceEventKind.Left && SlotOf(message.Subject) is var slot and >= 0)
        {
            _present[slot] = false;
            RecountFrom(_count);
        }
    }

    private void Mark(int slot)
    {
        _present[slot] = true;
        if (slot >= _count) _count = slot + 1;
    }

    private void RecountFrom(int count)
    {
        while (count > 0 && !_present[count - 1]) count--;
        _count = count;
    }
}

/// <summary>Serveur local de la session : avance dans son thread et possède le monde des voitures simulées côté serveur.</summary>
public interface ILocalCarServer : ILocalRaceServer
{
    /// <summary>Monde des voitures simulées par le serveur, null sans adversaire.</summary>
    CarWorld? World { get; }

    /// <summary>Remet le serveur au départ de la tentative <paramref name="attempt"/> : vide ses files et publie l'état initial des voitures.</summary>
    void Reset(long attempt);

    /// <summary>Donne au serveur le registre des impulsions échangées avec le joueur.</summary>
    void UseLedger(ContactLedger ledger);

    /// <summary>Emplacements des effets de piste du serveur, null sans eau ni gomme partagées ni voiture.</summary>
    TrackEffectsPool? TrackEffects { get; }

    /// <summary>Emplacements des classements du directeur, null en partie libre ou sans directeur.</summary>
    StandingsPool? Standings { get; }

    /// <summary>Republie l'état courant des voitures après une restauration d'instantané : les états en vol sont périmés.</summary>
    void Republish();

    /// <summary>
    /// Attend que le serveur ait fini le travail en cours. Un serveur qui tourne dans son propre thread (pipeline du monde des IA) l'implémente ; la session
    /// l'appelle avant toute remise à zéro ou republication, qui touchent ses files et son registre des contacts.
    /// </summary>
    void WaitIdle() { }
}
