namespace RacingGame.Race.Protocol;

/// <summary>
/// Messages lus pendant la poignée de main, avant que la session n'existe : conservés pour le premier <see cref="IRaceConnection.Drain"/> de la session (descriptions et états des
/// voitures présentes, que le serveur envoie juste après l'acceptation). Pas de contrainte de temps réel : sert une fois, à la composition.
/// </summary>
internal sealed class BufferedMessages : IRaceMessageSink
{
    private readonly List<Action<IRaceMessageSink, long>> _items = [];

    public int Count => _items.Count;

    private static MessageHeader At(MessageHeader header, long step) => header with { DeliverAtStep = step };

    public void OnCarDescription(in CarDescriptionMessage message) { CarDescriptionMessage m = message; _items.Add((sink, step) => { CarDescriptionMessage x = m with { Header = At(m.Header, step) }; sink.OnCarDescription(in x); }); }
    public void OnCarState(in CarStateMessage message) { CarStateMessage m = message; _items.Add((sink, step) => { CarStateMessage x = m with { Header = At(m.Header, step) }; sink.OnCarState(in x); }); }
    public void OnContact(in ContactMessage message) { ContactMessage m = message; _items.Add((sink, step) => { ContactMessage x = m with { Header = At(m.Header, step) }; sink.OnContact(in x); }); }
    public void OnTrackEffects(in TrackEffectsMessage message) { TrackEffectsMessage m = message; _items.Add((sink, step) => { TrackEffectsMessage x = m with { Header = At(m.Header, step) }; sink.OnTrackEffects(in x); }); }
    public void OnRaceEvent(in RaceEventMessage message) { RaceEventMessage m = message; _items.Add((sink, step) => { RaceEventMessage x = m with { Header = At(m.Header, step) }; sink.OnRaceEvent(in x); }); }
    public void OnStandings(in StandingsMessage message) { StandingsMessage m = message; _items.Add((sink, step) => { StandingsMessage x = m with { Header = At(m.Header, step) }; sink.OnStandings(in x); }); }
    public void OnClock(in ClockMessage message) { ClockMessage m = message; _items.Add((sink, step) => { ClockMessage x = m with { Header = At(m.Header, step) }; sink.OnClock(in x); }); }

    public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        PayloadMessage m = message;
        byte[] bytes = payload.ToArray();
        _items.Add((sink, step) => { PayloadMessage x = m with { Header = At(m.Header, step) }; sink.OnPayload(in x, bytes); });
    }

    /// <summary>Livre tout au <paramref name="sink"/> comme s'il arrivait au pas <paramref name="step"/>, dans l'ordre de lecture, puis vide.</summary>
    public int Flush(IRaceMessageSink sink, long step)
    {
        int count = _items.Count;
        for (int i = 0; i < count; i++) _items[i](sink, step);
        _items.Clear();
        return count;
    }
}
