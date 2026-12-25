using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contacts publiés à chaque pas pour le son : lus sans jamais changer la conduite.</summary>
public sealed class ContactSampleTests
{
    private static readonly VehicleSpecs Specs = TestVehicles.Specs(TestVehicles.ReferenceId);
    private static readonly DriverInputs Inputs = new() { RequestedGear = 1, Throttle = 1 };

    /// <summary>Voiture lancée à 15 m/s vers un mur placé à 4 m de son origine.</summary>
    private static VehicleSimulator Launched()
    {
        VehicleSimulator car = new(new SimulationSetup(Specs, new Flat(), new Wall(4f), Damage: DamageMode.Full));
        car.Reset(new VehicleSpawn(new Vector3(0, 0, Specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity, 1));
        ChassisContactFields.Launch(car, Specs, new Vector3(15, 0, 0), Vector3.UnitX);
        return car;
    }

    [Fact(DisplayName = "contacts publiés : les lire ou non donne la même voiture, au bit près")]
    public void ReadingChangesNothing()
    {
        VehicleSimulator read = Launched(), ignored = Launched();
        for (int i = 0; i < 600; i++)
        {
            read.Advance(.001f, Inputs);
            read.TakeContacts(out _);
            ignored.Advance(.001f, Inputs);
        }
        VehicleRenderSnapshot a = read.ReadSnapshot(), b = ignored.ReadSnapshot();
        Assert.Equal(b.PositionMeters, a.PositionMeters);
        Assert.Equal(b.LinearVelocityMps, a.LinearVelocityMps);
        Assert.Equal(b.Orientation, a.Orientation);
        Assert.Equal(b.EngineRpm, a.EngineRpm);
    }

    [Fact(DisplayName = "contacts publiés : roues chargées en roulant, puis choc contre le mur dont l'impulsion arrête la voiture")]
    public void WheelsThenWall()
    {
        VehicleSimulator car = Launched();
        float impulse = 0, closing = 0, load = 0;
        for (int i = 0; i < 600; i++)
        {
            float before = car.ReadSnapshot().LinearVelocityMps.X;
            car.Advance(.001f, Inputs);
            car.TakeContacts(out ContactSample s);
            if (i == 60) load = s.Wheels[0].LoadNewtons + s.Wheels[1].LoadNewtons + s.Wheels[2].LoadNewtons + s.Wheels[3].LoadNewtons;
            for (int k = 0; k < s.BodyCount; k++)
            {
                if (s.Bodies[k].Kind != BodyContactKind.Obstacle) continue;
                if (closing == 0) Assert.InRange(s.Bodies[k].ClosingMps, .8f * before, 1.2f * before);
                closing = MathF.Max(closing, s.Bodies[k].ClosingMps);
                impulse += s.Bodies[k].NormalImpulseNs;
            }
        }
        Assert.InRange(load, .5f * Specs.MassKg * 9.81f, 2f * Specs.MassKg * 9.81f);
        Assert.True(closing > 10f, $"approche {closing:0.0} m/s");
        // Au moins l'élan de la voiture : le moteur continue ensuite de pousser contre le mur.
        Assert.InRange(impulse, .8f * Specs.MassKg * 15f, 2f * Specs.MassKg * 15f);
        car.Reset(new VehicleSpawn(new Vector3(0, 0, Specs.CenterOfMassHeightMeters), Quaternion.Identity, 0));
        car.TakeContacts(out ContactSample cleared);
        Assert.Equal(0, cleared.BodyCount);
    }

    private sealed class Flat : ITrackQuery
    {
        public bool TryQuery(in Vector3 position, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry };
            return true;
        }
    }

    private sealed class Wall(float x) : ITrackCollisionQuery
    {
        public bool TryQueryCollision(in Vector3 position, float radius, out TrackCollisionSample sample)
        {
            sample = new TrackCollisionSample { Normal = -Vector3.UnitX, PenetrationMeters = position.X + radius - x, Friction = .5f, Restitution = .07f };
            return sample.PenetrationMeters > 0;
        }
    }
}
