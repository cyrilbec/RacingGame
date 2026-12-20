using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>
/// Serveur local du mode réseau sans conditions simulées (contrat-pipeline.md, sections 1 et 3) : enveloppe un <see cref="RaceServer"/> dont la piste est la sienne
/// et dont les voitures ne sont connues de la session que par messages. Il n'expose pas son monde : la session n'y lit rien (sillage, vent, barrières
/// de pneus des voitures du serveur n'existent pas ici). Sans thread : c'est la référence synchrone du <see cref="PipelinedLocalServer"/>, avec la
/// même latence et le même transport.
/// </summary>
public class SeparateLocalServer : ILocalCarServer, IDisposable
{
    private protected readonly RaceServer InnerServer;

    public SeparateLocalServer(RaceServer inner) => InnerServer = inner ?? throw new ArgumentNullException(nameof(inner));

    public RaceServer Inner => InnerServer;

    /// <summary>Appelé après chaque pas du serveur, dans le thread qui l'exécute (banc et contrôles) ; nul : rien.</summary>
    public Action<long>? AfterStep { get; set; }

    /// <summary>Le monde des IA appartient au serveur : la session ne le voit pas.</summary>
    public CarWorld? World => null;

    public TrackEffectsPool? TrackEffects => InnerServer.TrackEffects;

    public StandingsPool? Standings => InnerServer.Standings;

    public void UseLedger(ContactLedger ledger) => InnerServer.UseLedger(ledger);

    public virtual void AdvanceStep(long step)
    {
        CarWorld? world = InnerServer.World;
        world?.BeginBatch();
        try { InnerServer.AdvanceStep(step); }
        finally { world?.EndBatch(); }
        AfterStep?.Invoke(step);
    }

    public virtual void Reset(long attempt) => InnerServer.Reset(attempt);

    public virtual void Republish() => InnerServer.Republish();

    public virtual void WaitIdle() { }

    public virtual void Dispose() => InnerServer.Dispose();
}
