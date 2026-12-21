using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Race;
using static RacingGame.Harness.ContactAsymetriqueScenarios;

namespace RacingGame.Harness;

/// <summary>
/// Contacts entre deux humains en réseau simulé (plan 138, contrat-contacts.md, section 5) : les deux cas de <see cref="ContactAsymetriqueScenarios"/> sur le banc
/// à deux clients, conditions <c>Reference</c>, aucun adversaire. A (identifiant 0) résout, B applique un provisoire puis le définitif par le rollback.
/// Le banc lance les deux voitures au pas 0 ; les mesures reprennent la fenêtre de la référence symétrique.
/// </summary>
public static class ContactReseauScenarios
{
    public const int Hz = 1000;
    /// <summary>Décalage des voitures le long de la ligne droite : le terrain commence à x = 0 et les roues arrière ne doivent pas déborder.</summary>
    public const float StartMeters = 30f;
    /// <summary>
    /// Le choc est retardé de ce temps par rapport à <see cref="ContactAsymetriqueScenarios"/> (même cas, référence symétrique recalculée) : les voitures sont lancées avant la mise en route
    /// des états (synchronisation de l'horloge, 2 s), pour que le prédicteur de chaque cible ne voie jamais un saut de vitesse, puis roulent jusqu'au choc.
    /// </summary>
    public const float LeadSeconds = 3f;
    /// <summary>Durée de course après la fin de la fenêtre de mesure : les voitures se séparent (A freine, B accélère) puis les messages en vol arrivent.</summary>
    public const double TailSeconds = 2.5, CorrectedSeconds = .4;
    /// <summary>Marge entre la fin de la fenêtre de mesure et le début de la manoeuvre de séparation (les pas des sessions sont décalés de quelques pas par la synchronisation d'horloge).</summary>
    public const int SeparationDelaySteps = 100;

    public readonly record struct Counts(long Immediate, long Spread, long Restarts, long AtPresent, long Switches);

    /// <param name="Network">ΔV de chaque voiture, impulsion reçue par A, interpénétration : mêmes définitions que la référence.</param>
    /// <param name="PairImbalanceNs">Somme des impulsions de la paire : reçues par A + envoyées à B, puis appliquées par B comme définitif (N·s).</param>
    public sealed record Result(Indicators Network, Indicators Symmetric, double SentImbalanceNs, double AppliedImbalanceNs, long Sent, long Applied,
        int MaxSentPerStep, int MaxAppliedPerStep, long ProvisionalRecorded, long ProvisionalReplaced, long ProvisionalUnconfirmed, long Acknowledgements,
        Counts ResolverRollback, Counts TargetRollback, int InFlightOverflow, long[] Dropped, int ContactStep, bool BCorrected);

