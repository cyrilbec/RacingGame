using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

public static class MobileObjectScenarios
{
    private static readonly FlatTrack Terrain = new(SurfaceType.TarmacDry);
    private static readonly IDriverCommandSource Neutral = new AdversairesScenarios.ConstantDriver(default);
    private static void Check(bool value, string why)
    { if (!value) throw new InvalidOperationException(why); }

    private static MobileObjectDefinition Cone(string id, Vector3 position) => new(id, position, Vector3.UnitX, Vector3.UnitZ,
        new(.172501f, .172796f, .318842f), 3.2f, new(.14f, .14f, .064f), .55f, .08f, .04f, .12f, .30f);

    private static MobileObjectDefinition Board(Vector3 position) => new("board", position, Vector3.UnitX, Vector3.UnitZ,
        new(.0435f, .52f, 1.035f), 7, new(3.13f, 2.50f, .64f), .50f, .06f, .04f, .12f, .30f,
        rollingResistance: .08f, breakForceNewtons: 800, breakWindowSeconds: .020f,
        [new("plate", new(0, 0, .45f), new(.02f, .50f, .35f), 4, new(.4967f, .1639f, .3339f)),
         new("left", new(0, -.45f, -.01f), new(.026f, .0275f, 1.025f), 1.5f, new(.5257f, .5257f, .00072f)),
         new("right", new(0, .45f, -.01f), new(.026f, .0275f, 1.025f), 1.5f, new(.5257f, .5257f, .00072f))]);

