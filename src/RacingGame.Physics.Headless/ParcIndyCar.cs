using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Mesure de l'embrayage de l'IndyCar (mode physicsModel).</summary>
internal static class ParcIndyCar
{
    internal const string Id = "indycar_2026_road";
    private const float Deg = 57.29578f;

    internal static void Register(Action<string, Action> run, Action<string, Action> runTuned, string packagesDirectory)
    {
        run("parc : IndyCar embrayage : recolle pédale relâchée après un patinage à pleine charge", () => Embrayage(packagesDirectory));
    }

    private static string Manifest(string packagesDirectory) => Path.Combine(packagesDirectory, Id, "vehicle.json");

    private static VehicleConfiguration Configuration(string path) => VehicleConfigLoader.LoadPackage(path).Physics;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("parc : IndyCar : " + message);
    }

    private static VehicleSimulator Create(VehicleSpecs specs) =>
        SolverFingerprintScenarios.Create(specs, SolverFingerprintScenarios.Maneuvers[0]).Solver;

    // ---- embrayage -------------------------------------------------------------------------------------------------------

    /// <summary>Patinage forcé à pleine charge, pédale à mi-course, puis pédale relâchée : l'embrayage doit recoller.</summary>
    private static void Embrayage(string packagesDirectory)
    {
        VehicleSimulator sim = Create(Configuration(Manifest(packagesDirectory)).ToVehicleSpecs());
        float dt = 1f / 1000f;
        DriverInputs idle = new() { RequestedGear = 1, ManualClutch = true, ManualGate = true, Clutch = 1f };
        for (int i = 0; i < 1500; i++) sim.Step(dt, idle);
        for (int i = 0; i < 2000; i++) sim.Step(dt, idle with { Throttle = 1f });
        DriverInputs slipping = idle with { Throttle = 1f, Clutch = .35f };
        for (int i = 0; i < 3000; i++) sim.Step(dt, slipping);
        DriverInputs released = slipping with { Clutch = 0f };
        for (int gear = 2; gear <= 6; gear++)
            for (int i = 0; i < 700; i++) sim.Step(dt, released with { RequestedGear = gear });
        VehicleFrame frame = default;
        for (int i = 0; i < 2000; i++) frame = sim.Step(dt, released with { RequestedGear = 6 });
        DrivetrainTelemetry drivetrain = sim.ReadTelemetry().Drivetrain;
        string etat = $"rapport {frame.State.Gear}, {frame.State.LinearVelocityMps.Length() * 3.6f:F0} km/h, {frame.State.EngineRpm:F0} tr/min, " +
            $"{drivetrain.ClutchState}, glissement {drivetrain.ClutchSlipRpm:F0} tr/min, {drivetrain.ClutchTemperatureC:F0} °C";
        Console.WriteLine("  " + etat);
        Require(frame.State.Gear == 6, "le 6e rapport doit être engagé : " + etat);
        Require(drivetrain.ClutchState == ClutchState.Locked, "embrayage relâché à pleine charge : " + etat);
    }
}
