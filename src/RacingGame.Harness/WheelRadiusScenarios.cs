using RacingGame.Physics;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>
/// Wheel radius per axle: <c>physics.frontWheelRadiusMeters</c> gives the front axle its own radius, the rear
/// radius (<c>wheelRadiusMeters</c>) staying the reference of the drive axle. Three reference cases:
/// the hub height at rest, the free-rolling angular speed of each axle (v / (R - tire deflection)), and the bit-identical default without the key.
/// </summary>
public static class WheelRadiusScenarios
{
    private const float Dt = 1f / 1000f;
    private const float FrontGapMeters = 0.03f;

    public static void Verify(string manifestPath)
    {
        VehicleSpecs reference = Load(manifestPath, null);
        float rearRadius = reference.WheelRadiusMeters, frontRadius = rearRadius - FrontGapMeters;
        VehicleSpecs smaller = Load(manifestPath, frontRadius);

        // Case 3: without the key the front radius is the rear one.
        Require(reference.FrontWheelRadiusMeters == reference.WheelRadiusMeters && reference.WheelRadius(true) == reference.WheelRadius(false),
            $"sans clé, le rayon avant doit valoir le rayon arrière ({reference.FrontWheelRadiusMeters} contre {reference.WheelRadiusMeters})");
        Require(smaller.WheelRadiusMeters == rearRadius && smaller.WheelRadius(false) == rearRadius && smaller.WheelRadius(true) == frontRadius,
            $"avec clé : rayon avant {smaller.WheelRadius(true)}, arrière {smaller.WheelRadius(false)} (attendu {frontRadius} et {rearRadius})");
        foreach (float invalid in new[] { 0.05f, 1.6f, -0.3f })
        {
            bool refused = false;
            try { Load(manifestPath, invalid); }
            catch (InvalidDataException) { refused = true; }
            Require(refused, $"frontWheelRadiusMeters = {invalid} doit être refusé (0,1 à 1,5)");
        }

        // Case 1: hub height at rest.
        float[] baseline = RestHubHeights(reference), gapped = RestHubHeights(smaller);
        float frontDrop = baseline[0] - gapped[0], frontDropRight = baseline[1] - gapped[1], rearShift = MathF.Max(MathF.Abs(baseline[2] - gapped[2]), MathF.Abs(baseline[3] - gapped[3]));
        Console.WriteLine($"  repos : centre de roue avant {baseline[0]:F4} -> {gapped[0]:F4} m (écart {frontDrop * 1000:F2} mm), arrière décalé de {rearShift * 1000:F2} mm");
        Require(MathF.Abs(frontDrop - FrontGapMeters) <= 0.002f && MathF.Abs(frontDropRight - FrontGapMeters) <= 0.002f,
            $"hauteur du centre de roue avant : écart {frontDrop * 1000:F2} / {frontDropRight * 1000:F2} mm (attendu 30 ± 2)");
        Require(rearShift <= 0.001f, $"hauteur du centre de roue arrière : décalée de {rearShift * 1000:F2} mm (attendu ± 1)");

        // Case 2: free rolling at 30 m/s.
        FreeRoll(smaller, out float speed, out float[] omega, out float[] deflection);
        Console.WriteLine($"  roue libre à {speed:F2} m/s : ω avant {omega[0]:F2}/{omega[1]:F2} (v/(R−δ/3) avec δ = {deflection[0] * 1000:F1} mm), ω arrière {omega[2]:F2}/{omega[3]:F2} (δ = {deflection[2] * 1000:F1} mm)");
        for (int wheel = 0; wheel < 4; wheel++)
        {
            // Tread speed uses the effective rolling radius: the wheel radius of its axle minus a third of the tire deflection (the loaded radius R - delta stays the force lever arm).
            float expected = speed / ((wheel < 2 ? frontRadius : rearRadius) - deflection[wheel] / 3f);
            Require(MathF.Abs(omega[wheel] / expected - 1f) <= 0.01f,
                $"roue libre : ω de la roue {wheel} = {omega[wheel]:F3} rad/s, attendu {expected:F3} (v = {speed:F2} m/s, δ = {deflection[wheel] * 1000:F1} mm, 1 %)");
        }
        Require(omega[0] / omega[2] > 1.05f, $"roue libre : ω avant/arrière = {omega[0] / omega[2]:F3}, le rayon avant plus petit doit tourner plus vite");
    }

