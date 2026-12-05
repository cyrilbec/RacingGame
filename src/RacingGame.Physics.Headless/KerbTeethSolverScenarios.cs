using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Dents de vibreur appliquées au contact du pneu : fréquence, volant, stabilité, absence de fichier, allocation.</summary>
internal static class KerbTeethSolverScenarios
{
    private const int Frequency = 1000;
    private const float Dt = 1f / Frequency;
    private const float Speed = 80f / 3.6f;
    private const float Pitch = .30f, Height = .008f;

    private sealed class Run
    {
        public float[] Load = [];
        public float[] VerticalNm = [];
        public float MaxYawDegrees, MeanSpeed;
    }

    private sealed class TeethTrack : ITrackQuery, ITrackKerbTeeth
    {
        public KerbTeethField? KerbTeeth { get; set; }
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

    private static KerbTeethField Strip(float startX, float y)
    {
        List<float[]> points = [];
        for (int i = 0; i <= 120; i++) points.Add([startX + i, y]);
        return new([new KerbStripDefinition("test", 1.0f, Pitch, Height, 0f, [.. points])]);
    }

    private static VehicleSimulator Cruise(VehicleSpecs specs, ITrackQuery track)
    {
        _integral = 0f;
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(track);
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity);
        for (int i = 0; i < Frequency; i++) sim.Step(Dt);
        for (int tick = 0; tick < 40 * Frequency; tick++)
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

    private static float _integral;

    private static DriverInputs Hold(float speed)
    {
        _integral = Math.Clamp(_integral + (Speed - speed) * .3f * Dt, 0f, 1f);
        DriverInputs input = BumpScenarios.Drive(speed, Speed);
        input.Throttle = Math.Clamp(.1f * (Speed - speed) + _integral, 0f, 1f);
        input.Brake = 0f;
        return input;
    }

    private static float Yaw(Quaternion q) => MathF.Atan2(2f * (q.W * q.Z + q.X * q.Y), 1f - 2f * (q.Y * q.Y + q.Z * q.Z));

    private static readonly Dictionary<bool, Run> Cache = [];

