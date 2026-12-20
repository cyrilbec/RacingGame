using RacingGame.Race.Server;
using RacingGame.Physics;
using RacingGame.Harness;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

public static class TireBarrierScenarios
{
    private static void Check(bool value, string why)
    { if (!value) throw new InvalidOperationException(why); }

    public static void Contact(VehicleSpecs stock, StageSetup stage)
    {
        foreach (int hz in new[] { 1000, 2000 })
        foreach (float speed in new[] { 5f, 35f, 90f })
        foreach (float angle in new[] { 0f, MathF.PI / 6 })
        {
            var soft = Trial(stock, stage, hz, speed, angle, true);
            var wall = Trial(stock, stage, hz, speed, angle, false);
            Check(soft.Depth <= 1.072f, "traversée de la butée");
            Check(soft.Peak < wall.Peak && soft.Rebound < wall.Rebound, "pic/rebond amortis inférieurs au mur");
            Check(soft.Compression > 0 && soft.Compression <= 1.069826f, "compression physique bornée");
            Console.WriteLine(FormattableString.Invariant($"  {hz} Hz, {speed} m/s, {angle * 180 / MathF.PI:F0}° : pic {soft.Peak:F0}/{wall.Peak:F0} m/s², rebond {soft.Rebound:F3}/{wall.Rebound:F3} m/s, course {soft.Depth:F4} m"));
        }
    }

