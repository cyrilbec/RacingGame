using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Collisions entre voitures : choc frontal, sans contact, zéro allocation.</summary>
public static class CollisionsScenarios
{
    private const int Hz = 400;
    private static readonly SimulationRate Rate = new(Hz);
    private static readonly FieldInfo AngularVelocity = typeof(VehicleSimulator).GetField("_angularVelocity", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo WheelSpeeds = typeof(VehicleSimulator).GetField("_wheelAngularSpeed", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo Velocity = typeof(VehicleSimulator).GetField("_velocity", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Collisions : {message}.");
    }


    private static void Passive(ref VehicleSpecs specs)
    {
        specs.FrontUnsprungWheel = specs.RearUnsprungWheel = null;
        specs.FrontSuspension = specs.GetSuspension(true) with { Kinematics = null };
        specs.RearSuspension = specs.GetSuspension(false) with { Kinematics = null };
    }

    // ---- choc frontal ----------------------------------------------------------------------------------------------

    /// <summary>
    /// Deux voitures (Porsche 992 GT3 R et Mercedes-AMG GT3, masses totales de la fiche) à 10 m/s face à face. Quantité de mouvement conservée à 1e-3 (relatif), séparation = e × approche à ±5 %, interpénétration &lt; 0,05 m.
    /// </summary>
    public static void HeadOn(VehicleSpecs porsche, VehicleSpecs mercedes)
    {
        const float speed = 10f, gap = 14f;
        const int maxSteps = 800;
        // Sans roues non suspendues (ni cinématique, qui l'exige), la réponse du châssis est celle d'un seul solide : masse et inertie de la fiche.
        Passive(ref porsche);
        Passive(ref mercedes);
        VehicleSimulator solverA = AdversairesScenarios.Solver(porsche, false), solverB = AdversairesScenarios.Solver(mercedes, true);
        IDriverCommandSource idle = new AdversairesScenarios.ConstantDriver(new DriverInputs());
        bool armed = false;
        Vector3 centerA = default, centerB = default, pointOfContact = default, afterA = default, afterB = default, pointAfterA = default, pointAfterB = default;
        // Le serveur applique l'impulsion reçue avant le pas de B : la commande de son pilote voit ses vitesses de contact avec elle, avant toute dynamique.
        IDriverCommandSource probe = new ProbeDriver(() =>
        {
            if (!armed) return;
            armed = false;
            afterB = solverB.ContactVelocityAt(centerB);
            pointAfterB = solverB.ContactVelocityAt(pointOfContact);
        });
        PhysicsSession session = new(solverA, idle, rate: Rate);
        LocalRaceComposer.AddOpponent(session, solverB, probe, AdversairesScenarios.Pose(mercedes, gap, 0f, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI)));
        session.Reset(AdversairesScenarios.Pose(porsche, 0f, 0f));
        Velocity.SetValue(solverA, new Vector3(speed, 0, 0));
        Velocity.SetValue(solverB, new Vector3(-speed, 0, 0));
        // Roues déjà lancées à la vitesse de roulage : sans cela, le glissement des pneus freine les voitures avant le choc.
        Array.Fill((float[])WheelSpeeds.GetValue(solverA)!, speed / porsche.WheelRadiusMeters);
        Array.Fill((float[])WheelSpeeds.GetValue(solverB)!, speed / mercedes.WheelRadiusMeters);
        float massA = porsche.MassKg, massB = mercedes.MassKg;

        int first = -1;
        float deepest = 0f, restitution = 0f;
        Vector3 offsetA = default, offsetB = default, normal = default, beforeA = default, beforeB = default;
        Vector3 spinA = default, spinB = default;
        for (int step = 0; step < maxSteps && (first < 0 || step < first + 200); step++)
        {
            long before = session.CarContactCount;
            session.Advance();
            deepest = MathF.Max(deepest, Overlap(solverA, solverB, out float e, out Vector3 point, out Vector3 n));
            if (first >= 0) continue; // après le premier contact, seule l'interpénétration est suivie
            if (session.CarContactCount == before)
            {
                beforeA = (Vector3)Velocity.GetValue(solverA)!; beforeB = (Vector3)Velocity.GetValue(solverB)!;
                spinA = (Vector3)AngularVelocity.GetValue(solverA)!; spinB = (Vector3)AngularVelocity.GetValue(solverB)!;
                continue;
            }
            first = step;
            restitution = e;
            normal = n;
            solverA.GetBoundingSphere(out centerA, out _);
            solverB.GetBoundingSphere(out centerB, out _);
            pointOfContact = point;
            armed = true;
            offsetA = point - centerA;
            offsetB = point - centerB;
            // Le contact vient d'être résolu : les impulsions sont accumulées dans les solveurs, appliquées au début du pas suivant.
            beforeA = (Vector3)Velocity.GetValue(solverA)!; beforeB = (Vector3)Velocity.GetValue(solverB)!;
            spinA = (Vector3)AngularVelocity.GetValue(solverA)!; spinB = (Vector3)AngularVelocity.GetValue(solverB)!;
            // A : l'impulsion est déjà dans ses vitesses de contact. B : elle arrive par la connexion et se lit à la prochaine commande de son pilote.
            afterA = solverA.ContactVelocityAt(centerA);
            pointAfterA = solverA.ContactVelocityAt(point);
        }
        Require(first >= 0, "aucun contact entre les deux voitures");
        Vector3 pBefore = massA * beforeA + massB * beforeB;
        Vector3 pAfter = massA * afterA + massB * afterB;
        float scale = massA * beforeA.Length() + massB * beforeB.Length();
        float momentumError = (pAfter - pBefore).Length() / scale;
        // Restitution au point de contact : vitesse normale relative (n va de B vers A), avec la rotation de chaque caisse.
        float approach = -Vector3.Dot(beforeA + Vector3.Cross(spinA, offsetA) - beforeB - Vector3.Cross(spinB, offsetB), normal);
        float separation = Vector3.Dot(pointAfterA - pointAfterB, normal);
        float expected = restitution * approach;
        Console.WriteLine($"    premier contact au pas {first}, e = {restitution:F3}, approche {approach:F3} m/s, séparation {separation:F3} m/s " +
            $"(attendue {expected:F3}, écart {100 * (separation / expected - 1):F2} %), quantité de mouvement {momentumError:E2}, interpénétration {deepest * 1000:F1} mm");
        Require(momentumError < 1e-3f, $"quantité de mouvement non conservée ({momentumError:E2})");
        Require(MathF.Abs(separation / expected - 1f) <= .05f, $"séparation {separation:F3} m/s au lieu de {expected:F3} m/s (e = {restitution:F3} × approche {approach:F3})");
        Require(deepest < .05f, $"interpénétration maximale {deepest:F4} m");
    }

    private sealed class ProbeDriver(Action onCommand) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => false;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) { onCommand(); return default; }
    }

    // ---- poussée, énergie, choix des contacts ----------------------------------------------------------------------

    /// <summary>
    /// Deux voitures de même modèle, la première freinée à fond, la seconde à pleine charge pendant 5 s : l'interpénétration sphère contre sphère
    /// reste bornée par la tolérance de ChassisContactModel (plus une marge d'un pas) au lieu de croître avec la poussée.
    /// </summary>
    public static void LongPush(VehicleSpecs specs)
    {
        const int steps = 5 * Hz;
        DriverInputs push = new() { RequestedGear = 2, Throttle = 1f }, hold = new() { RequestedGear = 0, Brake = 1f, Handbrake = 1f };
        VehicleSimulator pusher = AdversairesScenarios.Solver(specs, false), front = AdversairesScenarios.Solver(specs, true);
        PhysicsSession session = new(pusher, new AdversairesScenarios.ConstantDriver(push), rate: Rate);
        LocalRaceComposer.AddOpponent(session, front, new AdversairesScenarios.ConstantDriver(hold), AdversairesScenarios.Pose(specs, 4.4f, 0f));
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        float deepest = 0f;
        for (int i = 0; i < steps; i++)
        {
            session.Advance();
            if (i > Hz / 2) deepest = MathF.Max(deepest, Overlap(front, pusher, out _, out _, out _));
        }
        Console.WriteLine($"    {session.CarContactCount} contacts de paires, interpénétration maximale {deepest * 1000:F1} mm (tolérance {ChassisContactModel.PenetrationTolerance * 1000:F0} mm)");
        Require(session.CarContactCount > 100, "les voitures ne se poussent pas");
        Require(deepest < ChassisContactModel.PenetrationTolerance + .02f, $"interpénétration maximale {deepest * 1000:F1} mm sous une poussée de 5 s");
    }

    /// <summary>
    /// Solide rigide à sphères (masse, inertie scalaire) qui applique ses impulsions tout de suite : banc du solveur de paires sans simulateur.
    /// </summary>
    private sealed class Rigid(float mass, float inertia, params (Vector3 Center, float Radius, float Restitution)[] spheres) : IChassisCollisionBody
    {
        public Vector3 Position, Velocity, Spin, Shift;
        public readonly List<Vector3> Points = [];
        public int CollisionSphereCount => spheres.Length;
        public float Energy => .5f * mass * Velocity.LengthSquared() + .5f * inertia * Spin.LengthSquared();
        public void GetBoundingSphere(out Vector3 center, out float radius) { center = Position; radius = 10f; }
        public void GetCollisionSphere(int index, out Vector3 center, out float radius, out float friction, out float restitution)
        { center = Position + spheres[index].Center; radius = spheres[index].Radius; friction = .5f; restitution = spheres[index].Restitution; }
        public Vector3 ContactVelocityAt(Vector3 point) => Velocity + Vector3.Cross(Spin, point - Position);
        public float InverseContactMass(Vector3 point, Vector3 direction)
        {
            Vector3 arm = Vector3.Cross(point - Position, direction);
            return 1f / mass + arm.LengthSquared() / inertia;
        }
        public void ApplyContactImpulse(Vector3 point, Vector3 impulse)
        {
            Velocity += impulse / mass;
            Spin += Vector3.Cross(point - Position, impulse) / inertia;
            Points.Add(point);
        }
        public void ApplyContactPositionShift(Vector3 shift) => Shift += shift;
    }

    /// <summary>
    /// Chocs obliques entre deux solides dont les sphères ont des restitution 1, contacts multiples (0,9 et 0) : l'énergie cinétique du couple n'augmente
    /// jamais, quelle que soit la vitesse, la rotation ou le décalage (travail des impulsions plafonné à 0, règle de ChassisContactModel).
    /// </summary>
    public static void EnergyNeverIncreases()
    {
        float worst = float.NegativeInfinity;
        int cases = 0;
        for (int offsetStep = -2; offsetStep <= 2; offsetStep++)
            for (int spinStep = -2; spinStep <= 2; spinStep++)
                for (int speedStep = 1; speedStep <= 4; speedStep++)
                {
                    var spheres = new[] { (new Vector3(0, -.7f, 0), .9f, 1f), (new Vector3(0, .7f, 0), .9f, 1f), (new Vector3(.8f, 0, 0), .5f, 1f), (new Vector3(-.8f, .3f, 0), .5f, 1f) };
                    Rigid a = new(1300, 900, spheres) { Position = new(0, offsetStep * .4f, 0), Velocity = new(speedStep * 3f, 0, 0), Spin = new(0, 0, spinStep * .8f) };
                    Rigid b = new(1100, 700, spheres) { Position = new(1.5f, 0, 0), Velocity = new(-speedStep * 2f, .3f * offsetStep, 0), Spin = new(0, 0, -spinStep * .5f) };
                    IChassisCollisionBody?[] bodies = [a, b];
                    Vector3[] centers = new Vector3[2]; float[] radii = new float[2];
                    float before = a.Energy + b.Energy;
                    int resolved = CarContactSolver.Resolve(bodies, centers, radii, 2);
                    if (resolved == 0) continue;
                    cases++;
                    worst = MathF.Max(worst, (a.Energy + b.Energy - before) / before);
                }
        Console.WriteLine($"    {cases} chocs obliques, variation relative maximale de l'énergie cinétique {worst:E2}");
        Require(cases >= 20, $"seulement {cases} chocs résolus");
        Require(worst <= 1e-5f, $"énergie cinétique augmentée de {worst:E2} (relatif) par un contact");
    }

    /// <summary>
    /// Une sphère de B touche douze sphères de A, les huit premières à peine, les deux dernières très profondément : au-delà de MaxPairContacts,
    /// les contacts gardés sont les plus profonds (la correction de position suit le plus profond, quel que soit l'ordre des sphères).
    /// </summary>
    public static void DeepestContactsKept()
    {
        // Sphère k de A recouverte de 20 + k mm : la plus profonde fait 31 mm.
        float[] depths = new float[12];
        for (int i = 0; i < 12; i++) depths[i] = .02f + .001f * i;
        for (int order = 0; order < 2; order++)
        {
            var spheres = new (Vector3, float, float)[12];
            for (int i = 0; i < 12; i++)
            {
                int k = order == 0 ? i : 11 - i;
                // Distance centre à centre = somme des rayons - profondeur : les deux solides sont alignés sur X.
                spheres[i] = (new Vector3(-(1.5f - depths[k]), 0, 0), .5f, 0f);
            }
            Rigid a = new(1000, 1000, spheres) { Position = new(0, 0, 0) };
            Rigid b = new(1000, 1000, (new Vector3(0, 0, 0), 1f, 0f)) { Position = new(0, 0, 0), Velocity = new(-1f, 0, 0) };
            IChassisCollisionBody?[] bodies = [a, b];
            CarContactSolver.Resolve(bodies, new Vector3[2], new float[2], 2);
            float expected = (.031f - ChassisContactModel.PenetrationTolerance) * ChassisContactModel.PenetrationCorrection;
            float shift = (a.Shift - b.Shift).Length();
            Require(MathF.Abs(shift - expected) < 2e-4f, $"correction {shift * 1000:F2} mm au lieu de {expected * 1000:F2} mm (ordre {order}) : le contact le plus profond n'est pas gardé");
        }
        Console.WriteLine("    douze contacts, huit gardés : le plus profond (31 mm) fixe la correction dans les deux ordres de sphères");
    }

    /// <summary>Plus grande interpénétration sphère contre sphère, avec restitution, point et normale (de B vers A) de la paire la plus profonde.</summary>
    private static float Overlap(IChassisCollisionBody a, IChassisCollisionBody b, out float restitution, out Vector3 point, out Vector3 normal)
    {
        float deepest = 0f;
        restitution = 0f;
        point = normal = default;
        for (int i = 0; i < a.CollisionSphereCount; i++)
        {
            a.GetCollisionSphere(i, out Vector3 ca, out float ra, out _, out float ea);
            for (int j = 0; j < b.CollisionSphereCount; j++)
            {
                b.GetCollisionSphere(j, out Vector3 cb, out float rb, out _, out float eb);
                float depth = ra + rb - Vector3.Distance(ca, cb);
                if (depth <= deepest) continue;
                deepest = depth;
                restitution = ChassisContactModel.CombinedRestitution(ea, eb);
                normal = (ca - cb) / Vector3.Distance(ca, cb);
                point = cb + normal * (rb - depth * .5f);
            }
        }
        return deepest;
    }

    // ---- sans contact ----------------------------------------------------------------------------------------------

    /// <summary>À 200 m, le résultat est identique au bit à « adversaires : voitures indépendantes » (même code, plus zéro contact).</summary>
    public static void NoContact(VehicleSpecs specs) => AdversairesScenarios.Independent(specs);

    // ---- zéro allocation -------------------------------------------------------------------------------------------

    /// <summary>Colonne de cinq voitures, la première freinée, les autres à pleine charge : contacts permanents, 0 octet par pas.</summary>
    public static void NoAllocation(VehicleSpecs specs)
    {
        const int cars = 5, warmUp = 400, measured = 2000;
        DriverInputs push = new() { RequestedGear = 2, Throttle = 1f }, hold = new() { RequestedGear = 0, Brake = 1f, Handbrake = 1f };
        IDriverCommandSource Driver(bool front) => new AdversairesScenarios.ConstantDriver(front ? hold : push);
        PhysicsSession session = new(AdversairesScenarios.Solver(specs, false), Driver(false), rate: Rate);
        const float spacing = 4.4f;
        for (int i = 1; i < cars; i++)
            LocalRaceComposer.AddOpponent(session, AdversairesScenarios.Solver(specs, true), Driver(i == cars - 1), AdversairesScenarios.Pose(specs, spacing * i, 0f));
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        for (int i = 0; i < warmUp; i++) session.Advance();
        long contactsBefore = session.CarContactCount;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < measured; i++) session.Advance();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        long contacts = session.CarContactCount - contactsBefore;
        Console.WriteLine($"    {cars} voitures : {contacts} contacts de paires sur {measured} pas, {bytes} octet(s) alloué(s)");
        Require(contacts >= measured, $"voitures pas en contact ({contacts} contacts sur {measured} pas)");
        Require(bytes == 0, $"{bytes} octets alloués sur {measured} pas avec {cars} voitures en contact");
    }
}
