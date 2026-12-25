using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Harness;

/// <summary>
/// Contacts asymétriques (plan 136, mesure 1) : deux <see cref="VehicleSimulator"/> sans session, commandes scriptées. Résolution symétrique
/// (<see cref="CarContactSolver"/> sur les deux corps, effet au pas suivant) contre résolution asymétrique (A résout contre un
/// <see cref="RemoteCarBody"/> de B, nourri par l'état de B daté de L pas et prédit ; B reçoit l'impulsion L pas plus tard).
/// </summary>
public static class ContactAsymetriqueScenarios
{
    public enum ContactCase { RearEnd, LateralInCorner }

    /// <summary>ΔV (m/s) de chaque voiture, impulsion totale reçue par A (N·s), interpénétration maximale (m), sur la fenêtre de mesure.</summary>
    public readonly record struct Indicators(float DeltaVA, float DeltaVB, float ImpulseA, float Penetration);

    public readonly record struct Outcome(Indicators Symmetric, Indicators Asymmetric, int ContactStep, int LatencySteps);

    internal const float BeforeContactSeconds = .1f, AfterContactSeconds = .5f;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_angularVelocity")]
    private static extern ref Vector3 AngularVelocity(VehicleSimulator simulator);

    private sealed class Scripted(VehicleSpecs specs, VehicleSimulator solver, int gear, float throttle,
        Func<float, float> steering)
    {
        public VehicleSimulator Solver { get; } = solver;

        public static Scripted Spawn(VehicleSpecs specs, float x, float y, float speed, float yawRate, int gear, float throttle, Func<float, float> steering)
        {
            VehicleSimulator solver = AdversairesScenarios.Solver(specs, opponent: true);
            solver.Reset(AdversairesScenarios.Pose(specs, x, y));
            Velocity(solver) = new Vector3(speed, 0f, 0f);
            AngularVelocity(solver) = new Vector3(0f, 0f, yawRate);
            Array.Fill(Wheels(solver), speed / specs.WheelRadiusMeters);
            return new Scripted(specs, solver, gear, throttle, steering);
        }

        public VehicleState Step(float dt, float time) => Solver.Step(dt, new DriverInputs
        {
            RequestedGear = gear, Throttle = throttle, SteeringWheelAngleRad = steering(time) * specs.SteeringRatio,
        }).State;

        public VehicleState Read()
        {
            VehicleRenderSnapshot s = Solver.ReadSnapshot();
            return new VehicleState(s.PositionMeters, s.Orientation, s.LinearVelocityMps, s.AngularVelocityRadPerSec, s.EngineRpm, s.Gear);
        }
    }

    /// <summary>Enveloppe d'un solveur qui somme les impulsions reçues au cours d'un pas.</summary>
    private sealed class Tap(VehicleSimulator solver) : IChassisCollisionBody
    {
        public Vector3 StepImpulse;
        public int CollisionSphereCount => solver.CollisionSphereCount;
        public void GetBoundingSphere(out Vector3 c, out float r) => solver.GetBoundingSphere(out c, out r);
        public void GetCollisionSphere(int i, out Vector3 c, out float r, out float f, out float e) => solver.GetCollisionSphere(i, out c, out r, out f, out e);
        public Vector3 ContactVelocityAt(Vector3 p) => solver.ContactVelocityAt(p);
        public float InverseContactMass(Vector3 p, Vector3 d) => solver.InverseContactMass(p, d);
        public void ApplyContactImpulse(Vector3 p, Vector3 j) { StepImpulse += j; solver.ApplyContactImpulse(p, j); }
        public void ApplyContactPositionShift(Vector3 s) => solver.ApplyContactPositionShift(s);
    }

    private sealed class Trace(int steps)
    {
        public readonly VehicleState[] A = new VehicleState[steps + 1], B = new VehicleState[steps + 1];
        public readonly uint[] AppliedB = new uint[steps + 1];
        public readonly float[] ImpulseA = new float[steps + 1], Penetration = new float[steps + 1];
    }

