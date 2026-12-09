using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Yaw and rear-axle response of a car crossing the first straight kerb (<see cref="KerbSite"/>), compared with the same run on flat asphalt.</summary>
internal static class KerbScenarios
{
    private const float Dt = 1f / 400f;
    private static readonly FieldInfo Velocity = typeof(VehicleSimulator).GetField("_velocity", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private readonly record struct Response(float PeakYawRate, float YawAtEnd, float PeakRearSlipDeg, float MinRearLoadRatio,
        float RearUnloadedMs, float PeakRearGrip, float RearCurbMs);

    public static void KerbCrossing(VehicleSpecs specs, ImportedTrack terrain, RoadAlignment centerline, float steerRad)
    {
        Console.WriteLine($"  braquage volant {steerRad * 57.2958f:F1}° (angle volant)");
        foreach (float kmh in new[] { 80f, 120f, 160f })
        {
            Response kerb = Run(specs, terrain, centerline, kmh / 3.6f, steerRad, flat: false);
            Response flat = Run(specs, terrain, centerline, kmh / 3.6f, steerRad, flat: true);
            Console.WriteLine($"  {kmh:F0} km/h : vibreur lacet max {kerb.PeakYawRate:F2} (plat {flat.PeakYawRate:F2}) rad/s, lacet final {kerb.YawAtEnd * 57.2958f:F1}° (plat {flat.YawAtEnd * 57.2958f:F1}°), " +
                $"dérive AR max {kerb.PeakRearSlipDeg:F1}° (plat {flat.PeakRearSlipDeg:F1}°), charge AR mini {kerb.MinRearLoadRatio:F2}× (plat {flat.MinRearLoadRatio:F2}×), " +
                $"AR sans appui {kerb.RearUnloadedMs:F0} ms, saturation AR max {kerb.PeakRearGrip:F2} (plat {flat.PeakRearGrip:F2}), AR sur vibreur {kerb.RearCurbMs:F0} ms");
        }
    }

    private static Response Run(VehicleSpecs specs, ImportedTrack terrain, RoadAlignment centerline, float speed, float steerRad, bool flat)
    {
        (Vector3 start, Vector3 heading) = KerbSite.Find(terrain, centerline);
        Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(heading.Y, heading.X));
        terrain.TryQuery(in start, out TrackSurfaceSample road);
        VehicleSimulator sim;
        float baseHeight = flat ? 0f : road.HeightMeters;
        if (flat)
        {
            sim = new VehicleSimulator();
            sim.SetVehicleSpecs(in specs);
            sim.SetTrackQuery(new FlatTrack(SurfaceType.TarmacDry));
        }
        else sim = new VehicleSimulator(new SimulationSetup(specs, terrain, terrain));
        sim.Reset(new VehicleSpawn(start with { Z = baseHeight + specs.CenterOfMassHeightMeters }, orientation, 0));
        for (int i = 0; i < 120; i++) sim.Step(Dt, new DriverInputs { Brake = 1 });
        Velocity.SetValue(sim, heading * speed);

        float peakYaw = 0f, peakSlip = 0f, minLoad = float.MaxValue, peakGrip = 0f, unloaded = 0f, onCurb = 0f;
        float nominalRear = specs.MassKg * 9.80665f * .25f;
        float yaw0 = 0f, yawEnd = 0f;
        int gear = speed < 28f ? 4 : speed < 38f ? 5 : 6;
        int ticks = (int)(30f / speed * 400f); // 30 m of travel
        for (int tick = 0; tick < ticks; tick++)
        {
            VehicleState state = sim.Step(Dt, new DriverInputs { RequestedGear = gear, Throttle = .25f, SteeringWheelAngleRad = steerRad }).State;
            Vector3 forward = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(forward.Y, forward.X);
            if (tick == 0) yaw0 = yaw;
            yawEnd = MathF.IEEERemainder(yaw - yaw0, MathF.Tau);
            // Skip the first 10 ms while the freshly injected speed settles.
            if (tick < 4) continue;
            peakYaw = MathF.Max(peakYaw, MathF.Abs(state.AngularVelocityRadPerSec.Z));
            PhysicsTelemetry t = sim.ReadTelemetry();
            peakSlip = MathF.Max(peakSlip, MathF.Max(MathF.Abs(t.RearLeft.SlipAngleRadians), MathF.Abs(t.RearRight.SlipAngleRadians)) * 57.2958f);
            float load = MathF.Min(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons) / nominalRear;
            minLoad = MathF.Min(minLoad, load);
            if (load <= .02f) unloaded += Dt * 1000f;
            peakGrip = MathF.Max(peakGrip, MathF.Max(t.RearLeft.GripUtilization, t.RearRight.GripUtilization));
            if (!flat && (OnCurb(terrain, t.RearLeft) || OnCurb(terrain, t.RearRight))) onCurb += Dt * 1000f;
        }
        return new Response(peakYaw, yawEnd, peakSlip, minLoad, unloaded, peakGrip, onCurb);
    }

    private static bool OnCurb(ImportedTrack terrain, WheelTelemetry wheel) => wheel.HasContact &&
        terrain.TryQuery(wheel.ContactPositionMeters, out TrackSurfaceSample s) && s.MaterialId == SurfaceMaterialId.Curb;
}
