using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>
/// Tient le <see cref="RaceStatus"/> de la session : copie la table de classement reçue puis rend son créneau au pool du serveur, et note
/// les événements du joueur (participant 0). Aucune allocation.
/// </summary>
public sealed class RaceStatusTracker
{
    private RaceStatus _status = RaceStatus.Initial;

    /// <summary>Pool des créneaux du serveur ; null sans serveur local.</summary>
    internal Func<StandingsPool?>? PoolSource { get; set; }

    /// <summary>Vrai pendant que les messages en vol sont périmés (redémarrage, instantané restauré) : ils sont rendus sans copie.</summary>
    internal bool Discard { get; set; }

    public RaceStatus Status => _status;

    /// <summary>Remet l'état de départ : <see cref="RaceStatus.Active"/> faux.</summary>
    public void Reset() => _status = RaceStatus.Initial;

    public void OnStandings(in StandingsMessage message) => OnStandings(in message, PoolSource?.Invoke());

    internal void OnStandings(in StandingsMessage message, StandingsPool? pool)
    {
        if (pool is null || (uint)message.Slot >= (uint)pool.Count) return;
        if (!Discard) Apply(pool[message.Slot]);
        pool.Return(message.Slot);
    }

    private readonly StandingsTable _copy = new();

    /// <summary>Classement sérialisé du serveur (mode réseau) : relu dans la copie propre du tracker, puis appliqué comme un créneau du pool.</summary>
    public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        if (message.Kind != PayloadKind.Standings || Discard) return;
        PayloadReader reader = new(payload);
        _copy.Read(ref reader);
        Apply(_copy);
    }

    private void Apply(StandingsTable table)
    {
        ref RaceStatus s = ref _status;
        s.Active = true;
        s.Phase = table.Phase;
        s.LightsOn = table.LightsOn;
        s.LocalFlags = table.LocalFlags;
        s.TotalLaps = table.TotalLaps;
        s.Count = table.Count;
        s.Step = table.Step;
        s.ChequeredStep = table.ChequeredStep;
        s.Entries = default;
        ReadOnlySpan<StandingsEntry> source = table.Entries;
        Span<StandingsEntry> target = s.Entries;
        source[..Math.Min((int)table.Count, source.Length)].CopyTo(target);
    }

    public void OnRaceEvent(in RaceEventMessage message)
    {
        if (Discard) return;
        long step = message.Header.EmitStep;
        if (message.Kind == RaceEventKind.LightsOut) { _status.GreenStep = step; return; }
        if (message.Subject.Value != 0) return;
        switch (message.Kind)
        {
            case RaceEventKind.Warning: _status.LastWarningStep = step; break;
            case RaceEventKind.FalseStart: _status.LastPenaltyStep = step; _status.LastPenaltyKind = 1; break;
            case RaceEventKind.TrackLimitsPenalty: _status.LastPenaltyStep = step; _status.LastPenaltyKind = 2; break;
            case RaceEventKind.Finished: _status.PlayerFinishOrder = (byte)Math.Clamp(message.Value, 0, 255); break;
        }
    }
}