    private static (Scripted A, Scripted B) Build(VehicleSpecs specs, ContactCase contactCase, float leadSeconds = 0f, float rearOffsetMeters = 0f)
    {
        if (contactCase == ContactCase.RearEnd)
            return (Scripted.Spawn(specs, 0f, 0f, 110f / 3.6f, 0f, 4, .50f, _ => 0f),
                Scripted.Spawn(specs, RearGap(leadSeconds), rearOffsetMeters, 80f / 3.6f, 0f, 3, .45f, _ => 0f));
        const float radius = 120f, speed = 90f / 3.6f;
        float Hold(float r) => MathF.Atan(specs.WheelbaseMeters / r);
        // A à l'intérieur du virage (à gauche), B à l'extérieur ; A braque de 0,05 rad vers B (à droite) pendant 0,3 s après un temps de stabilisation.
        float steerStart = SteerStartSeconds + leadSeconds;
        return (Scripted.Spawn(specs, 0f, 0f, speed, speed / radius, 3, .30f, t => Hold(radius) - (t >= steerStart && t < steerStart + .3f ? .05f : 0f)),
            Scripted.Spawn(specs, 0f, -LateralSpacingMeters, speed, speed / (radius + LateralSpacingMeters), 3, .30f, _ => Hold(radius + LateralSpacingMeters)));
    }

    private const float RearGapMeters = 14f, LateralSpacingMeters = 2.6f, SteerStartSeconds = 1f, TotalSeconds = 4f;
    private const float ClosingSpeedMps = (110f - 80f) / 3.6f;

    // Une avance retarde le choc : la distance de départ du choc arrière croît de ce que la vitesse de rapprochement parcourt, le braquage du choc latéral part plus tard.
    private static float RearGap(float leadSeconds) => RearGapMeters + leadSeconds * ClosingSpeedMps;

    private static float Overlap(Scripted a, Scripted b) => Overlap(a.Solver, b.Solver);

    internal static float Overlap(VehicleSimulator a, VehicleSimulator b)
    {
        float worst = 0f;
        for (int i = 0; i < a.CollisionSphereCount; i++)
        {
            a.GetCollisionSphere(i, out Vector3 ca, out float ra, out _, out _);
            for (int j = 0; j < b.CollisionSphereCount; j++)
            {
                b.GetCollisionSphere(j, out Vector3 cb, out float rb, out _, out _);
                worst = MathF.Max(worst, ra + rb - Vector3.Distance(ca, cb));
            }
        }
        return worst;
    }

    private readonly record struct Message(long DueStep, Vector3 Linear, Vector3 Angular, Vector3 Shift, uint Sequence);

    private static Trace Run(VehicleSpecs specs, ContactCase contactCase, int hz, bool asymmetric, float leadSeconds = 0f, float rearOffsetMeters = 0f)
    {
        SimulationRate rate = new(hz);
        float dt = rate.StepDeltaSeconds;
        int latency = rate.SubStepsPerBatch;
        int steps = (int)((TotalSeconds + leadSeconds) * hz);
        (Scripted a, Scripted b) = Build(specs, contactCase, leadSeconds, rearOffsetMeters);
        Trace trace = new(steps);
        trace.A[0] = a.Read();
        trace.B[0] = b.Read();
        Tap tapA = new(a.Solver), tapB = new(b.Solver);
        RemoteCarBody ghost = new(b.Solver.Describe(), rate);
        IChassisCollisionBody?[] bodies = [tapA, asymmetric ? ghost : tapB];
        Vector3[] centers = new Vector3[2];
        float[] radii = new float[2];
        List<Message> inFlight = [];
        uint acknowledged = 0, applying = 0;
        for (int s = 1; s <= steps; s++)
        {
            float time = (s - 1) * dt;
            trace.A[s] = a.Step(dt, time);
            trace.B[s] = b.Step(dt, time);
            // B a fait un pas depuis ApplyExternalImpulse : l'effet des impulsions appliquées au pas précédent est dans son état.
            acknowledged = Math.Max(acknowledged, applying);
            trace.AppliedB[s] = acknowledged;
            trace.Penetration[s] = Overlap(a, b);
            tapA.StepImpulse = tapB.StepImpulse = Vector3.Zero;
            if (asymmetric)
            {
                int sampled = Math.Max(0, s - latency);
                ghost.SetSample(sampled, in trace.B[sampled], trace.AppliedB[sampled]);
                ghost.PredictTo(s);
                CarContactSolver.Resolve(bodies, centers, radii, 2);
                if (ghost.TakeImpulse(out Vector3 linear, out Vector3 angular, out Vector3 shift, out uint sequence))
                    inFlight.Add(new Message(s + latency, linear, angular, shift, sequence));
                for (int m = inFlight.Count - 1; m >= 0; m--)
                    if (inFlight[m].DueStep == s)
                    {
                        b.Solver.ApplyExternalImpulse(inFlight[m].Linear, inFlight[m].Angular, inFlight[m].Shift);
                        applying = Math.Max(applying, inFlight[m].Sequence);
                        inFlight.RemoveAt(m);
                    }
            }
            else CarContactSolver.Resolve(bodies, centers, radii, 2);
            trace.ImpulseA[s] = tapA.StepImpulse.Length();
        }
        return trace;
    }

