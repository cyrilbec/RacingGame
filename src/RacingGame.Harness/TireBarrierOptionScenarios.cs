using RacingGame.Physics;
using RacingGame.Harness;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>Plan 114, contrat-option.md : option <c>simulation.tireBarriers</c> coupée = manifeste sans objet <c>tireBarrier</c>, au bit près.</summary>
public static class TireBarrierOptionScenarios
{
    private const int Hz = 2000, Steps = 2000;
    private const float V0 = 27.78f;

    private static void Check(bool value, string why)
    { if (!value) throw new InvalidOperationException("TireBarrierOptionOff : " + why); }

    public static void Off(string stageDirectory, VehicleConfiguration configuration, VehicleSpecs specs)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        StagePackage package = StagePackage.Read(Open);
        StageSetup full = package.Load(Open);
        StageSetup off = package.Load(Open, tireBarriers: false);

        // Manifeste en mémoire sans objet de famille tireBarrier (sourcesSha256 inchangé).
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(stageDirectory, "trackside_physics.json")))!.AsObject();
        JsonArray objects = root["objects"]!.AsArray();
        foreach (JsonNode? entry in objects.Where(x => x!["family"]!.GetValue<string>() == "tireBarrier").ToArray()) objects.Remove(entry);
        byte[] filtered = Encoding.UTF8.GetBytes(root.ToJsonString());
        Stream Filtered(string file) => file == "trackside_physics.json" ? new MemoryStream(filtered) : Open(file);
        StageSetup reference = package.Load(Filtered);

        Check(full.TireBarriers.Length > 0, "le manifeste complet ne définit aucune barrière");
        Check(off.TireBarriers.Length == 0 && reference.TireBarriers.Length == 0, "barrière restante option coupée");

        TireBarrierDefinition barrier = full.TireBarriers.Single(x => x.Id == "sebring-tires-5418");
        string hashOff = Impact(configuration, specs, off, barrier, out float peakOff);
        string hashReference = Impact(configuration, specs, reference, barrier, out float peakReference);
        string hashFull = Impact(configuration, specs, full, barrier, out float peakFull);
        Console.WriteLine(FormattableString.Invariant(
            $"  TireBarrierOptionOff pic coupée={peakOff / 9.80665f:F1} g, référence={peakReference / 9.80665f:F1} g, complet={peakFull / 9.80665f:F1} g ; empreinte {hashOff[..16]}"));
        Check(hashOff == hashReference, "empreintes différentes entre option coupée et manifeste sans pneus");
        Check(peakOff > peakFull, "l'impact rigide doit dépasser l'impact déformable (le choc n'a pas lieu ?)");
        Check(hashOff != hashFull, "l'option coupée ne change rien par rapport au manifeste complet");
    }

    private static string Impact(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage, TireBarrierDefinition barrier, out float peak)
    {
        Vector3 n = barrier.Normal;
        Quaternion heading = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(-n.Y, -n.X));
        VehicleSpawn real = stage.GetSpawn(in specs, out _);
        float Ground(Vector3 p) => stage.Terrain.TryQuery(p, out TrackSurfaceSample s) ? s.HeightMeters : 0f;
        float lift = real.PositionMeters.Z - Ground(real.PositionMeters);
        Vector3 Pose(float back)
        {
            Vector3 p = barrier.FaceMeters + back * n;
            return new(p.X, p.Y, Ground(p) + lift);
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(Hz),
            DriverOverride: new AdversairesScenarios.ConstantDriver(default)));
        using PhysicsSession session = composed.Session;
        VehicleSimulator solver = (VehicleSimulator)composed.Solver;
        session.Reset(new(Pose(4f), heading));
        float gap = float.PositiveInfinity;
        for (int i = 0; i < solver.CollisionSphereCount; i++)
        {
            solver.GetCollisionSphere(i, out Vector3 c, out float r, out _, out _);
            gap = MathF.Min(gap, Vector3.Dot(c - barrier.FaceMeters, n) - r);
        }
        session.Reset(new(Pose(4f - (gap - .5f)), heading));
        ChassisContactFields.LinearVelocity.SetValue(solver, V0 * -n);

        using SolverFingerprintScenarios.BitHasher hasher = new();
        float previous = Vector3.Dot(solver.ReadSnapshot().LinearVelocityMps, n);
        peak = 0;
        for (int i = 0; i < Steps; i++)
        {
            PublishedStep step = session.Advance();
            VehicleFrame frame = step.Vehicle;
            hasher.Frame(in frame); hasher.Telemetry(solver);
            float vn = Vector3.Dot(frame.State.LinearVelocityMps, n);
            peak = MathF.Max(peak, (vn - previous) * Hz);
            previous = vn;
        }
        return hasher.Finish();
    }
}
