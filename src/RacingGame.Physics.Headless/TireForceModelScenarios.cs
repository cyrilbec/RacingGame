using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Départ de référence du solveur (même scénario pour deux profils).</summary>
internal static class TireForceModelScenarios
{
    internal static (Vector3 Position, Vector3 Velocity, Vector4 Wheels, float Rpm) Launch(
        VehicleSpecs specs, SurfaceType surface)
    {
        IVehicleSimulation solver = new VehicleSimulator(
            new SimulationSetup(specs, new FlatTrack(surface)));
        VehicleSpawn spawn = new(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        VehicleFrame frame = solver.Reset(in spawn);
        for (int step = 1; step <= 1200; step++)
        {
            DriverInputs command = new()
            {
                RequestedGear = step < 800 ? 1 : 2,
                Throttle = step < 1000 ? 1f : 0f,
                Brake = step >= 1000 ? .5f : 0f,
                SteeringWheelAngleRad = step > 500 ? .3f : 0f
            };
            frame = solver.Step(Session.PhysicsSession.ReferenceStepDeltaSeconds, in command);
        }
        return (frame.State.PositionMeters, frame.State.LinearVelocityMps,
            frame.Presentation.WheelSpeedsRadPerSec ?? Vector4.Zero, frame.State.EngineRpm);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
