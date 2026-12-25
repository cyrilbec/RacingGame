using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Invariant de repos (plan 127, contrat-invariants.md) : à l'arrêt, les quatre charges normales portent le poids.</summary>
public sealed class InvariantsReposTests
{
    private const int Hz = 400;
    private const double Gravity = 9.80665;
    private const double RelativeTolerance = 0.005;
    private const float SpeedLimitMps = 0.05f;

    [Fact(DisplayName = "repos : la somme des charges normales des quatre roues égale le poids (0,5 %), vitesse inférieure à 0,05 m/s")]
    public void Repos_somme_des_charges_egale_poids()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity, 3));
        float dt = 1f / Hz;
        DriverInputs idle = new() { RequestedGear = 3 };
        for (int i = 0; i < 2 * Hz; i++) solver.Step(dt, in idle); // la voiture lâchée se stabilise : écart 1,1 % à 1,5 s, 0,2 % à 2 s, nul à 4 s
        List<string> failures = [];
        for (int i = 0; i < 3 * Hz; i++)
        {
            solver.Step(dt, in idle);
            PhysicsTelemetry telemetry = solver.ReadTelemetry();
            double load = (double)telemetry.FrontLeft.NormalLoadNewtons + telemetry.FrontRight.NormalLoadNewtons
                + telemetry.RearLeft.NormalLoadNewtons + telemetry.RearRight.NormalLoadNewtons;
            double weight = telemetry.VehicleMassKg * Gravity;
            float speed = solver.ReadSnapshot().LinearVelocityMps.Length();
            if (Math.Abs(load - weight) > RelativeTolerance * weight)
                failures.Add($"pas {i} : charges {load:F1} N, poids {weight:F1} N");
            if (speed >= SpeedLimitMps)
                failures.Add($"pas {i} : vitesse {speed:F4} m/s");
            if (failures.Count > 5) break;
        }
        Assert.True(failures.Count == 0, string.Join(" ; ", failures));
    }
}