    public static void Publication()
    {
        Check(Marshal.SizeOf<TracksideObjectView>() == 40, "layout natif pack 4 de la pose d'objet");
        Particle car = new();
        using PhysicsSession session = new(car, Neutral);
        TireBarrierDefinition barrier = new("barrier", new(20, 0, 1), -Vector3.UnitX, Vector3.UnitZ,
            1, 1, .5f, [0, 1], [0, 1000], 1000, 500, .25f, ["visual:barrier"]);
        session.ConfigureTireBarriers([barrier]);
        session.ConfigureMobileObjects([Cone("zeta", new(30, 0, 1)), Board(new(10, 0, 1)), Cone("alpha", new(0, 0, 1))], Terrain);
        PublishedStep reset = session.Reset(new(new(-10, 0, 1), Quaternion.Identity));
        Check(reset.TracksideObjectCount == 7, "barriÃ¨re, mobiles et piÃ¨ces prÃ©sents dÃ¨s la remise Ã  zÃ©ro");
        for (uint i = 0; i < reset.TracksideObjectCount; i++)
            Check(reset.TracksideObjects[(int)i].BindingIndex == i, "publication triÃ©e par identifiant stable");
        Check(reset.TracksideObjects[0].Family == 2 && reset.TracksideObjects[0].Flags == 3, "mobile alpha actif et endormi au dÃ©part");
        Check(reset.TracksideObjects[1].Family == 1 && reset.TracksideObjects[1].CompressionMeters == 0, "compression initiale de la barriÃ¨re");
        Check(reset.TracksideObjects[2].Flags == 3 && reset.TracksideObjects[3].Flags == 0, "panneau intact et piÃ¨ces rangÃ©es");

        HostBuffers buffers = new(0, 0, 0, tracksideCapacity: reset.TracksideObjectCount);
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        buffers.PublishTrackside(in reset, coordinates);
        Check(buffers.TracksideObjects.Length == reset.TracksideObjectCount, "buffer hÃ´te expose le nombre exact de poses");
        Check(buffers.TracksideObjects[0].BindingIndex == 0 && buffers.TracksideObjects[0].Pose.Position == coordinates.Position(new(0, 0, 1)),
            "conversion du repÃ¨re depuis le snapshot atomique");
        for (int i = 0; i < 10; i++) buffers.PublishTrackside(in reset, coordinates);
        long allocated = 0;
        for (int i = 0; i < 1000; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            buffers.PublishTrackside(in reset, coordinates);
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Check(allocated == 0, $"copie dans le buffer prÃ©allouÃ© : {allocated} octets allouÃ©s");

        PublishedStep after = session.Reset(new(new(-10, 0, 1), Quaternion.Identity));
        buffers.PublishTrackside(in after, coordinates);
        Check(after.Tick == 0 && buffers.TracksideObjects.Length == 7 && buffers.TracksideObjects[2].Flags == 3
            && buffers.TracksideObjects[3].Flags == 0 && buffers.TracksideObjects[1].CompressionMeters == 0,
            "reset restaure les poses et rÃ©utilise le mÃªme buffer");
    }

    public static void SharedContact()
    {
        Particle a = new(), b = new();
        using PhysicsSession session = new(a, Neutral);
        session.ConfigureMobileObjects([Cone("cone", new(0, 0, 1))], Terrain);
        LocalRaceComposer.AddOpponent(session, b, Neutral, new(new(.2745f, 0, 1), Quaternion.Identity));
        session.Reset(new(new(-.2745f, 0, 1), Quaternion.Identity));
        a.Velocity = new(5, 0, 0); b.Velocity = new(-5, 0, 0);
        session.Advance();
        Check(a.TotalImpulse.Length() > 0 && b.TotalImpulse.Length() > 0, "les deux voitures touchent le même corps au même pas");
        Check(session.MobileObjects.Length == 1, "un seul état partagé");
        Vector3 momentum = 3.2f * session.MobileObjects[0].VelocityMps + a.TotalImpulse + b.TotalImpulse;
        Check(MathF.Abs(momentum.X) < .001f && MathF.Abs(momentum.Y) < .001f, "impulsions réciproques, quantité de mouvement horizontale");
        Console.WriteLine(FormattableString.Invariant($"  deux voitures : impulsions {a.TotalImpulse.X:F5}/{b.TotalImpulse.X:F5} N·s, plot {session.MobileObjects[0].VelocityMps.X:F5} m/s"));
    }

    public static void SleepWakeAndSnapshot()
    {
        Particle car = new();
        using PhysicsSession session = new(car, Neutral);
        session.ConfigureMobileObjects([Cone("cone", new(0, 0, .318842f))], Terrain);
        session.Reset(new(new(-.2745f, 0, .318842f), Quaternion.Identity));
        car.Velocity = new(5, 0, 0);
        for (int i = 0; i < 3; i++) session.Advance();
        Check(car.TotalImpulse.X < 0 && session.MobileObjects[0].VelocityMps.X > 0, "choc simple et impulsion opposée");
        car.Park();
        byte[] snapshot = new byte[session.StateSizeBytes]; session.SaveState(snapshot);
        for (int i = 0; i < 20; i++) session.Advance();
        MobileObjectState[] replay = session.MobileObjects.ToArray();
        session.LoadState(snapshot);
        for (int i = 0; i < 20; i++) session.Advance();
        Check(session.MobileObjects.ToArray().SequenceEqual(replay), "restauration et poursuite au bit de l'état mobile");
        int waited = 0;
        while (!session.MobileObjects[0].Sleeping && waited++ < 10000) session.Advance();
        MobileObjectState afterWait = session.MobileObjects[0];
        Check(afterWait.Sleeping, $"sommeil après repos en moins de 10 s (v={afterWait.VelocityMps.Length():F4}, w={afterWait.AngularVelocityRadPerSec.Length():F4}, pos={afterWait.PositionMeters})");
        MobileObjectState asleep = session.MobileObjects[0];
        for (int i = 0; i < 100; i++) session.Advance();
        Check(session.MobileObjects[0].PositionMeters == asleep.PositionMeters && session.MobileObjects[0].Orientation == asleep.Orientation,
            "objet endormi sans dérive");
        car.Position = asleep.PositionMeters - .5f * Vector3.UnitX; car.Velocity = new(5, 0, 0);
        Vector3 impulseBefore = car.TotalImpulse;
        for (int i = 0; i < 100 && car.TotalImpulse == impulseBefore; i++) session.Advance();
        Check(car.TotalImpulse != impulseBefore && !session.MobileObjects[0].Sleeping, "géométrie au repos détectable et réveil");
        Console.WriteLine(FormattableString.Invariant($"  sommeil après {waited} ms, réveil à {session.MobileObjects[0].VelocityMps.Length():F3} m/s"));
    }

    public static void FastAndObjectContact()
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        {
            Particle car = new();
            using PhysicsSession session = new(car, Neutral, rate: new(hz));
            MobileObjectDefinition thin = new("thin", new(0, 0, 1), Vector3.UnitX, Vector3.UnitZ,
                new(.02f, .2f, .2f), 3.2f, new(.04f, .04f, .04f), .55f, .08f, .04f, .12f, .30f);
            session.ConfigureMobileObjects([thin], Terrain);
            session.Reset(new(new(-.15f, 0, 1), Quaternion.Identity)); car.Velocity = new(90, 0, 0);
            session.Advance();
            Check(car.TotalImpulse.X < 0 && session.MobileObjects[0].VelocityMps.X > 0, $"balayage à 90 m/s, {hz} Hz");
            Check(car.Position.X < session.MobileObjects[0].PositionMeters.X, "la voiture ne traverse pas l'objet");
        }
        Particle source = new();
        using PhysicsSession pair = new(source, Neutral);
        pair.ConfigureMobileObjects([Cone("a", new(0, 0, 1)), Cone("b", new(.5f, 0, 1))], Terrain);
        pair.Reset(new(new(-.2745f, 0, 1), Quaternion.Identity)); source.Velocity = new(5, 0, 0);
        for (int i = 0; i < 3; i++) pair.Advance(); source.Park();
        for (int i = 0; i < 120; i++) pair.Advance();
        Check(pair.MobileObjects[1].PositionMeters.X > .5f && pair.MobileObjects[1].VelocityMps.X > 0, "transfert de quantité de mouvement entre objets");
    }

