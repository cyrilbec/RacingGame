using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Engine stall: a gear engaged with the clutch released, the brake held and no throttle.</summary>
internal static class EngineStallScenarios
{
    private const float Dt = 1f / 400f;

    public static void BrakedWithClutchReleased(VehicleSpecs specs)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        DriverInputs neutral = new() { RequestedGear = 0, Brake = 1f, ManualClutch = true, ManualGate = true };
        for (int i = 0; i < 400; i++) sim.Step(Dt, in neutral);
        DriverInputs engaged = neutral with { RequestedGear = 1 };
        float rpmAfterHalfSecond = float.NaN;
        PhysicsTelemetry telemetry = default;
        VehicleFrame frame = default;
        for (int i = 1; i <= 2 * 400; i++)
        {
            frame = sim.Step(Dt, in engaged);
            if (i == 200) rpmAfterHalfSecond = frame.State.EngineRpm;
        }
        telemetry = sim.ReadTelemetry();
        Require(frame.State.Gear == 1, $"le rapport 1 doit rester engagé (rapport {frame.State.Gear})");
        Require(!telemetry.Engine.Running && telemetry.Engine.CutCause.HasFlag(CombustionCutCause.EngineStopped),
            "le moteur doit caler : rapport 1, frein tenu, embrayage relâché, sans gaz");
        Require(rpmAfterHalfSecond < 25f && frame.State.EngineRpm < 25f,
            $"le régime d’un moteur calé voiture freinée doit tomber à 0 ({rpmAfterHalfSecond:F0} tr/min à 0,5 s, {frame.State.EngineRpm:F0} à 2 s)");
        Require(frame.State.LinearVelocityMps.Length() < .05f,
            $"la voiture freinée doit être arrêtée ({frame.State.LinearVelocityMps.Length():F3} m/s)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
