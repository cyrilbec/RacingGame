using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>
/// Serveur local sous conditions réseau simulées (contrat-prediction.md, section 5) : enveloppe un <see cref="RaceServer"/> dont la connexion passe
/// par un <see cref="SimulatedNetwork"/>, et règle l'horloge commune du transport sur le pas de la session. Interfaces de <see cref="RaceServer"/> côté session.
/// </summary>
public sealed class SimulatedLocalServer : ILocalCarServer, IDisposable
{
    private readonly RaceServer _inner;
    private readonly SimulatedNetwork _network;
    private readonly ManualClock _clock;
    private readonly int _rateHz;

    public SimulatedLocalServer(RaceServer inner, SimulatedNetwork network, ManualClock clock, int rateHz)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _rateHz = rateHz;
    }

    public RaceServer Inner => _inner;

    public SimulatedNetwork Network => _network;

    public CarWorld? World => _inner.World;

    public TrackEffectsPool? TrackEffects => _inner.TrackEffects;

    public StandingsPool? Standings => _inner.Standings;

    public void UseLedger(ContactLedger ledger) => _inner.UseLedger(ledger);

    /// <summary>Horloge en microsecondes du début du pas <paramref name="step"/>.</summary>
    private long Micros(long step) => step * 1_000_000L / _rateHz;

    public void AdvanceStep(long step)
    {
        _clock.NowMicros = Micros(step);
        _network.Bypass = false;
        _inner.AdvanceStep(step);
        _clock.NowMicros = Micros(step + 1);
    }

    // La session lit les voitures sur la grille dès son Reset : le transport livre tout, sans délai, jusqu'au prochain pas.
    public void Reset(long attempt)
    {
        _network.Bypass = true;
        _inner.Reset(attempt);
    }

    public void Republish()
    {
        _network.Bypass = true;
        _inner.Republish();
    }

    public void Dispose() => _inner.Dispose();
}