    /// <summary>
    /// Boundary case: GT3 R with a front radius of 0.3175 m. <see cref="SessionInfo"/> carries the front radius
    /// (and the imported front radius, defaulting to the imported one), and the angular speed published in <see cref="FrameView"/> after
    /// 1 s of free rolling at 20 m/s is v / (R - tire deflection) per axle within 1 % (same loaded rolling radius as case 2).
    /// </summary>
    public static void VerifyFrontier(string manifestPath)
    {
        const float FrontRadius = 0.3175f;
        VehicleSpecs specs = Load(manifestPath, FrontRadius);
        float rearRadius = specs.WheelRadiusMeters;

        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-rayon-"));
        Directory.CreateDirectory(userData);
        try
        {
            using GameHost host = GameHost.Create(new HostOptions
            {
                Content = new FrontRadiusContent(new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot), FrontRadius),
                VehicleId = "2024_porsche_992_gt3_r",
                StageId = "sebring",
                WindowHandle = 0,
            });
            host.Compose();
            VehicleDynamicsInfo dynamics = host.Info.Vehicle.Dynamics;
            Require(dynamics.FrontWheelRadiusMeters == FrontRadius && dynamics.WheelRadiusMeters == rearRadius,
                $"SessionInfo : rayon avant {dynamics.FrontWheelRadiusMeters}, arrière {dynamics.WheelRadiusMeters} (attendu {FrontRadius} et {rearRadius})");
            VehicleVisualInfo visual = host.Info.Vehicle.Visual;
            Require(visual.ImportedFrontWheelRadiusMeters == visual.ImportedWheelRadiusMeters,
                $"SessionInfo : rayon importé avant {visual.ImportedFrontWheelRadiusMeters} sans clé, attendu {visual.ImportedWheelRadiusMeters}");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        VehicleSimulator sim = Create(specs);
        DriverInputs drive = new() { RequestedGear = 3, Throttle = 1f };
        for (int i = 0; i < 60_000 && Forward(sim.ReadSnapshot()) < 20f; i++) sim.Step(Dt, in drive);
        Require(Forward(sim.ReadSnapshot()) >= 20f, "frontière : 20 m/s non atteints");
        DriverInputs coast = new() { RequestedGear = 3, Clutch = 1f, ManualClutch = true };
        VehicleFrame frame = default;
        for (int i = 0; i < 1000; i++) frame = sim.Step(Dt, in coast);
        PhysicsTelemetry telemetry = sim.ReadTelemetry();
        float speed = Forward(sim.ReadSnapshot());
        float[] deflection = [telemetry.FrontLeft.TireDeflectionMeters, telemetry.FrontRight.TireDeflectionMeters,
            telemetry.RearLeft.TireDeflectionMeters, telemetry.RearRight.TireDeflectionMeters];

        CameraPose camera = new(Vector3.Zero, Quaternion.Identity, 60f);
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        FrameView view = default;
        FrameViewBuilder.Fill(in frame, default, 1, 1, 0, in camera, coordinates, ref view,
            new FrameInputs(WheelRadiusMeters: rearRadius, FrontWheelRadiusMeters: specs.FrontWheelRadiusMeters));
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float expected = speed / ((wheel < 2 ? FrontRadius : rearRadius) - deflection[wheel] / 3f);
            float published = view.Wheels[wheel].AngularSpeedRadPerSec;
            Require(MathF.Abs(published / expected - 1f) <= 0.01f,
                $"frontière : ω publié de la roue {wheel} = {published:F3} rad/s, attendu v/(R−δ/3) = {expected:F3} (v = {speed:F2} m/s, δ = {deflection[wheel] * 1000:F1} mm, 1 %)");
        }
        Console.WriteLine($"  frontière : à {speed:F2} m/s, ω publié avant {view.Wheels[0].AngularSpeedRadPerSec:F2}, arrière {view.Wheels[2].AngularSpeedRadPerSec:F2} rad/s ; SessionInfo avant {FrontRadius} m");

