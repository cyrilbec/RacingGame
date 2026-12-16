using RacingGame.Physics;
using RacingGame.Harness;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>Plan 114, prompt 08 : l'élagage des barrières (sphères englobantes, voisines coplanaires) ne change rien au bit. Impact frontal à 27,78 m/s posé comme dans ChocPneus.</summary>
public static class TireBarrierCullingScenarios
{
    private const int Hz = 2000;

    public static void Fingerprint(string stagesDirectory, VehicleConfiguration configuration, VehicleSpecs specs)
    {
        foreach ((string stageId, string? barrierId) in new (string, string?)[] { ("daytona", null), ("sebring", "sebring-tires-5418") })
        {
            string directory = Path.Combine(stagesDirectory, stageId);
            Stream Open(string file) => File.OpenRead(Path.Combine(directory, file));
            StageSetup stage = StagePackage.Read(Open).Load(Open);
            TireBarrierDefinition barrier = barrierId is null
                ? stage.TireBarriers.OrderBy(x => x.Id, StringComparer.Ordinal).First()
                : stage.TireBarriers.Single(x => x.Id == barrierId);
            // Pose au sol comme dans ChocPneus ; si elle ne touche pas (Daytona : dévers, barrière plus haute que le sol), pose au niveau de la face.
            bool raised = false;
            (string with, float withPeak, byte[] withState) = Run(configuration, specs, stage, barrier, true, raised);
            if (!(withPeak > .1f)) { raised = true; (with, withPeak, withState) = Run(configuration, specs, stage, barrier, true, raised); }
            (string without, float withoutPeak, byte[] withoutState) = Run(configuration, specs, stage, barrier, false, raised);
            Console.WriteLine(FormattableString.Invariant($"  TireBarrierCullingFingerprint {stageId} {barrier.Id} : compression max {withPeak:F3} m, empreinte {with[..16]}"));
            if (!(withPeak > .1f)) throw new InvalidOperationException($"TireBarrierCullingFingerprint {stageId} : aucun contact, scénario non discriminant (compression {withPeak:F3} m)");
            if (with != without || withPeak != withoutPeak || !withState.AsSpan().SequenceEqual(withoutState))
                throw new InvalidOperationException($"TireBarrierCullingFingerprint {stageId} : empreinte avec élagage {with} différente de {without}");
        }
    }

    private static (string Hash, float Peak, byte[] State) Run(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage, TireBarrierDefinition barrier, bool culling, bool raised)
    {
        Vector3 n = barrier.Normal;
        Quaternion heading = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(-n.Y, -n.X));
        VehicleSpawn real = stage.GetSpawn(in specs, out _);
        float Ground(Vector3 p) => stage.Terrain.TryQuery(p, out TrackSurfaceSample s) ? s.HeightMeters : 0f;
        float lift = real.PositionMeters.Z - Ground(real.PositionMeters);
        Vector3 Pose(float back)
        {
            Vector3 p = barrier.FaceMeters + back * n;
            float z = Ground(p) + lift;
            return new(p.X, p.Y, raised ? MathF.Max(z, barrier.FaceMeters.Z) : z);
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(Hz),
            DriverOverride: new AdversairesScenarios.ConstantDriver(default)));
        using PhysicsSession session = composed.Session;
        session.UseBarrierCulling = culling;
        VehicleSimulator solver = (VehicleSimulator)composed.Solver;
        session.Reset(new(Pose(4f), heading));
        float gap = float.PositiveInfinity;
        for (int i = 0; i < solver.CollisionSphereCount; i++)
        {
            solver.GetCollisionSphere(i, out Vector3 c, out float r, out _, out _);
            gap = MathF.Min(gap, Vector3.Dot(c - barrier.FaceMeters, n) - r);
        }
        session.Reset(new(Pose(4f - (gap - .5f)), heading));
        ChassisContactFields.LinearVelocity.SetValue(solver, 27.78f * -n);

        using SolverFingerprintScenarios.BitHasher hasher = new();
        float peak = 0;
        for (int i = 0; i < Hz; i++)
        {
            PublishedStep step = session.Advance();
            VehicleFrame frame = step.Vehicle;
            hasher.Frame(in frame);
            hasher.Telemetry(solver);
            foreach (float c in session.TireBarrierCompressions) peak = MathF.Max(peak, c);
        }
        byte[] state = new byte[session.StateSizeBytes];
        session.SaveState(state);
        return (hasher.Finish(), peak, state);
    }
}