    private static Indicators Measure(Trace trace, int from, int to)
    {
        float impulse = 0f, penetration = 0f;
        for (int s = from; s <= to; s++) { impulse += trace.ImpulseA[s]; penetration = MathF.Max(penetration, trace.Penetration[s]); }
        return new Indicators((trace.A[to].LinearVelocityMps - trace.A[from].LinearVelocityMps).Length(),
            (trace.B[to].LinearVelocityMps - trace.B[from].LinearVelocityMps).Length(), impulse, penetration);
    }

    /// <summary>Mesure les deux résolutions sur la fenêtre [premier contact − 0,1 s, + 0,5 s]; le premier contact est le premier recouvrement des sphères dans la résolution symétrique.
    /// <paramref name="rearOffsetMeters"/> décale latéralement B au départ du choc arrière (sans effet sur le choc latéral).</summary>
    public static Outcome Compare(VehicleSpecs specs, ContactCase contactCase, int hz, float leadSeconds = 0f, float rearOffsetMeters = 0f)
    {
        Trace symmetric = Run(specs, contactCase, hz, asymmetric: false, leadSeconds, rearOffsetMeters),
            asymmetric = Run(specs, contactCase, hz, asymmetric: true, leadSeconds, rearOffsetMeters);
        int contact = Array.FindIndex(symmetric.Penetration, p => p > 0f);
        if (contact <= 0) throw new InvalidOperationException($"Contact asymétrique : aucun contact ({contactCase}, {hz} Hz).");
        int from = Math.Max(1, contact - (int)(BeforeContactSeconds * hz)), to = Math.Min(symmetric.A.Length - 1, contact + (int)(AfterContactSeconds * hz));
        return new Outcome(Measure(symmetric, from, to), Measure(asymmetric, from, to), contact, new SimulationRate(hz).SubStepsPerBatch);
    }

    /// <summary>Mesures du même scénario passé par la pile complète (session, serveur local, connexion) et état du registre des contacts.</summary>
    public readonly record struct ConnectionOutcome(Indicators Indicators, long Sent, long Applied, int MaxSentPerStep, int MaxAppliedPerStep,
        double PairImbalanceNs, double InFlightNs, int InFlightOverflow, long Dropped);

