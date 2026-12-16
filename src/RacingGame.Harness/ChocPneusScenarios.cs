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

/// <summary>Réception du plan 114 (contrat-scenario-choc.md) : Porsche 992 lancée droit sur la pile de pneus réelle de Sebring, 2 000 Hz.</summary>
public static class ChocPneusScenarios
{
    private const string BarrierId = "sebring-tires-5418";
    private const float G = 9.80665f;
    private const float TenG = 98.07f;
    private const int Hz = 2000;

    private readonly record struct Measure(float VIn, float PeakMps2, float Rebound, float Energy, float DurationSeconds, float Compression);

    public static void Run(string stageDirectory, VehicleConfiguration configuration, VehicleSpecs specs)
    {
        Stream Open(string file) => File.OpenRead(Path.Combine(stageDirectory, file));
        StagePackage package = StagePackage.Read(Open);
        StageSetup soft = package.Load(Open), rigid = package.Load(Open, tracksidePhysics: false);
        TireBarrierDefinition barrier = soft.TireBarriers.Single(x => x.Id == BarrierId);
        List<string> failures = [];
        foreach (float v0 in new[] { 27.78f, 15f })
        {
            Measure m = Impact(configuration, specs, soft, barrier, v0, true);
            Console.WriteLine(Line("ChocPneus", v0, m));
            Range(failures, v0, "pic", m.PeakMps2 <= 490.3f, $"{m.PeakMps2 / G:F1} g > 50 g");
            Range(failures, v0, "rebond", m.Rebound <= .30f, $"e {m.Rebound:F3} > 0,30");
            Range(failures, v0, "énergie", m.Energy >= .50f, $"énergie {m.Energy:F3} < 0,50");
            if (v0 > 20f)
            {
                Range(failures, v0, "durée", m.DurationSeconds >= .050f, $"durée {m.DurationSeconds:F3} s < 0,050 s");
                Range(failures, v0, "compression", m.Compression <= barrier.StrokeMeters && m.Compression > .3f, $"compression {m.Compression:F3} m hors ]0,3 ; {barrier.StrokeMeters:F3}]");
            }
            else Range(failures, v0, "compression", m.Compression > .1f, $"compression {m.Compression:F3} m <= 0,1");
        }
        foreach (float v0 in new[] { 27.78f, 15f })
            Console.WriteLine(Line("ChocPneus rigide", v0, Impact(configuration, specs, rigid, barrier, v0, false)));
        if (failures.Count > 0) throw new InvalidOperationException("ChocPneus : " + string.Join(" ; ", failures));
    }

    private static void Range(List<string> failures, float v0, string name, bool ok, string why)
    { if (!ok) failures.Add(FormattableString.Invariant($"v0={v0} {name} ({why})")); }

    private static string Line(string prefix, float v0, Measure m) => FormattableString.Invariant(
        $"  {prefix} v0={v0:F2} pic={m.PeakMps2 / G:F1} e={m.Rebound:F3} energie={m.Energy:F3} duree={m.DurationSeconds:F3} compression={m.Compression:F3}");

    private static Measure Impact(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage, TireBarrierDefinition barrier, float v0, bool soft)
    {
        Vector3 n = barrier.Normal;
        float yaw = MathF.Atan2(-n.Y, -n.X);
        Quaternion heading = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw);
        // Altitude de la voiture au sol : décalage du point de départ réel, reporté au point de pose.
        VehicleSpawn real = stage.GetSpawn(in specs, out _);
        float Ground(Vector3 p) => stage.Terrain.TryQuery(p, out TrackSurfaceSample s) ? s.HeightMeters : 0f;
        float lift = real.PositionMeters.Z - Ground(real.PositionMeters);
        // Milieu de la face (FaceMeters est déjà au centre du segment), avant de la voiture à 0,5 m.
        Vector3 Pose(float back)
        {
            Vector3 p = barrier.FaceMeters + back * n;
            return new(p.X, p.Y, Ground(p) + lift);
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(Hz),
            DriverOverride: new AdversairesScenarios.ConstantDriver(default)));
        using PhysicsSession session = composed.Session;
        VehicleSimulator solver = (VehicleSimulator)composed.Solver;
        // Premier placement, puis recalage : l'avant de la voiture à 0,5 m de la face.
        session.Reset(new(Pose(4f), heading));
        float gap = float.PositiveInfinity;
        for (int i = 0; i < solver.CollisionSphereCount; i++)
        {
            solver.GetCollisionSphere(i, out Vector3 c, out float r, out _, out _);
            gap = MathF.Min(gap, Vector3.Dot(c - barrier.FaceMeters, n) - r);
        }
        session.Reset(new(Pose(4f - (gap - .5f)), heading));
        ChassisContactFields.LinearVelocity.SetValue(solver, v0 * -n);

        int barrierIndex = soft ? Array.FindIndex(stage.TireBarriers.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray(), x => x.Id == BarrierId) : -1;
        float dt = 1f / Hz;
        int steps = Hz; // 1,0 s
        float[] vn = new float[steps + 1];
        vn[0] = Vector3.Dot(solver.ReadSnapshot().LinearVelocityMps, n);
        float vIn = 0, vStop = 0, compression = 0, strokeLimit = barrier.StrokeMeters - 1e-4f;
        bool entered = false, stopped = false;
        for (int i = 1; i <= steps; i++)
        {
            session.Advance();
            vn[i] = Vector3.Dot(solver.ReadSnapshot().LinearVelocityMps, n);
            float c = soft ? session.TireBarrierCompressions[barrierIndex] : 0f;
            compression = MathF.Max(compression, c);
            if (soft && !entered && c > 0) { entered = true; vIn = -vn[i]; }
            if (soft && !stopped && c >= strokeLimit) { stopped = true; vStop = -vn[i]; }
        }
        if (!soft) vIn = v0;
        // a10 : moyenne glissante sur 20 pas de l'accélération vn'(t) (positive en décélération).
        float peak = 0; int over = 0;
        float window = 0;
        float[] a = new float[steps + 1];
        for (int i = 1; i <= steps; i++)
        {
            a[i] = (vn[i] - vn[i - 1]) / dt;
            window += a[i];
            if (i > 20) window -= a[i - 20];
            if (i < 20) continue;
            float a10 = window / 20f;
            peak = MathF.Max(peak, a10);
            if (a10 > TenG) over++;
        }
        float rebound = 0; bool back = false;
        for (int i = 1; i <= steps; i++)
        {
            if (!back && vn[i] >= 0) back = true;
            if (back) rebound = MathF.Max(rebound, vn[i]);
        }
        float energy = vIn > 0 ? 1f - (vStop / vIn) * (vStop / vIn) : 0f; // v_butée = 0 si la butée n'est jamais atteinte (contrat)
        return new(vIn, peak, vIn > 0 ? rebound / vIn : 0f, energy, over * dt, compression);
    }
}