    public static void BreakingAndReset()
    {
        foreach (int hz in new[] { 400, 800, 1000, 2000 })
        foreach (float targetImpulse in new[] { 12f, 20f })
        {
            Particle car = new();
            using PhysicsSession session = new(car, Neutral, rate: new(hz));
            MobileObjectDefinition board = Board(new(0, 0, 1.035f));
            session.ConfigureMobileObjects([board], Terrain);
            session.Reset(new(new(-.1435f, 0, 1.035f), Quaternion.Identity));
            car.Velocity = new(targetImpulse * (1f / 7) / 1.06f, 0, 0);
            float peakForce = 0;
            session.Advance();
            peakForce = MathF.Max(peakForce, session.MobileObjects[0].MeanForceNewtons);
            float measuredImpulse = -car.TotalImpulse.X; car.Park();
            for (int i = 0; i < hz / 20; i++)
            { session.Advance(); peakForce = MathF.Max(peakForce, session.MobileObjects[0].MeanForceNewtons); }
            bool shouldBreak = targetImpulse >= 16;
            Check(MathF.Abs(measuredImpulse - targetImpulse) < .3f,
                $"impulsion mesurée encadrant le seuil à {hz} Hz, {targetImpulse} N·s : {measuredImpulse:F3} N·s");
            Check(session.MobileObjects[0].Broken == shouldBreak, $"verdict de rupture stable à {hz} Hz, {targetImpulse} N·s");
            Check(shouldBreak ? peakForce >= 800 : peakForce < 800, "fenêtre de 20 ms : 600 ou 1000 N");
            Check(session.MobileObjects.Length == 4, "buffer parent et trois pièces préallouées");
            int activePieces = 0;
            for (int i = 1; i < 4; i++) if (session.MobileObjects[i].Active) activePieces++;
            Check(activePieces == (shouldBreak ? 3 : 0), "activation unique des trois pièces au seuil");
            if (shouldBreak)
            {
                Vector3 momentum = default;
                for (int i = 0; i < 3; i++) momentum += board.Pieces[i].MassKg * session.MobileObjects[i + 1].VelocityMps;
                // Ground friction is external after separation; momentum cannot grow without contact.
                Check(momentum.X >= -.1f && momentum.X <= measuredImpulse + .2f, "quantité de mouvement bornée des pièces");
                for (int i = 0; i < 10 * hz; i++) session.Advance();
                Check(session.MobileObjects[0].Broken && !session.MobileObjects[0].Active, "panneau cassé une seule fois");
                for (int i = 1; i < 4; i++) Check(session.MobileObjects[i].Sleeping,
                    $"pièces stabilisées au repos (v={session.MobileObjects[i].VelocityMps.Length():F4}, w={session.MobileObjects[i].AngularVelocityRadPerSec.Length():F4}, pos={session.MobileObjects[i].PositionMeters})");
            }
            session.Reset(new(new(-.1435f, 0, 1.035f), Quaternion.Identity));
            Check(!session.MobileObjects[0].Broken && session.MobileObjects[0].Active && session.MobileObjects[0].PositionMeters == board.PositionMeters
                && session.MobileObjects[0].VelocityMps == default && session.MobileObjects[0].MeanForceNewtons == 0, "reset : panneau reconstitué et historique vidé");
            for (int i = 1; i < 4; i++) Check(!session.MobileObjects[i].Active, "pièces rangées après reset");
            Console.WriteLine(FormattableString.Invariant($"  {hz} Hz, {measuredImpulse:F3} N·s, pic moyen {peakForce:F1} N, rupture {shouldBreak}"));
        }
        Publication();
    }