    private readonly record struct Result(float Peak, float Rebound, float Depth, float Compression);
    private static Result Trial(VehicleSpecs specs, StageSetup stage, int hz, float speed, float angle, bool soft)
    {
        specs.ChassisCollisionSpheres = [new(specs.CenterOfMassFromAxleMidpointMeters, .1f, 0, .12f)];
        Vector3 start = stage.GetSpawn(specs, out _).PositionMeters + 2 * Vector3.UnitZ;
        Vector3 face = start + .22f * Vector3.UnitX;
        TireBarrierDefinition definition = Definition(face, "test");
        Vector3 stop = face + (soft ? definition.StrokeMeters : 0) * Vector3.UnitX;
        StageCollisionQuery wall = new([new(stop + .02f * Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX, new(5, 2, .02f))]);
        VehicleSimulator solver = new(new SimulationSetup(specs, stage.Terrain, wall));
        using PhysicsSession session = new(solver, new AdversairesScenarios.ConstantDriver(default), rate: new(hz));
        if (soft) session.ConfigureTireBarriers([definition]);
        session.Reset(new(start, Quaternion.Identity));
        ChassisContactFields.LinearVelocity.SetValue(solver, speed * new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0));
        float prior = speed * MathF.Cos(angle), peak = 0, rebound = 0, depth = 0, compression = 0;
        for (int i = 0; i < hz / 2; i++)
        {
            session.Advance();
            solver.GetCollisionSphere(0, out Vector3 p, out _, out _, out _);
            float vx = solver.ReadSnapshot().LinearVelocityMps.X;
            peak = MathF.Max(peak, (prior - vx) * hz);
            rebound = MathF.Max(rebound, -vx);
            depth = MathF.Max(depth, p.X + .1f - face.X);
            if (soft) compression = MathF.Max(compression, session.TireBarrierCompressions[0]);
            prior = vx;
        }
        return new(peak, rebound, depth, compression);
    }

    public static TireBarrierDefinition Definition(Vector3 face, string id) =>
        new(id, face, -Vector3.UnitX, Vector3.UnitZ, 5, 2, 1.069826f,
            [0, .5f, .85f, 1], [0, 25000, 85000, 180000], 45000, 10000, .25f);

    public static void SharedAndReset(VehicleSpecs specs, StageSetup stage)
    {
        specs.ChassisCollisionSpheres = [new(specs.CenterOfMassFromAxleMidpointMeters, .1f, 0, .12f)];
        Vector3 start = stage.GetSpawn(specs, out _).PositionMeters + 2 * Vector3.UnitZ;
        VehicleSimulator a = new(new SimulationSetup(specs, stage.Terrain)), b = new(new SimulationSetup(specs, stage.Terrain));
        using PhysicsSession session = new(a, new AdversairesScenarios.ConstantDriver(default));
        session.ConfigureTireBarriers([Definition(start + .15f * Vector3.UnitX, "a"), Definition(start + .15f * Vector3.UnitX + 10 * Vector3.UnitY, "b")]);
        LocalRaceComposer.AddOpponent(session, b, new AdversairesScenarios.ConstantDriver(default), new(start + Vector3.UnitY, Quaternion.Identity));
        session.Reset(new(start, Quaternion.Identity));
        ChassisContactFields.LinearVelocity.SetValue(a, 5 * Vector3.UnitX);
        ChassisContactFields.LinearVelocity.SetValue(b, 5 * Vector3.UnitX);
        for (int i = 0; i < 100; i++) session.Advance();
        float compression = session.TireBarrierCompressions[0];
        Check(compression > 0 && session.TireBarrierCompressions[1] == 0, "état partagé et segment distant intact");
        byte[] snapshot = new byte[session.StateSizeBytes]; session.SaveState(snapshot);
        for (int i = 0; i < 2000; i++) session.Advance();
        Check(session.TireBarrierCompressions[0] < compression, "récupération sans rupture");
        session.LoadState(snapshot);
        Check(session.TireBarrierCompressions[0] == compression, "restauration exacte de la compression");
        session.Reset(new(start, Quaternion.Identity));
        Check(session.TireBarrierCompressions[0] == 0, "reset de la compression");
    }

    // Les index changent avec le lot : l'objet est retrouvé par sa famille.
    private static JsonNode Tire(JsonObject root) => root["objects"]!.AsArray().Single(x => x!["id"]!.GetValue<string>() == "sebring-tires-5418")!;
    private static JsonNode Other(JsonObject root) => root["objects"]!.AsArray().First(x => x!["family"]!.GetValue<string>() != "tireBarrier")!;

    public static void Manifest(string stageDirectory)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        using Stream source = Open("obstacles.json");
        StageSolid[] originals = JsonSerializer.Deserialize(source, SessionJsonContext.Stage.StageSolidArray)!;
        string text = File.ReadAllText(Path.Combine(stageDirectory, "trackside_physics.json"));
        TireBarrierManifest.Result valid = TireBarrierManifest.Load(Open, originals);
        Check(valid.Barriers.Length > 1 && valid.Diagnostics.Length == 0, string.Join("; ", valid.Diagnostics));
        TireBarrierDefinition b = valid.Barriers.Single(x => x.Id == "sebring-tires-5418");
        StageCollisionQuery query = new(valid.Obstacles);
        Check(!query.TryQueryCollision(b.FaceMeters + .05f * b.Normal, .1f, out _), "ancienne face désactivée");
        Check(query.TryQueryCollision(b.FaceMeters - b.Normal * b.StrokeMeters, .1f, out _), "butée active");
        Check(query.TryQueryCollision(originals[242].Center + 2 * Vector3.UnitZ, .1f, out _), "collision originale conservée hors hauteur");
        foreach (Action<JsonObject> corrupt in new Action<JsonObject>[]
        {
            root => root["schemaVersion"] = 2,
            root => root["frame"] = "Godot",
            root => root["sourcesSha256"]!["obstacles.json"] = "stale",
            root => Tire(root)["forward"]!["x"] = 4,
            root => Tire(root)["replaceObstacles"]![0] = originals.Length,
            root => root["profiles"]!["tire-row"]!["compressionNsPerM"] = -1,
            root => root["profiles"]!["tire-row"]!["forceCurve"]![1]![1] = -1,
            root => Other(root)["id"] = "sebring-tires-5418",
            root => { JsonNode copy = Tire(root).DeepClone(); copy["id"] = "duplicate-claims"; root["objects"]!.AsArray().Add(copy); },
            root => Tire(root)["visuals"]![0]!["indices"]![0]![0] = int.MaxValue,
        })
        {
            JsonObject root = JsonNode.Parse(text)!.AsObject(); corrupt(root);
            Stream Changed(string file) => file == "trackside_physics.json"
                ? new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString())) : Open(file);
            TireBarrierManifest.Result result = TireBarrierManifest.Load(Changed, originals);
            // Erreur d'en-tête : tout est rejeté ; erreur d'entrée : seules les entrées fautives gardent leur collision d'origine.
            bool whole = root["schemaVersion"]!.GetValue<int>() != 1 || root["frame"]!.GetValue<string>() != "ISO8855"
                || root["sourcesSha256"]!["obstacles.json"]!.GetValue<string>() == "stale"
                || root["profiles"]!["tire-row"]!["compressionNsPerM"]!.ToJsonString().StartsWith('-')
                || root["profiles"]!["tire-row"]!["forceCurve"]![1]![1]!.ToJsonString().StartsWith('-');
            Check(result.Diagnostics.Length > 0 && result.Barriers.Length < valid.Barriers.Length, "entrée invalide : repli et diagnostic");
            Check(!whole || result.Barriers.Length == 0, "erreur globale : aucune barrière");
        }
        Stream Missing(string file) => file == "trackside_physics.json" ? throw new FileNotFoundException() : Open(file);
        TireBarrierManifest.Result missing = TireBarrierManifest.Load(Missing, originals);
        Check(ReferenceEquals(missing.Obstacles, originals) && missing.Barriers.Length == 0 && missing.Diagnostics.Length == 0, "absence normale : géométrie inchangée");
    }

    public static void UnconfiguredFingerprint(VehicleSpecs specs, StageSetup stage)
    {
        VehicleSimulator a = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        VehicleSimulator b = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        using PhysicsSession plain = new(a, new AdversairesScenarios.ConstantDriver(default));
        using PhysicsSession empty = new(b, new AdversairesScenarios.ConstantDriver(default));
        empty.ConfigureTireBarriers([]);
        VehicleSpawn spawn = stage.GetSpawn(specs, out _);
        plain.Reset(spawn); empty.Reset(spawn);
        for (int i = 0; i < 1000; i++) { plain.Advance(); empty.Advance(); }
        byte[] left = new byte[plain.StateSizeBytes], right = new byte[empty.StateSizeBytes];
        plain.SaveState(left); empty.SaveState(right);
        Check(left.AsSpan().SequenceEqual(right), "empreinte sans configuration inchangée au bit");
    }

    public static void CycleAndJunction()
    {
        foreach (int hz in new[] { 1000, 2000 })
        {
            TireBarrierDefinition whole = Definition(Vector3.Zero, "whole");
            TireBarrierDefinition Half(string id, float y) => new(id, new(0, y, 0), -Vector3.UnitX, Vector3.UnitZ,
                2.5f, 2, whole.StrokeMeters, [0, .5f, .85f, 1], [0, 25000, 85000, 180000], 45000, 10000, .25f);
            var one = Cycle([whole], hz);
            var joined = Cycle([Half("left", -2.5f), Half("right", 2.5f)], hz);
            Check(one == joined, "jonction coplanaire : une seule charge, sans double activation");
        }

        static (Vector3, Vector3) Cycle(TireBarrierDefinition[] definitions, int hz)
        {
            Particle body = new();
            using PhysicsSession session = new(body, new AdversairesScenarios.ConstantDriver(default), rate: new(hz));
            session.ConfigureTireBarriers(definitions);
            VehicleSpawn spawn = new(new(-.22f, 0, 0), Quaternion.Identity);
            session.Reset(spawn); body.Velocity = new(5, 0, 0);
            float initialEnergy = 12500, previousEnergy = initialEnergy, maximum = 0;
            for (int step = 0; step < 4 * hz; step++)
            {
                session.Advance();
                float energy = .5f * 1000 * body.Velocity.LengthSquared();
                for (int i = 0; i < definitions.Length; i++)
                {
                    float compression = session.TireBarrierCompressions[i];
                    maximum = MathF.Max(maximum, compression);
                    energy += definitions[i].EnergyJoules(compression);
                }
                Check(energy <= previousEnergy + .02f, "cycle passif : énergie cinétique + élastique non croissante");
                previousEnergy = energy;
            }
            Check(maximum > .05f && session.TireBarrierCompressions[0] < .00001f, "compression puis retour libre");
            Check(body.Velocity.X < 0 && previousEnergy < initialEnergy, "rebond et perte nette d'énergie");
            Check(!body.Pulled, "aucune force de traction");
            return (body.Position, body.Velocity);
        }
    }

    private sealed class Particle : IVehicleSimulation, IChassisCollisionBody
    {
        public Vector3 Position, Velocity;
        private Vector3 _impulse;
        public bool Pulled;
        public int CollisionSphereCount => 1;
        private VehicleFrame Frame => new(new(Position, Quaternion.Identity, Velocity, default, 1000, 1));
        public VehicleFrame Reset(in VehicleSpawn spawn) { Position = spawn.PositionMeters; Velocity = default; _impulse = default; Pulled = false; return Frame; }
        public VehicleFrame Step(float dt, in DriverInputs command)
        { Vector3 next = Velocity + _impulse / 1000; Position += .5f * dt * (Velocity + next); Velocity = next; _impulse = default; return Frame; }
        public void GetBoundingSphere(out Vector3 center, out float radius) { center = Position; radius = .1f; }
        public void GetCollisionSphere(int index, out Vector3 center, out float radius, out float friction, out float restitution)
        { center = Position; radius = .1f; friction = restitution = 0; }
        public Vector3 ContactVelocityAt(Vector3 point) => Velocity + _impulse / 1000;
        public float InverseContactMass(Vector3 point, Vector3 direction) => .001f;
        public void ApplyContactImpulse(Vector3 point, Vector3 impulse) { Pulled |= impulse.X > 0; _impulse += impulse; }
    }
}