    /// <summary>Pilote d'une voiture scriptée : à l'arrêt (frein) jusqu'au lancement, puis les commandes de <see cref="ContactAsymetriqueScenarios"/> dont le temps part du lancement.</summary>
    private sealed class LaunchedDriver(VehicleSpecs specs, float stepSeconds, ScriptedParameters script) : IDriverCommandSource
    {
        public long LaunchStep = long.MaxValue, SeparateStep = long.MaxValue;
        /// <summary>Après <see cref="SeparateStep"/> : la voiture qui est derrière freine, l'autre accélère à fond, pour que le choc cesse et que les messages en vol arrivent.</summary>
        public bool Brakes;
        public bool ReadsSharedTrackState => false;

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            if (step.StepNumber <= LaunchStep) return new DriverInputs { Brake = 1f };
            if (step.StepNumber > SeparateStep)
                return Brakes ? new DriverInputs { Brake = 1f } : new DriverInputs { RequestedGear = script.Gear, Throttle = 1f };
            float time = (step.StepNumber - 1 - LaunchStep) * stepSeconds;
            return new DriverInputs { RequestedGear = script.Gear, Throttle = script.Throttle, SteeringWheelAngleRad = script.Steering(time) * specs.SteeringRatio };
        }
    }

    public static Result Run(VehicleSpecs specs, string vehicleId, ContactCase contactCase) => Run(specs, vehicleId, contactCase, RigTransport.Simulated);

    public static Result Run(VehicleSpecs specs, string vehicleId, ContactCase contactCase, RigTransport transport)
    {
        Outcome reference = Compare(specs, contactCase, Hz, LeadSeconds);
        float dt = 1f / Hz;
        (ScriptedParameters a, ScriptedParameters b) = Parameters(specs, contactCase, LeadSeconds);
        LaunchedDriver[] drivers = [new(specs, dt, a) { Brakes = true }, new(specs, dt, b)];
        ScriptedParameters[] scripts = [a, b];
        NetworkRigSetup setup = new(null, vehicleId, Hz, 0, 2, NetworkConditions.Reference, [0d, 0d],
            h => AdversairesScenarios.Pose(specs, scripts[h].X + StartMeters, scripts[h].Y), h => drivers[h], ComposeNetwork: true, Transport: transport);
        using NetworkRig rig = new(setup);
        RigClient resolver = rig.Clients[0], target = rig.Clients[1];
        int from = Math.Max(1, reference.ContactStep - (int)(BeforeContactSeconds * Hz)), to = reference.ContactStep + (int)(AfterContactSeconds * Hz);
        long[] launch = [long.MaxValue, long.MaxValue];
        Vector3[][] velocity = [new Vector3[to + 1], new Vector3[to + 1]];
        double[] impulse = new double[to + 1];
        float penetration = 0f;
        RollbackPacer pacer = new(Hz);
        bool paced = false;
        rig.AfterClientStep = client =>
        {
            int h = client == rig.Clients[0] ? 0 : 1;
            // Le travail étalé de la cible tourne sur un autre thread : tant qu'il dure, les pas sont cadencés à la période, comme en temps réel.
            if (h == 1)
            {
                if (!target.Session.RollbackJobActive) paced = false;
                else
                {
                    if (!paced) { pacer.Restart(); paced = true; }
                    pacer.Wait();
                }
            }
            long s = client.Steps - launch[h];
            if (s < 0 || s > to) return;
            var solver = (VehicleSimulator)client.Solver!;
            velocity[h][s] = solver.ReadSnapshot().LinearVelocityMps;
            if (h == 0)
            {
                impulse[s] = client.Session.ContactLedger.LocalImpulseNormNs;
                if (s >= from && launch[1] != long.MaxValue) penetration = MathF.Max(penetration, Overlap(solver, (VehicleSimulator)rig.Clients[1].Solver!));
            }
        };
        for (int h = 0; h < 2; h++)
        {
            RigClient client = rig.Clients[h];
            Launch(specs, (VehicleSimulator)client.Solver!, scripts[h]);
            launch[h] = 0;
            drivers[h].LaunchStep = 0;
            drivers[h].SeparateStep = to + SeparationDelaySteps;
        }
        // Les corrections des pas jusqu'à `to` arrivent au plus 0,3 s plus tard : la vitesse de B à `to` est lue dans son historique corrigé, avant que 0,5 s n'aient effacé l'entrée.
        rig.RunFor(to / (double)Hz + CorrectedSeconds);
        // Un rollback abandonné (corrections au présent) a oublié l'historique : la vitesse enregistrée au pas fait foi.
        bool corrected = target.Session.TryReadCorrectedVelocity(to, out Vector3 correctedB);
        if (corrected) velocity[1][to] = correctedB;
        rig.RunFor(TailSeconds - CorrectedSeconds);

        Indicators indicators = new((velocity[0][to] - velocity[0][from]).Length(), (velocity[1][to] - velocity[1][from]).Length(),
            (float)(impulse[to] - impulse[from - 1]), penetration);
        ContactLedger sent = resolver.Session.ContactLedger, applied = target.Session.ContactLedger;
        Console.WriteLine($"    {contactCase} : ΔV A {indicators.DeltaVA:F4}, ΔV B {indicators.DeltaVB:F4}, impulsion A {indicators.ImpulseA:F1} N·s, interpénétration {indicators.Penetration * 1000:F1} mm; " +
            $"référence : {reference.Symmetric.DeltaVA:F4}, {reference.Symmetric.DeltaVB:F4}, {reference.Symmetric.ImpulseA:F1}, {reference.Symmetric.Penetration * 1000:F1} mm");
        Console.WriteLine($"      contact au pas {reference.ContactStep}; envoyées {sent.Sent}, appliquées {applied.Applied}, provisoires {target.Session.ProvisionalRecorded}/{target.Session.ProvisionalReplaced}/{target.Session.ProvisionalUnconfirmed}, " +
            $"accusés {target.Session.AcknowledgementsPosted}, ΔV B lu dans l'historique corrigé : {corrected}, en vol {resolver.Session.RemoteInFlightCount}, rollbacks B {CountsOf(target)}, A {CountsOf(resolver)}, perdus {rig.Server.Dropped}/{resolver.Dropped}/{target.Dropped}");
        return new Result(indicators, reference.Symmetric,
            sent.PairImbalanceNs, Math.Max(Math.Abs(sent.SentNs.X - applied.AppliedNs.X), Math.Max(Math.Abs(sent.SentNs.Y - applied.AppliedNs.Y), Math.Abs(sent.SentNs.Z - applied.AppliedNs.Z))),
            sent.Sent, applied.Applied, sent.MaxSentPerStep, applied.MaxAppliedPerStep,
            target.Session.ProvisionalRecorded, target.Session.ProvisionalReplaced, target.Session.ProvisionalUnconfirmed, target.Session.AcknowledgementsPosted,
            CountsOf(resolver), CountsOf(target), resolver.Session.RemoteInFlightOverflow, [rig.Server.Dropped, resolver.Dropped, target.Dropped], reference.ContactStep, corrected);
    }

    private static Counts CountsOf(RigClient client)
    {
        var s = client.Session;
        return new Counts(s.RollbackImmediate, s.RollbackSpread, s.RollbackRestarts, s.RollbackAtPresent, s.RollbackSwitches);
    }
}