    private static Run Drive(VehicleSpecs specs, bool teeth)
    {
        if (Cache.TryGetValue(teeth, out Run? cached)) return cached;
        TeethTrack track = new();
        VehicleSimulator sim = Cruise(specs, track);
        VehicleRenderSnapshot start = sim.ReadSnapshot();
        float x0 = start.PositionMeters.X, yaw0 = Yaw(start.Orientation);
        if (teeth)
        {
            track.KerbTeeth = Strip(x0 + 20f, start.PositionMeters.Y + 1.3f);
            sim.SetTrackQuery(track);
        }
        int count = 2 * Frequency;
        Run run = new() { Load = new float[count], VerticalNm = new float[count] };
        int index = 0;
        for (int tick = 0; tick < 6 * Frequency && index < count; tick++)
        {
            sim.SetDriverInputs(Hold(sim.ReadSnapshot().LinearVelocityMps.X));
            sim.Step(Dt);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            if (s.PositionMeters.X < x0 + 28f) continue;
            PhysicsTelemetry t = sim.ReadTelemetry();
            run.Load[index] = t.FrontLeft.NormalLoadNewtons;
            run.VerticalNm[index] = t.ForceFeedback?.VerticalNm ?? 0f;
            float yaw = MathF.Abs(Yaw(s.Orientation) - yaw0) * 180f / MathF.PI;
            run.MaxYawDegrees = MathF.Max(run.MaxYawDegrees, yaw);
            run.MeanSpeed += s.LinearVelocityMps.X / count;
            index++;
        }
        Require(index == count, $"la fenêtre de mesure n'a pas pu être remplie ({index}/{count} pas).");
        return Cache[teeth] = run;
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

    private static (float Hz, float Amplitude) Peak(float[] x, float from, float to)
    {
        float bestHz = from, best = 0;
        for (float hz = from; hz <= to; hz += .25f)
        {
            float a = Line(x, hz);
            if (a > best) { best = a; bestHz = hz; }
        }
        return (bestHz, best);
    }

    public static void Frequence(VehicleSpecs specs)
    {
        Run run = Drive(specs, true);
        float mean = run.Load.Average(), min = run.Load.Min();
        (float hz, float amplitude) = Peak(run.Load, 20f, 200f);
        float ratio = amplitude / mean;
        Console.WriteLine($"  dents 80 km/h : pic {hz:F2} Hz, amplitude {amplitude:F0} N = {ratio * 100f:F1} % de la charge moyenne {mean:F0} N, charge min {min:F0} N, vitesse moyenne {run.MeanSpeed * 3.6f:F2} km/h");
        Require(MathF.Abs(hz - 74.1f) <= 2f, $"pic à {hz:F2} Hz (74,1 ± 2 attendu).");
        Require(ratio is >= .10f and <= .65f, $"amplitude {ratio * 100f:F1} % de la charge statique (10 à 65 % attendu).");
        Require(min > 0f, $"charge avant gauche nulle ({min:F1} N).");
    }

    public static void Volant(VehicleSpecs specs)
    {
        Run with = Drive(specs, true), without = Drive(specs, false);
        float a = Peak(with.VerticalNm, 72f, 76f).Amplitude, b = Peak(without.VerticalNm, 72f, 76f).Amplitude;
        Console.WriteLine($"  dents 80 km/h : moment de pivot des forces normales, raie 74 Hz {a:F3} Nm avec dents, {b:F3} Nm sans");
        Require(a >= 5f * MathF.Max(b, 1e-4f), $"raie 74 Hz {a:F3} Nm, sans dents {b:F3} Nm (rapport 5 attendu).");
    }

    public static void Stabilite(VehicleSpecs specs)
    {
        Run run = Drive(specs, true);
        Console.WriteLine($"  dents, volant droit 2 s : écart de cap max {run.MaxYawDegrees:F2}°");
        Require(run.MaxYawDegrees < 3f, $"écart de cap {run.MaxYawDegrees:F2}° (< 3° attendu).");
    }

    public static void SansFichier(VehicleSpecs specs)
    {
        PlainTrack plain = new();
        TeethTrack empty = new();
        VehicleSimulator a = Setup(specs, plain), b = Setup(specs, empty);
        for (int tick = 0; tick < 3 * Frequency; tick++)
        {
            a.SetDriverInputs(BumpScenarios.Drive(a.ReadSnapshot().LinearVelocityMps.X, 30f));
            b.SetDriverInputs(BumpScenarios.Drive(b.ReadSnapshot().LinearVelocityMps.X, 30f));
            a.Step(Dt); b.Step(Dt);
        }
        byte[] sa = new byte[a.StateSizeBytes], sb = new byte[b.StateSizeBytes];
        a.SaveState(sa); b.SaveState(sb);
        Require(sa.AsSpan().SequenceEqual(sb), "état différent entre l'ancienne piste et un champ de dents nul.");
    }

    public static void Allocation(VehicleSpecs specs)
    {
        TeethTrack track = new();
        VehicleSimulator sim = Cruise(specs, track);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        track.KerbTeeth = Strip(s.PositionMeters.X + 5f, s.PositionMeters.Y + 1.3f);
        sim.SetTrackQuery(track);
        for (int tick = 0; tick < 500; tick++) { sim.SetDriverInputs(Hold(sim.ReadSnapshot().LinearVelocityMps.X)); sim.Step(Dt); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int tick = 0; tick < 1000; tick++) { sim.SetDriverInputs(Hold(sim.ReadSnapshot().LinearVelocityMps.X)); sim.Step(Dt); }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"  dents : {allocated} octets alloués sur 1000 pas");
        Require(allocated == 0, $"{allocated} octets alloués sur 1000 pas sur les dents (0 attendu).");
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
