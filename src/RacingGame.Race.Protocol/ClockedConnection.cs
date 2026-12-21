namespace RacingGame.Race.Protocol;

/// <summary>
/// Décorateur d'une connexion de client : pose le Ping de l'horloge, décale les pas de <see cref="ClockSync.StepOffset"/> à l'envoi
/// et à la réception, et retient états et contacts tant que la synchronisation initiale n'est pas faite. La session n'y voit que des
/// pas locaux (contrat-transport.md, section 5). Un seul thread ; aucune allocation.
/// </summary>
public sealed class ClockedConnection(IRaceConnection inner, ClockSync sync) : IRaceConnection, IRaceMessageSink
{
    private IRaceMessageSink? _sink;
    private long _localStep, _lastPingStep;

    public ClockSync Sync { get; } = sync;
    public ParticipantId Local => inner.Local;
    public int LatencySteps => inner.LatencySteps;
    public long Dropped => inner.Dropped;

    /// <summary>États et contacts de la session retenus avant la synchronisation.</summary>
    public long Held { get; private set; }

    /// <summary>La session recommence ses pas locaux (reconnexion) : l'horloge se resynchronise.</summary>
    public void Restart()
    {
        Sync.Reset();
        _localStep = 0;
        _lastPingStep = 0;
    }

    private long Shift => Sync.StepOffset;

    private MessageHeader Out(MessageHeader h) => h with { EmitStep = h.EmitStep + Shift };

    public void Post(in CarDescriptionMessage message)
    {
        CarDescriptionMessage copy = message with { Header = Out(message.Header) };
        inner.Post(in copy);
    }
    public void Post(in TrackEffectsMessage message)
    {
        TrackEffectsMessage copy = message with { Header = Out(message.Header), FlushStep = message.FlushStep + Shift };
        inner.Post(in copy);
    }
    public void Post(in RaceEventMessage message)
    {
        RaceEventMessage copy = message with { Header = Out(message.Header) };
        inner.Post(in copy);
    }
    public void Post(in StandingsMessage message) => inner.Post(in message);
    public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        PayloadMessage copy = message with { Header = Out(message.Header), Step = message.Step + Shift };
        inner.Post(in copy, payload);
    }
    public void Post(in ClockMessage message) => inner.Post(in message);

    public void Post(in CarStateMessage message)
    {
        if (!Sync.Synchronized) { Held++; return; }
        CarStateMessage copy = message with { Header = Out(message.Header) };
        inner.Post(in copy);
    }

    public void Post(in ContactMessage message)
    {
        if (!Sync.Synchronized) { Held++; return; }
        ContactMessage copy = message with { Header = Out(message.Header), ContactStep = message.ContactStep + Shift };
        inner.Post(in copy);
    }

    public int Drain(long step, IRaceMessageSink sink)
    {
        _sink = sink;
        if (step != long.MaxValue)
        {
            _localStep = step;
            if (step > 0 && step % Sync.PingIntervalSteps == 0 && step > _lastPingStep)
            {
                _lastPingStep = step;
                inner.Post(new ClockMessage(new MessageHeader(inner.Local, ParticipantId.Server, step, 0, 0), ClockKind.Ping, step, 0));
            }
        }
        return inner.Drain(step, this);
    }

    private MessageHeader In(MessageHeader h) => h with { EmitStep = h.EmitStep - Shift, DeliverAtStep = h.DeliverAtStep - Shift };

    public void OnCarDescription(in CarDescriptionMessage message)
    {
        CarDescriptionMessage copy = message with { Header = In(message.Header) };
        _sink!.OnCarDescription(in copy);
    }
    public void OnCarState(in CarStateMessage message)
    {
        CarStateMessage copy = message with { Header = In(message.Header) };
        _sink!.OnCarState(in copy);
    }
    public void OnContact(in ContactMessage message)
    {
        ContactMessage copy = message with { Header = In(message.Header), ContactStep = message.ContactStep - Shift };
        _sink!.OnContact(in copy);
    }
    public void OnTrackEffects(in TrackEffectsMessage message)
    {
        TrackEffectsMessage copy = message with { Header = In(message.Header), FlushStep = message.FlushStep - Shift };
        _sink!.OnTrackEffects(in copy);
    }
    public void OnRaceEvent(in RaceEventMessage message)
    {
        // Le pas de fin d'une voiture sans contact est un pas du serveur : la session le lit en pas locaux.
        RaceEventMessage copy = message with { Header = In(message.Header), Value = message.Kind == RaceEventKind.Ghosted ? (int)(message.Value - Shift) : message.Value };
        _sink!.OnRaceEvent(in copy);
    }
    public void OnStandings(in StandingsMessage message) => _sink!.OnStandings(in message);
    public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        PayloadMessage copy = message with { Header = In(message.Header), Step = message.Step - Shift };
        _sink!.OnPayload(in copy, payload);
    }

    public void OnClock(in ClockMessage message)
    {
        if (message.Kind == ClockKind.Pong) Sync.OnPong(message.ClientStep, message.ServerStep, _localStep);
        _sink!.OnClock(in message);
    }
}
