using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Wheel radius per axle (plan 26, prompt 02): <c>physics.frontWheelRadiusMeters</c> gives the front axle its own radius, the rear
/// radius (<c>wheelRadiusMeters</c>) staying the reference of the drive axle. Three reference cases of <c>contrat-rayon.md</c>:
/// the hub height at rest, the free-rolling angular speed of each axle (v / (R - tire deflection)), and the bit-identical default without the key.
/// </summary>
internal static class WheelRadiusScenarios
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
        Console.WriteLine($"  roue libre à {speed:F2} m/s : ω avant {omega[0]:F2}/{omega[1]:F2} (v/(R−δ) avec δ = {deflection[0] * 1000:F1} mm), ω arrière {omega[2]:F2}/{omega[3]:F2} (δ = {deflection[2] * 1000:F1} mm)");
        for (int wheel = 0; wheel < 4; wheel++)
        {
            // Rolling radius = the wheel radius of its axle minus the tire deflection (loaded rolling radius of the solver).
            float expected = speed / ((wheel < 2 ? frontRadius : rearRadius) - deflection[wheel]);
            Require(MathF.Abs(omega[wheel] / expected - 1f) <= 0.01f,
                $"roue libre : ω de la roue {wheel} = {omega[wheel]:F3} rad/s, attendu {expected:F3} (v = {speed:F2} m/s, δ = {deflection[wheel] * 1000:F1} mm, 1 %)");
        }
        Require(omega[0] / omega[2] > 1.05f, $"roue libre : ω avant/arrière = {omega[0] / omega[2]:F3}, le rayon avant plus petit doit tourner plus vite");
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
