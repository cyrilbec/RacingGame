using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>
/// La requête de hauteur est une projection verticale : une voiture tombée du terrain retrouve « un sol » loin au-dessus d'elle dès qu'elle
/// repasse sous son emprise. La prendre pour un appui (pneus, caisse) donne des efforts énormes, puis une position non finie.
/// </summary>
public sealed class SousLeSolTests
{
    private sealed class Ground : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { HeightMeters = 0f, Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, SurfaceRoughness = 1f };
            return true;
        }
    }

    [Fact(DisplayName = "sous le sol : une voiture loin sous le terrain est en chute libre, sans appui ni choc")]
    public void CarFarBelowTheGround_FallsFreely()
    {
        VehicleSimulator car = new(new SimulationSetup(TestVehicles.Specs(TestVehicles.ReferenceId), new Ground()));
        car.Reset(new VehicleSpawn(new Vector3(0f, 0f, -50f), Quaternion.Identity, 0));
        const float dt = .001f;
        const int steps = 100;
        for (int i = 0; i < steps; i++) car.Step(dt, default);

        VehicleRenderSnapshot after = car.ReadSnapshot();
        Assert.InRange(after.LinearVelocityMps.Z, -9.81f * dt * steps * 1.05f, -9.81f * dt * steps * .9f);
        Assert.InRange(after.PositionMeters.Z, -51f, -50f);
        Assert.InRange(after.AngularVelocityRadPerSec.Length(), 0f, .5f);
    }
}
