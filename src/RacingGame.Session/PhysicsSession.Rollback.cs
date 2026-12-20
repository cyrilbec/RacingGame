using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;
using RacingGame.Session.Rollback;

namespace RacingGame.Session;

/// <summary>Rollback du joueur (plan 138, contrat-rollback.md) : historique, copie fantôme, corrections tardives du contact, immédiates ou étalées sur un thread de travail.</summary>
public sealed partial class PhysicsSession
{
    private PlayerRollback? _rollback;
    private PresentationSmoother? _smoother;
    private bool _torqueSwitchPending;
    private float _lastPublishedTorque;
    private HybridCorrectionEntry[] _replayCorrections = [];
    private int _replayCorrectionIndex;

    /// <summary>
    /// Compose le rollback du joueur : un historique de 0,5 s et la copie fantôme <paramref name="shadow"/> (même configuration que le solveur du joueur,
    /// <c>AdvancesTrackState = false</c>). Seulement avec des conditions réseau ; sans appel, les corrections tardives vont au présent.
    /// À appeler avant la boucle, après <see cref="ConfigureTireAmbient"/>.
    /// </summary>
    internal void ConfigureRollback(VehicleSimulator shadow)
    {
        if (solver is not VehicleSimulator player) throw new InvalidOperationException("Le rollback demande un VehicleSimulator.");
        _rollback = new PlayerRollback(player, shadow, Rate) { TireWeather = _tireWeather };
        _smoother = new PresentationSmoother(Rate.StepDeltaSeconds);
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
            _smoother = new PresentationSmoother(Rate.StepDeltaSeconds);
        }
        _rollback.Receive(in correction);
    }

    /// <summary>
    /// Vitesse linéaire du joueur à la fin du pas <paramref name="step"/>, telle que l'historique corrigé la porte (mesure et tests, entre deux pas, jamais pendant une course) :
    /// l'état du début du pas suivant est chargé dans le solveur, lu, puis l'état courant est rétabli. Faux si l'entrée n'est plus lisible.
    /// </summary>
    internal bool TryReadCorrectedVelocity(long step, out Vector3 velocity)
    {
        velocity = default;
        if (_rollback?.History is not { } history || solver is not VehicleSimulator player || !history.IsReadable(step + 1)) return false;
        byte[] current = new byte[player.StateSizeBytes];
        player.SaveState(current);
        player.LoadState(history.StateOf(step + 1));
        velocity = player.ReadSnapshot().LinearVelocityMps;
        player.LoadState(current);
        return true;
    }

    /// <summary>Vrai si l'historique et la copie fantôme sont composés.</summary>
    internal bool HasRollback => _rollback?.History is not null;

    internal long RollbackImmediate => _rollback?.Immediate ?? 0;
    internal long RollbackSpread => _rollback?.Spread ?? 0;
    internal long RollbackRestarts => _rollback?.Restarts ?? 0;
    internal long RollbackAtPresent => _rollback?.AtPresent ?? 0;
    internal long RollbackSwitches => _rollback?.Switches ?? 0;
    /// <summary>Un travail étalé du rollback est en cours (le banc cadence alors ses pas à la période, comme en temps réel).</summary>
    internal bool RollbackJobActive => _rollback?.JobActive ?? false;
    /// <summary>Bascules d'un rollback étalé, somme et maximum des pas entre la réception et la bascule (<c>k</c>).</summary>
    internal long RollbackSpreadSwitches => _rollback?.SpreadSwitches ?? 0;
    internal long RollbackLagSum => _rollback?.LagSum ?? 0;
    internal long RollbackLagMax => _rollback?.LagMax ?? 0;
    /// <summary>Le thread « Rollback shadow » tourne (faux après <see cref="Dispose"/>).</summary>
    internal bool RollbackWorkerAlive => _rollback?.WorkerAlive ?? false;

    // ---- lissage de la présentation, enregistrement et relecture des bascules (contrat-rollback.md, sections 6 et 7) ----

    /// <summary>Après le début de pas du rollback : si le joueur vient de basculer, la bascule est enregistrée dans le replay, la pose publiée reste continue et le couple suit.</summary>
    private void OnRollbackStep(long step)
    {
        PlayerRollback rollback = _rollback!;
        FlushAcknowledgements(rollback, step);
        if (rollback.LastSwitchStep != step) return;
        _hybrid?.PlayerCorrectionRecorded(step, rollback.History!.StateOf(step));
        VehicleState before = _playerStep.State;
        if (rollback.SwitchHasPose)
            _smoother!.OnPoseSwitch(before.PositionMeters, before.Orientation, rollback.SwitchPosition, rollback.SwitchOrientation);
        _torqueSwitchPending = true;
    }

    /// <summary>Le couple publié : le couple physique et le décalage de la rampe (échantillon instantané ; la moyenne de lot en découle).</summary>
    private SteeringTorqueSample SmoothTorque(in SteeringTorqueSample instant)
    {
        PhysicalSteeringTorqueNm = instant.SteeringWheelTorqueNm;
        SteeringTorqueSample published = instant;
        if (instant.IsValid)
        {
            if (_torqueSwitchPending) _smoother!.OnTorqueSwitch(_lastPublishedTorque, instant.SteeringWheelTorqueNm);
            float offset = _smoother!.TorqueOffsetNm;
            if (offset != 0f)
                published = instant with
                {
                    SteeringWheelTorqueNm = instant.SteeringWheelTorqueNm + offset,
                    LateralNm = instant.HasComponents ? instant.LateralNm + offset : instant.LateralNm
                };
        }
        _torqueSwitchPending = false;
        _lastPublishedTorque = published.SteeringWheelTorqueNm;
        return published;
    }

    /// <summary>Couple physique du dernier pas, sans le décalage du lissage (mesure et tests).</summary>
    internal float PhysicalSteeringTorqueNm { get; private set; }

    /// <summary>Couple instantané publié au dernier pas (physique et décalage), avant la moyenne de lot.</summary>
    internal float InstantPublishedTorqueNm => _lastPublishedTorque;

    /// <summary>Décalage de pose publié en ce moment (zéro sans rollback).</summary>
    internal Vector3 PublishedPoseShift => _smoother?.PoseShift ?? Vector3.Zero;

    /// <summary>Relecture : l'état du solveur que la bascule enregistrée a laissé au début du pas, chargé avant le pas.</summary>
    private void ReplayCorrection(long step)
    {
        HybridCorrectionEntry[] corrections = _replayCorrections;
        while (_replayCorrectionIndex < corrections.Length && corrections[_replayCorrectionIndex].Step <= step)
        {
            HybridCorrectionEntry entry = corrections[_replayCorrectionIndex++];
            if (entry.Step == step) (solver as VehicleSimulator)?.LoadState(entry.State);
        }
    }

    /// <summary>Rejoue les bascules enregistrées d'une course sans adversaire (avec adversaires, <see cref="ConfigureHybridReplay"/> les prend dans les données).</summary>
    internal void ConfigureCorrectionReplay(HybridCorrectionEntry[] corrections)
    {
        _replayCorrections = corrections ?? throw new ArgumentNullException(nameof(corrections));
        _replayCorrectionIndex = 0;
    }

    private void ResetRollbackPresentation()
    {
        _smoother?.Reset();
        _torqueSwitchPending = false;
        _lastPublishedTorque = 0f;
        _replayCorrectionIndex = 0;
    }
}