    public static void UnconfiguredFingerprint(VehicleSpecs specs, StageSetup stage)
    {
        VehicleSimulator a = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        VehicleSimulator b = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        using PhysicsSession plain = new(a, new AdversairesScenarios.ConstantDriver(default));
        using PhysicsSession empty = new(b, new AdversairesScenarios.ConstantDriver(default));
        empty.ConfigureMobileObjects([], stage.Terrain);
        VehicleSpawn spawn = stage.GetSpawn(specs, out _);
        PublishedStep plainReset = plain.Reset(spawn), emptyReset = empty.Reset(spawn);
        Check(plainReset.TracksideObjectCount == 0 && emptyReset.TracksideObjectCount == 0,
            "circuit sans configuration : aucune pose dynamique publiÃ©e");
        for (int i = 0; i < 1000; i++) { plain.Advance(); empty.Advance(); }
        byte[] left = new byte[plain.StateSizeBytes], right = new byte[empty.StateSizeBytes];
        plain.SaveState(left); empty.SaveState(right);
        Check(left.AsSpan().SequenceEqual(right), "empreinte sans configuration mobile inchangée au bit");
    }

    public static void Manifest(string stageDirectory)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        using Stream source = Open("obstacles.json");
        StageSolid[] originals = JsonSerializer.Deserialize(source, SessionJsonContext.Stage.StageSolidArray)!;
        TireBarrierManifest.Result actual = TireBarrierManifest.Load(Open, originals);
        Check(actual.Diagnostics.Length == 0 && actual.Mobiles.Length == 62, string.Join("; ", actual.Diagnostics));
        Check(actual.Mobiles.Single(x => x.Id == "sebring-board-590").Pieces.Length == 3, "panneau réel et trois pièces");
        StageSetup stage = StagePackage.Read(Open).Load(Open);
        Check(stage.MobileObjects.Length == 62, "définitions mobiles transmises à StageSetup");

        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(stageDirectory, "trackside_physics.json")))!.AsObject();
        JsonArray mobiles = new();
        foreach (JsonNode? item in root["objects"]!.AsArray())
            if (item!["family"]!.GetValue<string>() == "mobile") mobiles.Add(item.DeepClone());
        root["objects"] = mobiles;
        JsonNode cone = mobiles.Single(x => x!["id"]!.GetValue<string>() == "sebring-cone-490")!;
        // The GLB-identified Sebring cone has no source collision to replace.
        Stream Changed(string file) => file == "trackside_physics.json" ? new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString())) : Open(file);
        TireBarrierManifest.Result replaced = TireBarrierManifest.Load(Changed, originals);
        Check(replaced.Mobiles.Length == 62 && replaced.Diagnostics.Length == 0 && replaced.Obstacles.SequenceEqual(originals),
            "mobile validé sans collision source : conserver les collisions d'origine");
        root["profiles"]!["traffic-cone"]!["massKg"] = 0;
        TireBarrierManifest.Result fallback = TireBarrierManifest.Load(Changed, originals);
        Check(fallback.Mobiles.Length == 16 && fallback.Mobiles.Any(x => x.Id == "sebring-board-590") && fallback.Diagnostics.Length > 0
            && fallback.Obstacles.SequenceEqual(originals), "profil invalide : signalement et conservation atomique de la collision source");
    }

    /// <summary>Publication du bord de piste : chaque circuit à manifeste (Sebring 96 corps, Daytona 201 avec les morceaux) doit se composer et publier tous ses corps au reset.</summary>
    public static void PublicationTousCircuits(string stagesDirectory, VehicleConfiguration configuration, VehicleSpecs specs)
    {
        foreach (string stageDirectory in Directory.EnumerateDirectories(stagesDirectory).OrderBy(d => d, StringComparer.Ordinal))
        {
            if (!File.Exists(Path.Combine(stageDirectory, "trackside_physics.json"))) continue;
            Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
            StageSetup stage = StagePackage.Read(Open).Load(Open);
            if (stage.MobileObjects.Length + stage.TireBarriers.Length == 0) continue;
            int bodies = stage.TireBarriers.Length + stage.MobileObjects.Sum(m => 1 + m.Pieces.Length);
            ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(SimulationRate.DefaultFrequencyHz)));
            using PhysicsSession session = composed.Session;
            PublishedStep reset = session.Reset(stage.GetSpawn(specs, out _));
            Check(reset.TracksideObjectCount == bodies,
                $"{Path.GetFileName(stageDirectory)} : {reset.TracksideObjectCount} corps publiés au reset, {bodies} attendus");
        }
    }

    /// <summary>Aucun plafond de publication : 512 puis 4 500 corps (au-delà de 255 et de 4 096) publiés triés au reset et à chaque pas, sans allocation par pas.</summary>
    public static void PublicationTousCircuitsSansPlafond()
    {
        foreach (int bodies in new[] { 512, 4500 })
        {
            using PhysicsSession session = new(new Particle(), Neutral);
            session.ConfigureTireBarriers(Enumerable.Range(0, bodies).Select(i => new TireBarrierDefinition($"barrier-{(bodies - i):D5}", new(20 + i, 0, 1),
                -Vector3.UnitX, Vector3.UnitZ, 1, 1, .5f, [0, 1], [0, 1000], 1000, 500, .25f, ["visual:barrier"])).ToArray());
            PublishedStep reset = session.Reset(new(new(-10, 0, 1), Quaternion.Identity));
            Check(reset.TracksideObjectCount == bodies && reset.TracksideObjects.Length == bodies, $"{bodies} corps : {reset.TracksideObjectCount} publiés au reset");
            PublishedStep step = session.Advance();
            Check(step.TracksideObjectCount == bodies, $"{bodies} corps : {step.TracksideObjectCount} publiés au pas");
            for (int i = 0; i < bodies; i++)
                Check(step.TracksideObjects[i].BindingIndex == (uint)i && step.TracksideObjects[i].Family == 1, $"{bodies} corps : rang {i} hors ordre");
            Check(step.TracksideObjects[0].PositionMeters.X == 20 + bodies - 1 && step.TracksideObjects[bodies - 1].PositionMeters.X == 20,
                $"{bodies} corps : tri par identifiant");
            for (int i = 0; i < 20; i++) session.Advance();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) session.Advance();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(allocated == 0, $"{bodies} corps : {allocated} octets alloués sur 20 pas (attendu 0)");
        }
    }

    /// <summary>Grille spatiale contre boucles complètes : session Sebring de 20 s lancée sur un mobile réel, empreinte identique au bit.</summary>
    public static void GrilleIdentiqueBoucle(string stageDirectory, VehicleConfiguration configuration, VehicleSpecs specs)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        StageSetup stage = StagePackage.Read(Open).Load(Open);
        MobileObjectDefinition target = stage.MobileObjects.Single(x => x.Id == "sebring-cone-490");
        VehicleSpawn reference = stage.GetSpawn(specs, out _);
        Vector3 heading = Vector3.Transform(Vector3.UnitX, reference.Orientation);
        heading = Vector3.Normalize(new(heading.X, heading.Y, 0));
        // Départ à 30 m du cône, dans le cap de la ligne de départ, pleins gaz : la voiture traverse les mobiles du secteur.
        VehicleSpawn spawn = reference with { PositionMeters = new(target.PositionMeters.X - 30 * heading.X, target.PositionMeters.Y - 30 * heading.Y, reference.PositionMeters.Z) };
        (string Hash, MobileObjectState[] Final, int Moved) Run(bool grid)
        {
            SimulationRate rate = new(SimulationRate.DefaultFrequencyHz);
            DriverInputs throttle = new() { Throttle = 1f, RequestedGear = 1 }; // le point mort (RequestedGear = 0) est respecté : sans rapport demandé la voiture reste immobile
            ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, rate,
                DriverOverride: new AdversairesScenarios.ConstantDriver(throttle)));
            using PhysicsSession session = composed.Session;
            using SolverFingerprintScenarios.BitHasher hasher = new();
            session.MobileGridEnabled = grid;
            session.Reset(spawn);
            bool[] touched = new bool[session.MobileObjects.Length];
            for (int i = 0; i < 20 * rate.FrequencyHz; i++)
            {
                VehicleFrame frame = session.Advance().Vehicle;
                hasher.Frame(in frame);
                for (int m = 0; m < touched.Length; m++) touched[m] |= !session.MobileObjects[m].Sleeping && session.MobileObjects[m].Active;
            }
            MobileObjectState[] final = session.MobileObjects.ToArray();
            return (hasher.Finish(), final, touched.Count(t => t));
        }
        var full = Run(false);
        var gridded = Run(true);
        Console.WriteLine($"  empreinte boucle complète {full.Hash[..16]}, grille {gridded.Hash[..16]}, {gridded.Moved} mobiles touchés sur {gridded.Final.Length}");
        Check(full.Moved > 0, "GrilleIdentiqueBoucle : aucun mobile touché, scénario sans effet sur les contacts");
        Check(full.Hash == gridded.Hash, "GrilleIdentiqueBoucle : empreinte du véhicule différente entre grille et boucle complète");
        Check(full.Final.SequenceEqual(gridded.Final), "GrilleIdentiqueBoucle : états mobiles finaux différents entre grille et boucle complète");
    }

    public sealed class Particle : IVehicleSimulation, IChassisCollisionBody, ISimulationStateStore
    {
        public Vector3 Position, Velocity, TotalImpulse;
        private Vector3 _impulse;
        public int CollisionSphereCount => 1;
        private VehicleFrame Frame => new(new(Position, Quaternion.Identity, Velocity, default, 1000, 1));
        public VehicleFrame Reset(in VehicleSpawn spawn)
        { Position = spawn.PositionMeters; Velocity = default; _impulse = TotalImpulse = default; return Frame; }
        public VehicleFrame Step(float dt, in DriverInputs command)
        { Velocity += _impulse / 1000; Position += dt * Velocity; _impulse = default; return Frame; }
        public void Park() { Position = new(-100, 0, 1); Velocity = _impulse = default; }
        public void GetBoundingSphere(out Vector3 center, out float radius) { center = Position; radius = .1f; }
        public void GetCollisionSphere(int index, out Vector3 center, out float radius, out float friction, out float restitution)
        { center = Position; radius = .1f; friction = 0; restitution = .08f; }
        public Vector3 ContactVelocityAt(Vector3 point) => Velocity + _impulse / 1000;
        public float InverseContactMass(Vector3 point, Vector3 direction) => .001f;
        public void ApplyContactImpulse(Vector3 point, Vector3 impulse) { TotalImpulse += impulse; _impulse += impulse; }
        public int StateSizeBytes => 48;
        public void SaveState(Span<byte> destination)
        {
            Span<Vector3> values = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Vector3>(destination);
            values[0] = Position; values[1] = Velocity; values[2] = _impulse; values[3] = TotalImpulse;
        }
        public void LoadState(ReadOnlySpan<byte> source)
        {
            ReadOnlySpan<Vector3> values = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Vector3>(source);
            Position = values[0]; Velocity = values[1]; _impulse = values[2]; TotalImpulse = values[3];
        }
    }
}
