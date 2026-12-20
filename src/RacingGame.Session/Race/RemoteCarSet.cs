using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>
/// The cars simulated elsewhere, as the session sees them: 31 slots allocated once and indexed by <c>ParticipantId.Value - 1</c>. Each holds
/// the ghost body (<see cref="RemoteCarBody"/>), the last published state and a presence flag. It is the sink of the messages drained from the
/// connection; <see cref="Fill"/> publishes the last states without prediction.
/// </summary>
public sealed class RemoteCarSet : IRaceMessageSink
{
    private readonly RemoteCarBody?[] _bodies = new RemoteCarBody?[CarWorld.MaxCars];
    private readonly OpponentState[] _states = new OpponentState[CarWorld.MaxCars];
    private readonly bool[] _present = new bool[CarWorld.MaxCars];
    private readonly System.Numerics.Vector3[] _angular = new System.Numerics.Vector3[CarWorld.MaxCars];
    private readonly SimulationRate _rate;
    private int _count;

    public RemoteCarSet(SimulationRate rate) => _rate = rate;

    /// <summary>Number of published cars: the highest present slot + 1 (identifiers are consecutive).</summary>
    public int Count => _count;

    public bool IsPresent(int slot) => (uint)slot < (uint)_present.Length && _present[slot];

    /// <summary>Last received state of a slot (valid when <see cref="IsPresent"/>) and its angular velocity.</summary>
    public OpponentState StateOf(int slot) => _states[slot];

    public System.Numerics.Vector3 AngularVelocityOf(int slot) => _angular[slot];

    /// <summary>Where the descriptions of the cars are noted for a hybrid replay; null: ignored.</summary>
    internal RacingGame.Session.Replay.HybridReplayRecorder? Hybrid { get; set; }

    public RemoteCarBody? Body(int slot) => (uint)slot < (uint)_bodies.Length ? _bodies[slot] : null;

    /// <summary>Writes the last received state of each present car, in slot order.</summary>
    public void Fill(Span<OpponentState> destination)
    {
        for (int i = 0; i < _count; i++) destination[i] = _states[i];
    }

    public void OnCarDescription(in CarDescriptionMessage message)
    {
        int slot = message.Car.Value - 1;
        if ((uint)slot >= (uint)_present.Length) return;
        _bodies[slot] = new RemoteCarBody(message.Description, _rate);
        CarDescription description = message.Description;
        Hybrid?.NoteDescription(message.Car.Value, in description);
        Mark(slot);
    }

    public void OnCarState(in CarStateMessage message)
    {
        int slot = message.Car.Value - 1;
        if ((uint)slot >= (uint)_present.Length) return;
        _states[slot] = RaceStateCodec.ToOpponentState(in message);
        _angular[slot] = message.State.AngularVelocityRadPerSec;
        _bodies[slot]?.SetSample(message.Header.EmitStep - message.SampleLagSteps, message.State, message.AppliedContactSequence);
        Mark(slot);
    }

    public void OnContact(in ContactMessage message) { }

    /// <summary>Where the track effects delivered by the server go; null: they are ignored.</summary>
    internal TrackEffectsApplier? Effects { get; set; }

    public void OnTrackEffects(in TrackEffectsMessage message) => Effects?.Apply(in message);

    public void OnRaceEvent(in RaceEventMessage message)
    {
        if (message.Kind == RaceEventKind.Left && (uint)(message.Subject.Value - 1) < (uint)_present.Length)
        {
            _present[message.Subject.Value - 1] = false;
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

    /// <summary>Republie l'état courant des voitures après une restauration d'instantané : les états en vol sont périmés.</summary>
    void Republish();
}
