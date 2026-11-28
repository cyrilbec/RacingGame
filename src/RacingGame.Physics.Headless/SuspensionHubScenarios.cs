using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Suspension hub data (plan 08, prompt 07): the pose published in the snapshot is a read-only copy of what the solver computes.
/// With <c>kinematics</c> the published axis, rack and lever-free quantities equal the table sample bit for bit; without the
/// block the wheel slides on the vertical axis and the compressions published are those of the snapshot. Reading the snapshot
/// every step must not change the simulation (hash of the final state), and it allocates nothing on the client side by design.
/// </summary>
internal static class SuspensionHubScenarios
{
    private const float Dt = 1f / 2000f;

    public static void Verify(VehicleSpecs legacy, VehicleSpecs guided)
    {
        VehicleSimulator reader = Run(legacy, true, out VehicleRenderSnapshot read), silent = Run(legacy, false, out VehicleRenderSnapshot quiet);
        Require(read.PositionMeters == quiet.PositionMeters && read.Orientation == quiet.Orientation && read.EngineRpm == quiet.EngineRpm,
            "lire le hub à chaque pas change la simulation (sans bloc kinematics)");
        _ = reader; _ = silent;
        Require(read.HasSuspensionHub, "l'instantané doit publier le hub");
        for (int wheel = 0; wheel < 4; wheel++)
        {
            Require(!read.SuspensionHub.Wheels[wheel].Guided, $"roue {wheel} : sans bloc, la roue doit coulisser sur l'axe vertical");
            float compression = wheel switch
            {
                0 => read.SuspensionCompressionFrontLeftMeters, 1 => read.SuspensionCompressionFrontRightMeters,
                2 => read.SuspensionCompressionRearLeftMeters, _ => read.SuspensionCompressionRearRightMeters
            };
            Require(read.SuspensionHub.Wheels[wheel].CompressionMeters == compression, $"roue {wheel} : compression publiée différente de celle du solveur");
        }

        Run(guided, true, out VehicleRenderSnapshot state);
        Run(guided, false, out VehicleRenderSnapshot stateQuiet);
        Require(state.PositionMeters == stateQuiet.PositionMeters && state.Orientation == stateQuiet.Orientation,
            "lire le hub à chaque pas change la simulation (avec bloc kinematics)");
        AxleKinematics front = AxleKinematics.Create(in guided, true)!, rear = AxleKinematics.Create(in guided, false)!;
        SuspensionHubSnapshot hub = state.SuspensionHub;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            ref readonly SuspensionHubWheel item = ref hub.Wheels[wheel];
            Require(item.Guided, $"roue {wheel} : avec bloc, la roue doit être guidée");
            AxleKinematics axle = wheel < 2 ? front : rear;
            float compression = item.CompressionMeters;
            axle.SampleWheel((wheel & 1) != 0, compression, out KinematicPose pose, out _, wheel < 2 ? hub.RackMeters : 0f);
            Vector3 axis = item.WheelAxis;
            Require(wheel < 2 || axis == pose.WheelAxis, $"roue {wheel} : axe de roue publié différent de la table au bit près");
            Require(wheel >= 2 || Vector3.Distance(axis, pose.WheelAxis) < 1e-6f, $"roue {wheel} : axe de roue publié différent de la table");
            Require(Vector3.Distance(item.UpperOuter - item.LowerOuter, pose.UpperBallJoint - pose.LowerBallJoint) < 1e-5f,
                $"roue {wheel} : distance des rotules publiée différente de la table");
            Require(Vector3.Distance(item.TieRodOuter - item.WheelCenter, pose.TieRodOuter - pose.WheelCenter) < 1e-5f,
                $"roue {wheel} : biellette publiée différente de la table");
            Require(item.Compression01 is >= 0f and <= 1f && float.IsFinite(item.SteeringRad), $"roue {wheel} : compression normalisée ou braquage hors bornes");
        }
        Console.WriteLine($"  hub publié : 4 roues, crémaillère {hub.RackMeters * 1000:F2} mm, compression AV {hub.Wheels[0].Compression01:F3}, AR {hub.Wheels[2].Compression01:F3}");
    }

    private static VehicleSimulator Run(VehicleSpecs specs, bool readHub, out VehicleRenderSnapshot last)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        DriverInputs inputs = new() { RequestedGear = 2, Throttle = .6f, SteeringWheelAngleRad = .3f };
        last = default;
        for (int i = 0; i < 3000; i++)
        {
            sim.Step(Dt, in inputs);
            if (readHub && i % 7 == 0) last = sim.ReadSnapshot();
        }
        last = sim.ReadSnapshot();
        return sim;
    }

    private static void Require(bool condition, string message) => SuspensionIntegrationScenarios.Require(condition, message);
}
