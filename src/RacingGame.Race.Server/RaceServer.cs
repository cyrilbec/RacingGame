using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>
/// Racine de composition du serveur de course. Local : la session l'avance dans son thread, après le pas du joueur. À chaque pas il vide sa
/// file, avance le monde des IA et publie leurs états. Sans IA il avance aussi (contre-la-montre).
/// </summary>
public sealed class RaceServer(IRaceConnection endpoint, AiWorld? ai, RaceDirector director) : ILocalCarServer, IRaceMessageSink, IDisposable
{
    public IRaceConnection Connection { get; } = endpoint ?? throw new ArgumentNullException(nameof(endpoint));

    public CarWorld? World => ai?.World;

    public RaceDirector Director { get; } = director ?? throw new ArgumentNullException(nameof(director));

    /// <summary>Pas du dernier état reçu du joueur local.</summary>
    public long LastPlayerStep { get; private set; } = -1;

    public void AdvanceStep(long step)
    {
        Connection.Drain(step, this);
        ai?.Advance(step);
        Director.OnStep(Connection, step);
        ai?.PostStates(Connection, step);
    }

    public void Reset(long attempt)
    {
        Connection.Drain(long.MaxValue, this);
        ai?.Reset(attempt);
        Director.Reset();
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
        Connection.Drain(long.MaxValue, this);
        ai?.PostStates(Connection, -Connection.LatencySteps);
    }

    public void OnCarDescription(in CarDescriptionMessage message) { }

    public void OnCarState(in CarStateMessage message)
    {
        if (message.Car.Value == 0) LastPlayerStep = message.Header.EmitStep;
    }

    public void OnContact(in ContactMessage message) { }

    public void OnTrackEffects(in TrackEffectsMessage message) { }

    public void OnRaceEvent(in RaceEventMessage message) { }

    public void Dispose() => ai?.Dispose();
}
