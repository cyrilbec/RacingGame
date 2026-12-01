using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Collisions entre voitures (plan 29, prompt 06) : choc frontal, sans contact, zéro allocation.</summary>
internal static class CollisionsScenarios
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
        PhysicsSession session = new(solverA, idle, rate: Rate);
        session.AddOpponent(solverB, idle, AdversairesScenarios.Pose(mercedes, gap, 0f, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI)));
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
        Vector3 spinA = default, spinB = default, afterA = default, afterB = default, pointAfterA = default, pointAfterB = default;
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
            solverA.GetBoundingSphere(out Vector3 centerA, out _);
            solverB.GetBoundingSphere(out Vector3 centerB, out _);
            offsetA = point - centerA;
            offsetB = point - centerB;
            // Le contact vient d'être résolu : les impulsions sont accumulées dans les solveurs, appliquées au début du pas suivant.
            beforeA = (Vector3)Velocity.GetValue(solverA)!; beforeB = (Vector3)Velocity.GetValue(solverB)!;
            spinA = (Vector3)AngularVelocity.GetValue(solverA)!; spinB = (Vector3)AngularVelocity.GetValue(solverB)!;
            afterA = solverA.ContactVelocityAt(centerA); afterB = solverB.ContactVelocityAt(centerB);
            pointAfterA = solverA.ContactVelocityAt(point); pointAfterB = solverB.ContactVelocityAt(point);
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
            session.AddOpponent(AdversairesScenarios.Solver(specs, true), Driver(i == cars - 1), AdversairesScenarios.Pose(specs, spacing * i, 0f));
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
