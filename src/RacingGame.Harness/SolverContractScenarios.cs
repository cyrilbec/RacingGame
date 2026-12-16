using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

public static class SolverContractScenarios
{
    public static void WheelAvailability(in VehicleSpecs specs, ITrackQuery track)
    {
        IVehicleSimulation solver = new VehicleSimulator(new SimulationSetup(specs, track));
        VehicleSpawn spawn = new(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        VehicleFrame frame = solver.Reset(in spawn);
        Require(frame.Presentation.WheelSpeedsRadPerSec == Vector4.Zero,
            "des roues arrêtées doivent publier une mesure disponible");

        for (int step = 1; step <= 600; step++)
        {
            DriverInputs command = new()
            {
                RequestedGear = 1,
                Throttle = step < 400 ? 0.75f : 0f,
                Brake = step >= 400 ? 0.4f : 0f,
                SteeringWheelAngleRad = step > 200 ? 0.25f : 0f
            };
            frame = solver.Step(Session.PhysicsSession.ReferenceStepDeltaSeconds, in command);
        }
        Require(frame.Presentation.WheelSpeedsRadPerSec is not null, "les vitesses de roue ont disparu en roulant");
        Require(frame.ForceFeedback is not null, "le couple de direction doit être publié par le solveur natif");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
