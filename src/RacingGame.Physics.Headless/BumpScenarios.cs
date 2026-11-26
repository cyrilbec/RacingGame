using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

/// <summary>Vertical response of the chassis when the car crosses a raised strip (kerb or bump) at speed.</summary>
internal static class BumpScenarios
{
    private const int Frequency = 400;
    private const float Dt = 1f / Frequency;

    internal readonly record struct BumpResult(float PeakUpwardSpeed, float PeakAirborneHeight, float PeakWheelLoadRatio, float AirborneSeconds, float PeakChassisAcceleration);

    /// <summary>Crosses a 30 mm strip at 150 km/h and reports how much the chassis is thrown up.</summary>
    public static void KerbStrike(string name, VehicleSpecs specs, float maximumUpwardSpeed, float maximumAirborneSeconds)
    {
        BumpResult result = Cross(specs, 150f / 3.6f, .030f, .25f, bothSides: false);
        Console.WriteLine($"  {name}: vitesse verticale max {result.PeakUpwardSpeed:F2} m/s, accélération caisse {result.PeakChassisAcceleration / 9.80665f:F1} g, " +
            $"charge roue max {result.PeakWheelLoadRatio:F1}× statique, roues décollées {result.AirborneSeconds * 1000f:F0} ms, hauteur gagnée {result.PeakAirborneHeight * 1000f:F0} mm");
        if (result.PeakUpwardSpeed > maximumUpwardSpeed)
            throw new InvalidOperationException($"le vibreur de 30 mm projette la caisse à {result.PeakUpwardSpeed:F2} m/s (maximum {maximumUpwardSpeed:F2})");
        if (result.AirborneSeconds > maximumAirborneSeconds)
            throw new InvalidOperationException($"les roues décollent {result.AirborneSeconds * 1000f:F0} ms après le vibreur (maximum {maximumAirborneSeconds * 1000f:F0})");
    }

    /// <summary>Prints the response for a set of strip heights and speeds without asserting; used for tuning.</summary>
    public static void Sweep(string name, VehicleSpecs specs)
    {
        foreach (float kmh in new[] { 80f, 150f, 220f })
            foreach (float height in new[] { .015f, .030f, .050f })
            {
                BumpResult r = Cross(specs, kmh / 3.6f, height, .25f, bothSides: false);
                Console.WriteLine($"  {name} {kmh:F0} km/h, bosse {height * 1000f:F0} mm : vz {r.PeakUpwardSpeed:F2} m/s, {r.PeakChassisAcceleration / 9.80665f:F1} g, " +
                    $"charge {r.PeakWheelLoadRatio:F1}×, décollage {r.AirborneSeconds * 1000f:F0} ms");
            }
    }

    private static BumpResult Cross(VehicleSpecs specs, float speed, float height, float length, bool bothSides)
    {
        BumpTrack track = new() { Height = height, Length = length, BothSides = bothSides, Start = float.PositiveInfinity };
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(track);
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity);
        for (int i = 0; i < Frequency; i++) sim.Step(Dt);

        // Hold the target speed with a proportional throttle and an upshift schedule, then settle for 2 s.
        for (int tick = 0; tick < 40 * Frequency; tick++)
        {
            float v = sim.ReadSnapshot().LinearVelocityMps.X;
            sim.SetDriverInputs(Drive(v, speed));
            sim.Step(Dt);
            if (tick > 5 * Frequency && MathF.Abs(sim.ReadSnapshot().LinearVelocityMps.X - speed) < .3f) break;
        }
        for (int tick = 0; tick < 2 * Frequency; tick++)
        {
            sim.SetDriverInputs(Drive(sim.ReadSnapshot().LinearVelocityMps.X, speed));
            sim.Step(Dt);
        }

        float restHeight = sim.ReadSnapshot().PositionMeters.Z;
        track.Start = sim.ReadSnapshot().PositionMeters.X + 12f;
        float staticLoad = specs.MassKg * 9.80665f;
        float peakUp = 0f, peakHeight = 0f, peakLoad = 0f, peakAcceleration = 0f, airborne = 0f;
        float previousVz = sim.ReadSnapshot().LinearVelocityMps.Z;
        int ticks = (int)((24f / speed + 1.5f) * Frequency);
        for (int tick = 0; tick < ticks; tick++)
        {
            sim.SetDriverInputs(Drive(sim.ReadSnapshot().LinearVelocityMps.X, speed));
            sim.Step(Dt);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            PhysicsTelemetry t = sim.ReadTelemetry();
            if (s.PositionMeters.X < track.Start - 1f) { previousVz = s.LinearVelocityMps.Z; continue; }
            peakUp = MathF.Max(peakUp, s.LinearVelocityMps.Z);
            peakHeight = MathF.Max(peakHeight, s.PositionMeters.Z - restHeight);
            peakAcceleration = MathF.Max(peakAcceleration, MathF.Abs(s.LinearVelocityMps.Z - previousVz) / Dt);
            previousVz = s.LinearVelocityMps.Z;
            float load = MathF.Max(MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons),
                MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons));
            peakLoad = MathF.Max(peakLoad, load / (staticLoad * .25f));
            if (t.FrontLeft.NormalLoadNewtons <= 0f && t.FrontRight.NormalLoadNewtons <= 0f &&
                t.RearLeft.NormalLoadNewtons <= 0f && t.RearRight.NormalLoadNewtons <= 0f)
                airborne += Dt;
        }
        return new BumpResult(peakUp, peakHeight, peakLoad, airborne, peakAcceleration);
    }

    internal static DriverInputs Drive(float speed, float target) => new()
    {
        RequestedGear = speed < 14f ? 2 : speed < 24f ? 3 : speed < 33f ? 4 : speed < 44f ? 5 : 6,
        Throttle = Math.Clamp(.3f + .25f * (target - speed), 0f, 1f),
        Brake = Math.Clamp((speed - target - 1f) * .2f, 0f, .4f)
    };

    internal sealed class BumpTrack : ITrackQuery
    {
        public float Start, Height, Length;
        public bool BothSides;

        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            bool raised = point.X >= Start && point.X <= Start + Length && (BothSides || point.Y > 0f);
            sample = new TrackSurfaceSample
            {
                HeightMeters = raised ? Height : 0f, Normal = Vector3.UnitZ, GripScale = 1f,
                Surface = SurfaceType.TarmacDry, MaterialId = raised ? SurfaceMaterialId.Curb : SurfaceMaterialId.Asphalt
            };
            return true;
        }
    }
}
