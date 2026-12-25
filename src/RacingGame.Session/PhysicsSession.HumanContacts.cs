using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using RacingGame.Session.Rollback;

namespace RacingGame.Session;

/// <summary>
/// Contacts entre deux humains (plan 138, contrat-contacts.md). Le plus petit identifiant résout : il applique sa part au pas même et poste celle de l'autre.
/// La cible applique sa propre détection comme provisoire (<see cref="ProvisionalContacts"/>), reçoit le définitif relayé par le serveur, le fait passer par
/// le rollback avec, de signe opposé, la part des provisoires de la même paire à moins de <c>W</c> pas qu'il remplace, puis accuse réception
/// (<see cref="RaceEventKind.ContactApplied"/>). Ce qui reste de ces provisoires sort quand le résolveur se tait : la cible a alors appliqué exactement les définitifs.
/// </summary>
public sealed partial class PhysicsSession
{
    private const int AckCapacity = 16;

    private struct PendingAck { public byte Resolver; public uint Sequence; }

    // The definitives of one resolver that arrived in a burst: a contact lasts many steps and sends one impulse each, more than a rollback can take one by one.
    // Neighbouring steps share a cluster (dated at its mean step weighted by the impulses: the first moment is kept), at most MaxClusters per burst.
    private struct HeldGroup
    {
        public bool Open;
        public long FirstArrival, LastArrival, First, Last;
        public int Clusters;
        public uint MaxSequence;
        public double DeltaVSum;
    }

    // The steps covered by the definitives of one resolver since its last silence: what is left of the provisionals there leaves at the next one.
    private struct Exchange { public bool Open; public long First, Last, Applied; }

    private struct HeldCluster
    {
        public long First, Last;
        public double Weight, WeightedStep;
        public Vector3 DeltaV, DeltaW, Shift;
    }

    private const int MaxClusters = 4;

    private readonly ProvisionalContacts _provisional = new();
    private readonly Exchange[] _exchanges = new Exchange[ParticipantId.MaxParticipants];
    private readonly ContactCorrection[] _removals = new ContactCorrection[MaxClusters];
    private readonly PendingAck[] _acks = new PendingAck[AckCapacity];
    private readonly HeldGroup[] _held = new HeldGroup[ParticipantId.MaxParticipants];
    private readonly HeldCluster[] _heldClusters = new HeldCluster[ParticipantId.MaxParticipants * MaxClusters];
    private int _ackCount;
    private long _lastAtPresent;
    private Quaternion[] _orientations = [];
    private long[] _orientationSteps = [];

    /// <summary>Provisoires appliqués par la cible, remplacés par un définitif, jamais confirmés, écrasés faute de place.</summary>
    internal long ProvisionalRecorded => _provisional.Recorded;
    internal long ProvisionalReplaced => _provisional.Replaced;
    internal long ProvisionalUnconfirmed => _provisional.Unconfirmed;
    internal long ProvisionalOverflow => _provisional.Overflow;
    /// <summary>Définitifs reçus du résolveur (cette session est la cible) et paquets envoyés au rollback.</summary>
    internal long DefinitiveReceived { get; private set; }
    internal long DefinitiveBatches { get; private set; }
    /// <summary>Accusés <see cref="RaceEventKind.ContactApplied"/> postés.</summary>
    internal long AcknowledgementsPosted { get; private set; }

    // The provisional of the target and the definitive of the resolver are the same contact when their steps are this close: the detections differ by the clock error
    // (a few steps) and by the prediction of the other car. Wider, an unrelated contact that only the target saw (a scrape after the hit) would be taken for the same.
    private int ProvisionalWindow => (int)Math.Round(.05 * Rate.FrequencyHz);
    // A burst is closed after 30 ms without a new impulse (the jitter of the link spreads the arrivals), or after 100 ms.
    private int HoldQuietSteps => Math.Max(2, Rate.FrequencyHz / 33);
    private int HoldMaxSteps => Rate.FrequencyHz / 20;
    // How long a definitive can still be on its way: the reliable stream stalls behind each retransmission (2,4 s for five of them on each hop under the reference
    // conditions). A provisional is matched by its contact step, not by its age, so keeping it long cannot pair it with another contact.
    private int ProvisionalHorizon => 3 * Rate.FrequencyHz;