        // Fallback without measured speed: each axle uses its own radius.
        VehicleState rolling = new(Vector3.Zero, Quaternion.Identity, new Vector3(20f, 0f, 0f), default, 3000f, 3);
        VehicleFrame fallback = new(rolling, default);
        FrameView fallbackView = default;
        FrameViewBuilder.Fill(in fallback, default, 1, 1, 0, in camera, coordinates, ref fallbackView,
            new FrameInputs(WheelRadiusMeters: 0.4f, FrontWheelRadiusMeters: 0.2f));
        Require(MathF.Abs(fallbackView.Wheels[0].AngularSpeedRadPerSec - 100f) < 1e-3f && MathF.Abs(fallbackView.Wheels[3].AngularSpeedRadPerSec - 50f) < 1e-3f,
            $"repli : avant {fallbackView.Wheels[0].AngularSpeedRadPerSec}, arrière {fallbackView.Wheels[3].AngularSpeedRadPerSec} rad/s (attendu 100 et 50)");
    }

    /// <summary>Content of the Porsche manifest with <c>physics.frontWheelRadiusMeters</c> set; every other file passes through.</summary>
    private sealed class FrontRadiusContent(HostContent inner, float frontRadius) : HostContent
    {
        public override HostEngine Engine => inner.Engine;
        public override string UserDataDirectory => inner.UserDataDirectory;
        public override bool Exists(string path) => inner.Exists(path);
        public override IReadOnlyList<string> ListDirectories(string path) => inner.ListDirectories(path);
        public override bool TryGetDiskPath(string path, out string diskPath) => inner.TryGetDiskPath(path, out diskPath);

        public override byte[] ReadBytes(string path)
        {
            byte[] bytes = inner.ReadBytes(path);
            if (!path.Replace('\\', '/').EndsWith("2024_porsche_992_gt3_r/vehicle.json", StringComparison.Ordinal)) return bytes;
            JsonNode root = JsonNode.Parse(bytes)!;
            root["physics"]!["frontWheelRadiusMeters"] = frontRadius;
            return Encoding.UTF8.GetBytes(root.ToJsonString());
        }
    }

    private static VehicleSpecs Load(string manifestPath, float? frontRadius)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        if (frontRadius is { } radius) root["physics"]!["frontWheelRadiusMeters"] = radius;
        return VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString()))).Physics.ToVehicleSpecs();
    }

    private static VehicleSimulator Create(VehicleSpecs specs)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity, 3));
        return sim;
    }

    /// <summary>World height of the four hub centers after 2 s at rest (1 000 Hz).</summary>
    private static float[] RestHubHeights(VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(specs);
        DriverInputs idle = new() { RequestedGear = 3 };
        for (int i = 0; i < 2000; i++) sim.Step(Dt, in idle);
        VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
        Require(SprungChassis.TryCreate(in specs, out SprungChassis chassis), "châssis suspendu invalide");
        float[] heights = new float[4];
        for (int wheel = 0; wheel < 4; wheel++)
            heights[wheel] = (snapshot.PositionMeters + Vector3.Transform(chassis.CenterOffset + snapshot.SuspensionHub.Wheels[wheel].WheelCenter, snapshot.Orientation)).Z;
        return heights;
    }

    /// <summary>Accelerates to 30 m/s, then rolls freely (throttle and brake off, clutch open) for 1 s.</summary>
    private static void FreeRoll(VehicleSpecs specs, out float speed, out float[] omega, out float[] deflection)
    {
        VehicleSimulator sim = Create(specs);
        DriverInputs drive = new() { RequestedGear = 3, Throttle = 1f };
        for (int i = 0; i < 60_000 && Forward(sim.ReadSnapshot()) < 30f; i++) sim.Step(Dt, in drive);
        Require(Forward(sim.ReadSnapshot()) >= 30f, "roue libre : 30 m/s non atteints");
        DriverInputs coast = new() { RequestedGear = 3, Clutch = 1f, ManualClutch = true };
        for (int i = 0; i < 1000; i++) sim.Step(Dt, in coast);
        VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
        speed = Forward(snapshot);
        PhysicsTelemetry telemetry = sim.ReadTelemetry();
        deflection = [telemetry.FrontLeft.TireDeflectionMeters, telemetry.FrontRight.TireDeflectionMeters,
            telemetry.RearLeft.TireDeflectionMeters, telemetry.RearRight.TireDeflectionMeters];
        omega = [snapshot.WheelAngularSpeedFrontLeftRadPerSec, snapshot.WheelAngularSpeedFrontRightRadPerSec,
            snapshot.WheelAngularSpeedRearLeftRadPerSec, snapshot.WheelAngularSpeedRearRightRadPerSec];
        Require(speed > 20f && MathF.Abs(snapshot.LinearVelocityMps.Y) < 1f, $"roue libre : vitesse {speed:F2} m/s, latérale {snapshot.LinearVelocityMps.Y:F2} m/s");
    }

    private static float Forward(in VehicleRenderSnapshot snapshot) => Vector3.Dot(snapshot.LinearVelocityMps, Vector3.Transform(Vector3.UnitX, snapshot.Orientation));

    private static void Require(bool condition, string message) => SuspensionIntegrationScenarios.Require(condition, message);
}
