using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Joints de dalles appliqués au contact du pneu : charge, stabilité, absence de fichier, allocation.</summary>
internal static class SlabJointSolverScenarios
{
    private const int Frequency = 1000;
    private const float Dt = 1f / Frequency;
    private const float Speed = 150f / 3.6f;
    private const float Pitch = 6f, Step = .004f;

    private sealed class Run
    {
        public float[] Load = [];
        public float MaxYawDegrees, MeanSpeed;
    }

    private sealed class SlabTrack : ITrackQuery, ITrackSlabJoints
    {
        public SlabJointField? SlabJoints { get; set; }
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample
            {
                Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt
            };
            return true;
        }
    }

    private sealed class PlainTrack : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample
            {
                Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt
            };
            return true;
        }
    }

    /// <summary>Joints perpendiculaires à X tous les 6 m, marche positive dans le sens de roulage (+X), sur ±6 m autour de l'axe.</summary>
    private static SlabJointField Joints(float startX, float centerY, float step = Step)
    {
        List<SlabJointDefinition> joints = [];
        for (int j = 0; j < 60; j++)
        {
            float x = startX + j * Pitch;
            List<float[]> points = [];
            for (int i = 0; i <= 12; i++) points.Add([x, centerY + 6f - i]);
            joints.Add(new($"j{j:D4}", step, [.. points]));
        }
        return new(new(1, 2f, [.. joints]));
    }

    private static float _integral;

    private static DriverInputs Hold(float speed)
    {
        _integral = Math.Clamp(_integral + (Speed - speed) * .3f * Dt, 0f, 1f);
        DriverInputs input = BumpScenarios.Drive(speed, Speed);
        input.Throttle = Math.Clamp(.1f * (Speed - speed) + _integral, 0f, 1f);
        input.Brake = 0f;
        return input;
    }

    private static VehicleSimulator Cruise(VehicleSpecs specs, ITrackQuery track)
    {
        _integral = 0f;
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(track);
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity);
        for (int i = 0; i < Frequency; i++) sim.Step(Dt);
        for (int tick = 0; tick < 90 * Frequency; tick++)
        {
            float v = sim.ReadSnapshot().LinearVelocityMps.X;
            sim.SetDriverInputs(Hold(v));
            sim.Step(Dt);
            if (tick > 5 * Frequency && MathF.Abs(v - Speed) < .3f) break;
        }
        for (int tick = 0; tick < 8 * Frequency; tick++)
        {
            sim.SetDriverInputs(Hold(sim.ReadSnapshot().LinearVelocityMps.X));
            sim.Step(Dt);
        }
        return sim;
    }

    private static float Yaw(Quaternion q) => MathF.Atan2(2f * (q.W * q.Z + q.X * q.Y), 1f - 2f * (q.Y * q.Y + q.Z * q.Z));

    private static Run? _cache;

    private static Run Drive(VehicleSpecs specs)
    {
        if (_cache is not null) return _cache;
        SlabTrack track = new();
        VehicleSimulator sim = Cruise(specs, track);
        VehicleRenderSnapshot start = sim.ReadSnapshot();
        float x0 = start.PositionMeters.X, yaw0 = Yaw(start.Orientation);
        track.SlabJoints = Joints(x0 + 20f, start.PositionMeters.Y);
        sim.SetTrackQuery(track);
        int count = 3 * Frequency;
        Run run = new() { Load = new float[count] };
        int index = 0;
        for (int tick = 0; tick < 8 * Frequency && index < count; tick++)
        {
            sim.SetDriverInputs(Hold(sim.ReadSnapshot().LinearVelocityMps.X));
            sim.Step(Dt);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            if (s.PositionMeters.X < x0 + 30f) continue;
            run.Load[index] = sim.ReadTelemetry().FrontLeft.NormalLoadNewtons;
            float yaw = MathF.Abs(Yaw(s.Orientation) - yaw0) * 180f / MathF.PI;
            run.MaxYawDegrees = MathF.Max(run.MaxYawDegrees, yaw);
            run.MeanSpeed += s.LinearVelocityMps.X / count;
            index++;
        }
        Require(index == count, $"la fenêtre de mesure n'a pas pu être remplie ({index}/{count} pas).");
        return _cache = run;
    }

    private static float Line(float[] x, float hz)
    {
        double mean = 0;
        foreach (float v in x) mean += v;
        mean /= x.Length;
        double re = 0, im = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double a = 2 * Math.PI * hz * i * Dt;
            double d = x[i] - mean;
            re += d * Math.Cos(a); im -= d * Math.Sin(a);
        }
        return (float)(2 * Math.Sqrt(re * re + im * im) / x.Length);
    }

    public static void Charge(VehicleSpecs specs)
    {
        Run run = Drive(specs);
        float mean = run.Load.Average(), min = run.Load.Min();
        float bestHz = 4f, best = 0f;
        for (float hz = 4f; hz <= 10f; hz += .1f)
        {
            float a = Line(run.Load, hz);
            if (a > best) { best = a; bestHz = hz; }
        }
        float ratio = best / mean;
        Console.WriteLine($"  dalles 150 km/h : raie {bestHz:F2} Hz, amplitude {best:F0} N = {ratio * 100f:F1} % de la charge moyenne {mean:F0} N, charge min {min:F0} N, vitesse moyenne {run.MeanSpeed * 3.6f:F2} km/h");
        Require(MathF.Abs(bestHz - 6.9f) <= .3f, $"raie à {bestHz:F2} Hz (6,9 ± 0,3 attendu).");
        Require(ratio is >= .02f and <= .40f, $"amplitude {ratio * 100f:F1} % de la charge statique (2 à 40 % attendu).");
        Require(min > 0f, $"charge avant gauche nulle ({min:F1} N).");
    }

    public static void Stabilite(VehicleSpecs specs)
    {
        Run run = Drive(specs);
        Console.WriteLine($"  dalles, volant droit 3 s : écart de cap max {run.MaxYawDegrees:F2}°");
        Require(run.MaxYawDegrees < 3f, $"écart de cap {run.MaxYawDegrees:F2}° (< 3° attendu).");
    }

    public static void SansFichier(VehicleSpecs specs)
    {
        PlainTrack plain = new();
        SlabTrack empty = new();
        VehicleSimulator a = Setup(specs, plain), b = Setup(specs, empty);
        for (int tick = 0; tick < 3 * Frequency; tick++)
        {
            a.SetDriverInputs(BumpScenarios.Drive(a.ReadSnapshot().LinearVelocityMps.X, 30f));
            b.SetDriverInputs(BumpScenarios.Drive(b.ReadSnapshot().LinearVelocityMps.X, 30f));
            a.Step(Dt); b.Step(Dt);
        }
        byte[] sa = new byte[a.StateSizeBytes], sb = new byte[b.StateSizeBytes];
        a.SaveState(sa); b.SaveState(sb);
        Require(sa.AsSpan().SequenceEqual(sb), "état différent entre l'ancienne piste et un champ de joints absent.");
    }

    public static void Allocation(VehicleSpecs specs)
    {
        SlabTrack track = new();
        VehicleSimulator sim = Cruise(specs, track);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        track.SlabJoints = Joints(s.PositionMeters.X + 5f, s.PositionMeters.Y);
        sim.SetTrackQuery(track);
        for (int tick = 0; tick < 500; tick++) { sim.SetDriverInputs(Hold(sim.ReadSnapshot().LinearVelocityMps.X)); sim.Step(Dt); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int tick = 0; tick < 1000; tick++) { sim.SetDriverInputs(Hold(sim.ReadSnapshot().LinearVelocityMps.X)); sim.Step(Dt); }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"  dalles : {allocated} octets alloués sur 1000 pas");
        Require(allocated == 0, $"{allocated} octets alloués sur 1000 pas sur les joints (0 attendu).");
    }

    private static VehicleSimulator Setup(VehicleSpecs specs, ITrackQuery track)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(track);
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity);
        return sim;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
