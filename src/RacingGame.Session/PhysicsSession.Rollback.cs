using RacingGame.Physics;
using RacingGame.Session.Rollback;

namespace RacingGame.Session;

/// <summary>Rollback du joueur (plan 138, contrat-rollback.md) : historique, copie fantôme, corrections tardives du contact, immédiates ou étalées sur un thread de travail.</summary>
public sealed partial class PhysicsSession
{
    private PlayerRollback? _rollback;

    /// <summary>
    /// Compose le rollback du joueur : un historique de 0,5 s et la copie fantôme <paramref name="shadow"/> (même configuration que le solveur du joueur,
    /// <c>AdvancesTrackState = false</c>). Seulement avec des conditions réseau ; sans appel, les corrections tardives vont au présent.
    /// À appeler avant la boucle, après <see cref="ConfigureTireAmbient"/>.
    /// </summary>
    internal void ConfigureRollback(VehicleSimulator shadow)
    {
        if (solver is not VehicleSimulator player) throw new InvalidOperationException("Le rollback demande un VehicleSimulator.");
        _rollback = new PlayerRollback(player, shadow, Rate) { TireWeather = _tireWeather };
    }

    /// <summary>
    /// Une correction du contact du joueur, reçue au début du pas suivant (sur le thread de simulation ou entre deux pas). Immédiate si elle est assez
    /// récente, sinon étalée sur 10 pas au présent. Sans <see cref="VehicleSimulator"/>, sans effet.
    /// </summary>
    internal void InjectLateCorrection(in ContactCorrection correction)
    {
        if (_rollback is null)
        {
            if (solver is not VehicleSimulator player) return;
            _rollback = new PlayerRollback(player, Rate) { TireWeather = _tireWeather };
        }
        _rollback.Receive(in correction);
    }

    /// <summary>Vrai si l'historique et la copie fantôme sont composés.</summary>
    internal bool HasRollback => _rollback?.History is not null;

    internal long RollbackImmediate => _rollback?.Immediate ?? 0;
    internal long RollbackSpread => _rollback?.Spread ?? 0;
    internal long RollbackRestarts => _rollback?.Restarts ?? 0;
    internal long RollbackAtPresent => _rollback?.AtPresent ?? 0;
    internal long RollbackSwitches => _rollback?.Switches ?? 0;
    /// <summary>Bascules d'un rollback étalé, somme et maximum des pas entre la réception et la bascule (<c>k</c>).</summary>
    internal long RollbackSpreadSwitches => _rollback?.SpreadSwitches ?? 0;
    internal long RollbackLagSum => _rollback?.LagSum ?? 0;
    internal long RollbackLagMax => _rollback?.LagMax ?? 0;
    /// <summary>Le thread « Rollback shadow » tourne (faux après <see cref="Dispose"/>).</summary>
    internal bool RollbackWorkerAlive => _rollback?.WorkerAlive ?? false;
}