    private void ConfigureHumanContacts()
    {
        _orientations = new Quaternion[Rate.FrequencyHz];
        _orientationSteps = new long[Rate.FrequencyHz];
        _remote!.Contacts = ReceiveContact;
    }

    private void ResetHumanContacts()
    {
        _provisional.Reset();
        _ackCount = 0;
        _lastAtPresent = 0;
        DefinitiveReceived = DefinitiveBatches = AcknowledgementsPosted = 0;
        Array.Clear(_held);
        Array.Clear(_exchanges);
        Array.Clear(_heldClusters);
        Array.Fill(_orientationSteps, -1L);
    }

    private void RecordOrientation(long step)
    {
        int slot = (int)(step % _orientations.Length);
        _orientations[slot] = _playerStep.State.Orientation;
        _orientationSteps[slot] = step;
    }

    private Quaternion OrientationAt(long step)
    {
        if (step >= 0 && _orientations.Length > 0)
        {
            int slot = (int)(step % _orientations.Length);
            if (_orientationSteps[slot] == step) return _orientations[slot];
        }
        return _playerStep.State.Orientation;
    }

    // The player is the target of the pair when the other car is a human with a smaller identifier.
    private static bool IsResolverOf(RemoteCarSet remote, int slot, ParticipantId local) => remote.IsHuman(slot) && remote.IdOf(slot).Value < local.Value;

    // At the end of step c, the player resolved a contact with the ghost of a resolver: the share of the pending contact this pair brought is a provisional.
    private void RecordProvisional(ParticipantId resolver, long step, in PendingContactState before, in PendingContactState after, float share)
    {
        _provisional.Add(resolver.Value, step, (after.LinearVelocity - before.LinearVelocity) * share,
            (after.AngularVelocity - before.AngularVelocity) * share, (after.PositionShift - before.PositionShift) * share);
    }

    /// <summary>The definitive impulse of a pair this session is the target of (relayed by the server): held with the others of its burst, see <see cref="AdvanceHumanContacts"/>.</summary>
    private void ReceiveContact(in ContactMessage message)
    {
        if (_connection is not { } connection || _remote is not { } remote || message.Target != connection.Local || solver is not VehicleSimulator player) return;
        int slot = remote.SlotOf(message.Resolver);
        if (slot < 0 || LocalGhosted(_tick) || remote.IsGhosted(slot, _tick)) return;
        long step = message.ContactStep;
        player.ExternalImpulseResponse(OrientationAt(step), message.LinearImpulseNs, message.AngularImpulseNms, out Vector3 deltaV, out Vector3 deltaW);
        _ledger.RecordApplied(slot, step, message.LinearImpulseNs);
        DefinitiveReceived++;
        ref HeldGroup g = ref _held[message.Resolver.Value];
        if (!g.Open) g = new HeldGroup { Open = true, FirstArrival = _tick, First = step, Last = step };
        g.LastArrival = _tick;
        g.First = Math.Min(g.First, step);
        g.Last = Math.Max(g.Last, step);
        g.MaxSequence = Math.Max(g.MaxSequence, message.ContactSequence);
        g.DeltaVSum += deltaV.Length();
        int baseIndex = message.Resolver.Value * MaxClusters;
        bool join = g.Clusters > 0 && (g.Clusters == MaxClusters ||
            (step - _heldClusters[baseIndex + g.Clusters - 1].Last <= ProvisionalContacts.MergeGapSteps && step - _heldClusters[baseIndex + g.Clusters - 1].First < ProvisionalContacts.MergeSpanSteps));
        if (!join) _heldClusters[baseIndex + g.Clusters++] = new HeldCluster { First = step, Last = step };
        ref HeldCluster cluster = ref _heldClusters[baseIndex + g.Clusters - 1];
        double weight = Math.Max(message.LinearImpulseNs.Length(), 1e-6f);
        cluster.Last = Math.Max(cluster.Last, step);
        cluster.Weight += weight;
        cluster.WeightedStep += weight * step;
        cluster.DeltaV += deltaV;
        cluster.DeltaW += deltaW;
        cluster.Shift += message.PositionShiftMeters;
    }