    /// <summary>Commandes scriptées de <see cref="Scripted"/>, lues comme un pilote : le temps est celui du pas précédent.</summary>
    private sealed class ScriptedDriver(VehicleSpecs specs, float stepSeconds, int gear, float throttle, Func<float, float> steering) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => false;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new()
        {
            RequestedGear = gear, Throttle = throttle, SteeringWheelAngleRad = steering((step.StepNumber - 1) * stepSeconds) * specs.SteeringRatio,
        };
    }

    /// <summary>
    /// Le choc de <paramref name="contactCase"/> avec A comme voiture du joueur et B comme IA du serveur local : les contacts passent par
    /// <c>RemoteCarBody</c>, <c>ContactMessage</c> et <c>ApplyExternalImpulse</c>. Mesuré sur la même fenêtre que <see cref="Compare"/>.
    /// </summary>
    public static ConnectionOutcome ThroughConnection(VehicleSpecs specs, ContactCase contactCase, int hz, float rearOffsetMeters = 0f)
    {
        Outcome reference = Compare(specs, contactCase, hz, rearOffsetMeters: rearOffsetMeters);
        SimulationRate rate = new(hz);
        float dt = rate.StepDeltaSeconds;
        int steps = (int)(TotalSeconds * hz);
        int from = Math.Max(1, reference.ContactStep - (int)(BeforeContactSeconds * hz)), to = Math.Min(steps, reference.ContactStep + (int)(AfterContactSeconds * hz));
        (ScriptedParameters a, ScriptedParameters b) = Parameters(specs, contactCase, rearOffsetMeters: rearOffsetMeters);
        VehicleSimulator solverA = AdversairesScenarios.Solver(specs, opponent: false), solverB = AdversairesScenarios.Solver(specs, opponent: true);
        PhysicsSession session = new(solverA, new ScriptedDriver(specs, dt, a.Gear, a.Throttle, a.Steering), rate: rate);
        LocalRaceComposer.AddOpponent(session, solverB, new ScriptedDriver(specs, dt, b.Gear, b.Throttle, b.Steering), AdversairesScenarios.Pose(specs, b.X, b.Y));
        session.Reset(AdversairesScenarios.Pose(specs, a.X, a.Y));
        Launch(specs, solverA, a);
        Launch(specs, solverB, b);
        Vector3[] velocityA = new Vector3[steps + 1], velocityB = new Vector3[steps + 1];
        double[] impulse = new double[steps + 1];
        float penetration = 0f;
        velocityA[0] = solverA.ReadSnapshot().LinearVelocityMps;
        velocityB[0] = solverB.ReadSnapshot().LinearVelocityMps;
        for (int s = 1; s <= steps; s++)
        {
            session.Advance();
            velocityA[s] = solverA.ReadSnapshot().LinearVelocityMps;
            velocityB[s] = solverB.ReadSnapshot().LinearVelocityMps;
            impulse[s] = session.ContactLedger.LocalImpulseNormNs;
            if (s >= from && s <= to) penetration = MathF.Max(penetration, Overlap(solverA, solverB));
        }
        ContactLedger ledger = session.ContactLedger;
        Console.WriteLine($"    {contactCase} {hz} Hz, IA planifiée : {session.Scheduler is not null}, fenêtre {from}..{to}, impulsions {ledger.Sent}/{ledger.Applied}");
        Indicators indicators = new((velocityA[to] - velocityA[from]).Length(), (velocityB[to] - velocityB[from]).Length(),
            (float)(impulse[to] - impulse[from - 1]), penetration);
        Console.WriteLine($"    ΔV A {indicators.DeltaVA:F4}, ΔV B {indicators.DeltaVB:F4}, impulsion A {indicators.ImpulseA:F1} N·s, interpénétration {indicators.Penetration * 1000:F1} mm; symétrique de l'harnais : " +
            $"ΔV A {reference.Symmetric.DeltaVA:F4}, ΔV B {reference.Symmetric.DeltaVB:F4}, impulsion A {reference.Symmetric.ImpulseA:F1}, interpénétration {reference.Symmetric.Penetration * 1000:F1} mm");
        return new ConnectionOutcome(indicators, ledger.Sent, ledger.Applied, ledger.MaxSentPerStep, ledger.MaxAppliedPerStep,
            ledger.PairImbalanceNs, ledger.InFlightNs, session.RemoteInFlightOverflow, session.ConnectionDropped);
    }

    internal readonly record struct ScriptedParameters(float X, float Y, float Speed, float YawRate, int Gear, float Throttle, Func<float, float> Steering);

    internal static (ScriptedParameters A, ScriptedParameters B) Parameters(VehicleSpecs specs, ContactCase contactCase, float leadSeconds = 0f, float rearOffsetMeters = 0f)
    {
        if (contactCase == ContactCase.RearEnd)
            return (new(0f, 0f, 110f / 3.6f, 0f, 4, .50f, _ => 0f), new(RearGap(leadSeconds), rearOffsetMeters, 80f / 3.6f, 0f, 3, .45f, _ => 0f));
        const float radius = 120f, speed = 90f / 3.6f;
        float Hold(float r) => MathF.Atan(specs.WheelbaseMeters / r);
        float steerStart = SteerStartSeconds + leadSeconds;
        return (new(0f, 0f, speed, speed / radius, 3, .30f, t => Hold(radius) - (t >= steerStart && t < steerStart + .3f ? .05f : 0f)),
            new(0f, -LateralSpacingMeters, speed, speed / (radius + LateralSpacingMeters), 3, .30f, _ => Hold(radius + LateralSpacingMeters)));
    }

    internal static void Launch(VehicleSpecs specs, VehicleSimulator solver, ScriptedParameters p)
    {
        Velocity(solver) = new Vector3(p.Speed, 0f, 0f);
        AngularVelocity(solver) = new Vector3(0f, 0f, p.YawRate);
        Array.Fill(Wheels(solver), p.Speed / specs.WheelRadiusMeters);
    }
}
