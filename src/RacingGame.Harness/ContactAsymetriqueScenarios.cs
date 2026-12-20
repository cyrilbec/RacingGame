using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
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

    private const float BeforeContactSeconds = .1f, AfterContactSeconds = .5f;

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

    private static (Scripted A, Scripted B) Build(VehicleSpecs specs, ContactCase contactCase)
    {
        if (contactCase == ContactCase.RearEnd)
            return (Scripted.Spawn(specs, 0f, 0f, 110f / 3.6f, 0f, 4, .50f, _ => 0f),
                Scripted.Spawn(specs, RearGapMeters, 0f, 80f / 3.6f, 0f, 3, .45f, _ => 0f));
        const float radius = 120f, speed = 90f / 3.6f;
        float Hold(float r) => MathF.Atan(specs.WheelbaseMeters / r);
        // A à l'intérieur du virage (à gauche), B à l'extérieur ; A braque de 0,05 rad vers B (à droite) pendant 0,3 s après un temps de stabilisation.
        return (Scripted.Spawn(specs, 0f, 0f, speed, speed / radius, 3, .30f, t => Hold(radius) - (t >= SteerStartSeconds && t < SteerStartSeconds + .3f ? .05f : 0f)),
            Scripted.Spawn(specs, 0f, -LateralSpacingMeters, speed, speed / (radius + LateralSpacingMeters), 3, .30f, _ => Hold(radius + LateralSpacingMeters)));
    }

    private const float RearGapMeters = 14f, LateralSpacingMeters = 2.6f, SteerStartSeconds = 1f, TotalSeconds = 4f;

    private static float Overlap(Scripted a, Scripted b)
    {
        float worst = 0f;
        for (int i = 0; i < a.Solver.CollisionSphereCount; i++)
        {
            a.Solver.GetCollisionSphere(i, out Vector3 ca, out float ra, out _, out _);
            for (int j = 0; j < b.Solver.CollisionSphereCount; j++)
            {
                b.Solver.GetCollisionSphere(j, out Vector3 cb, out float rb, out _, out _);
                worst = MathF.Max(worst, ra + rb - Vector3.Distance(ca, cb));
            }
        }
        return worst;
    }

    private readonly record struct Message(long DueStep, Vector3 Linear, Vector3 Angular, Vector3 Shift, uint Sequence);

    private static Trace Run(VehicleSpecs specs, ContactCase contactCase, int hz, bool asymmetric)
    {
        SimulationRate rate = new(hz);
        float dt = rate.StepDeltaSeconds;
        int latency = rate.SubStepsPerBatch;
        int steps = (int)(TotalSeconds * hz);
        (Scripted a, Scripted b) = Build(specs, contactCase);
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

    /// <summary>Mesure les deux résolutions sur la fenêtre [premier contact − 0,1 s, + 0,5 s]; le premier contact est le premier recouvrement des sphères dans la résolution symétrique.</summary>
    public static Outcome Compare(VehicleSpecs specs, ContactCase contactCase, int hz)
    {
        Trace symmetric = Run(specs, contactCase, hz, asymmetric: false), asymmetric = Run(specs, contactCase, hz, asymmetric: true);
        int contact = Array.FindIndex(symmetric.Penetration, p => p > 0f);
        if (contact <= 0) throw new InvalidOperationException($"Contact asymétrique : aucun contact ({contactCase}, {hz} Hz).");
        int from = Math.Max(1, contact - (int)(BeforeContactSeconds * hz)), to = Math.Min(symmetric.A.Length - 1, contact + (int)(AfterContactSeconds * hz));
        return new Outcome(Measure(symmetric, from, to), Measure(asymmetric, from, to), contact, new SimulationRate(hz).SubStepsPerBatch);
    }
}
