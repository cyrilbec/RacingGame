using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Configuration;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Prélèvement des voitures pour les oiseaux (plan 64) : cadence, contenu, nouvel essai, file pleine, coût et solveur intact.</summary>
public static class WildlifeTrafficScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Trafic : {message}.");
    }

    private static PhysicsSession Build(VehicleSpecs specs, int hz, int opponents, bool configure)
    {
        AdversairesScenarios.ConstantDriver idle = new(default);
        IDriverCommandSource[] others = new IDriverCommandSource[opponents];
        Array.Fill(others, idle);
        (PhysicsSession session, _) = AdversairesScenarios.Build(specs, new SimulationRate(hz), idle, 0f, others);
        if (configure) session.ConfigureWildlifeTraffic();
        return session;
    }

    /// <summary>20 Hz quelle que soit la cadence du solveur : tick 0 puis multiples de FrequencyHz / 20.</summary>
    public static void Cadence(VehicleSpecs specs)
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        {
            PhysicsSession session = Build(specs, hz, 0, configure: false);
            session.ConfigureWildlifeTraffic();
            session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
            for (int i = 0; i < 2 * hz; i++) session.Advance();
            WildlifeTrafficQueue queue = session.WildlifeTraffic!;
            int count = 0;
            while (queue.TryDequeue(out WildlifeTrafficSample sample))
            {
                Require(sample.Tick == (long)count * (hz / 20), $"{hz} Hz : échantillon {count} au tick {sample.Tick}");
                Require(Math.Abs(sample.TimeSeconds - sample.Tick / (double)hz) < 1e-12, $"{hz} Hz : temps de l'échantillon {count}");
                count++;
            }
            Require(count == 41, $"{hz} Hz : {count} échantillons sur 2 s (attendu 41)");
            Console.WriteLine($"    {hz} Hz : {count} échantillons sur 2 s");
        }
    }

    /// <summary>Joueur à l'indice 0 puis les adversaires ; nouvel essai ; file pleine comptée.</summary>
    public static void ContentAndRetry(VehicleSpecs specs)
    {
        PhysicsSession session = Build(specs, 400, 2, configure: true);
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        WildlifeTrafficQueue queue = session.WildlifeTraffic!;
        Require(queue.TryDequeue(out WildlifeTrafficSample first), "aucun échantillon au Reset");
        Require(first.Tick == 0 && first.Attempt == session.Attempt && first.CarCount == 3, "échantillon du Reset (tick 0, essai, 3 voitures)");
        Vector3 player = AdversairesScenarios.Pose(specs, 0f, 0f).PositionMeters;
        Require(first.Cars[0].PositionMeters == player, "joueur absent de l'indice 0");
        Require(first.Cars[1].PositionMeters.Y == 200f && first.Cars[2].PositionMeters.Y == 400f, "adversaires hors ordre");
        for (int i = 0; i < 20; i++) session.Advance();
        Require(queue.TryDequeue(out WildlifeTrafficSample second) && second.Tick == 20 && second.CarCount == 3, "échantillon du tick 20");
        long attempt = session.Attempt;
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        while (queue.TryDequeue(out WildlifeTrafficSample s)) Require(s.Attempt <= attempt + 1, "essai inattendu");
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        Require(queue.TryDequeue(out WildlifeTrafficSample retry) && retry.Tick == 0 && retry.Attempt == attempt + 2, "nouvel essai sans échantillon de tick 0");
        Require(queue.Dropped == 0, "perte sans file pleine");

        // File pleine : 14 s à 400 Hz sans lecteur = 281 échantillons pour 256 places.
        PhysicsSession full = Build(specs, 400, 0, configure: true);
        full.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        for (int i = 0; i < 14 * 400; i++) full.Advance();
        Require(full.WildlifeTraffic!.Dropped == 281 - WildlifeTrafficQueue.DefaultCapacity,
            $"pertes comptées {full.WildlifeTraffic.Dropped} (attendu {281 - WildlifeTrafficQueue.DefaultCapacity})");
        Console.WriteLine($"    file pleine : {full.WildlifeTraffic.Dropped} échantillons perdus et comptés");
    }

    /// <summary>Non configuré : propriété null ; configuré ou non : empreinte du solveur et de l'état de session identiques, 0 octet par pas.</summary>
    public static void Untouched(VehicleSpecs specs)
    {
        Require(Build(specs, 400, 1, configure: false).WildlifeTraffic is null, "file allouée sans configuration");
        var maneuver = AdversairesScenarios.Find("depart-arrete-passages-montants");

        (string Hash, byte[] State) Run(bool configure, out long allocated)
        {
            AdversairesScenarios.ManeuverDriver driver = new(maneuver, specs.SteeringRatio);
            (PhysicsSession session, VehicleSimulator solver) = AdversairesScenarios.Build(specs, new SimulationRate(400), driver, 0f,
                [new AdversairesScenarios.ConstantDriver(default)]);
            if (configure) { session.ConfigureWildlifeTraffic(); session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f)); }
            using SolverFingerprintScenarios.BitHasher hasher = new();
            for (int i = 0; i < 100; i++) session.Advance();
            WildlifeTrafficQueue? queue = session.WildlifeTraffic;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1200; i++)
            {
                PublishedStep step = session.Advance();
                VehicleFrame frame = step.Vehicle;
                hasher.Frame(in frame);
                hasher.Telemetry(solver);
                while (queue is not null && queue.TryDequeue(out _)) { }
            }
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            byte[] state = new byte[session.StateSizeBytes];
            session.SaveState(state);
            return (hasher.Finish(), state);
        }

        var off = Run(false, out long offBytes);
        var on = Run(true, out long onBytes);
        Require(off.Hash == on.Hash && off.State.AsSpan().SequenceEqual(on.State), "le prélèvement change l'empreinte ou l'état de la session");
        Require(onBytes <= offBytes, $"le prélèvement alloue {onBytes - offBytes} octets sur 1 200 pas");
        Console.WriteLine($"    empreinte {off.Hash[..12]}… identique ; allocations {offBytes} octets sans, {onBytes} avec (1 200 pas)");
    }
}