    /// <summary>
    /// Before the step <paramref name="step"/>: a burst of definitives that went quiet becomes one late correction, dated at its mean step weighted by the impulses (the first
    /// moment is kept); of the provisionals of the same pair within the window of the burst, as much ΔV as the burst brings leaves as a correction of opposite sign;
    /// the acknowledgement goes out once the correction acts. A resolver silent for <paramref name="settleSteps"/> has sent the whole contact: the rest of them leaves.
    /// </summary>
    private void AdvanceHumanContacts(long step)
    {
        int settleSteps = 2 * ProvisionalWindow + 2 * (_connection?.LatencySteps ?? 0);
        for (int id = 0; id < _held.Length; id++)
        {
            ref HeldGroup g = ref _held[id];
            ref Exchange x = ref _exchanges[id];
            if (x.Open && !g.Open && step - x.Applied >= settleSteps)
            {
                _provisional.Replace((byte)id, x.First, x.Last, ProvisionalWindow, _removals, out int rest);
                for (int k = 0; k < rest; k++) InjectLateCorrection(in _removals[k]);
                x = default;
            }
            if (!g.Open || (step - g.LastArrival < HoldQuietSteps && step - g.FirstArrival < HoldMaxSteps)) continue;
            int baseIndex = id * MaxClusters;
            for (int k = 0; k < g.Clusters; k++)
            {
                ref HeldCluster c = ref _heldClusters[baseIndex + k];
                InjectLateCorrection(new ContactCorrection((long)Math.Round(c.WeightedStep / c.Weight), c.DeltaV, c.DeltaW, c.Shift));
            }
            Array.Clear(_heldClusters, baseIndex, MaxClusters);
            double budget = g.DeltaVSum;
            _provisional.Consume((byte)id, g.First, g.Last, ProvisionalWindow, ref budget, _removals, out int removed);
            for (int k = 0; k < removed; k++) InjectLateCorrection(in _removals[k]);
            x = new Exchange { Open = true, First = x.Open ? Math.Min(x.First, g.First) : g.First, Last = x.Open ? Math.Max(x.Last, g.Last) : g.Last, Applied = step };
            if (_ackCount == AckCapacity)
            {
                Array.Copy(_acks, 1, _acks, 0, AckCapacity - 1);
                _ackCount--;
            }
            _acks[_ackCount++] = new PendingAck { Resolver = (byte)id, Sequence = g.MaxSequence };
            DefinitiveBatches++;
            g = default;
        }
    }

    // The correction acts from this step: at the switch of the rollback, or when one went to the present with no job under way.
    private void FlushAcknowledgements(PlayerRollback rollback, long step)
    {
        bool acts = rollback.LastSwitchStep == step || (rollback.AtPresent != _lastAtPresent && !rollback.JobActive);
        _lastAtPresent = rollback.AtPresent;
        if (_ackCount == 0 || !acts || _connection is not { } connection) return;
        for (int i = 0; i < _ackCount; i++)
        {
            connection.Post(new RaceEventMessage(new MessageHeader(connection.Local, ParticipantId.Server, step, 0, 0), RaceEventKind.ContactApplied,
                new ParticipantId(_acks[i].Resolver), (int)_acks[i].Sequence));
            AcknowledgementsPosted++;
        }
        _ackCount = 0;
    }
}
