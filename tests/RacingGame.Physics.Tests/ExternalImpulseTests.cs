using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Plan 136, prompt 01 : <c>ApplyExternalImpulse</c> et <c>Describe</c> du solveur.</summary>
public sealed class ExternalImpulseTests
{
    private static readonly VehicleSpecs Specs = TestVehicles.Specs(TestVehicles.ReferenceId);

    private static VehicleSimulator Rolling()
    {
        VehicleSimulator solver = AdversairesScenarios.Solver(Specs, opponent: true);
        solver.Reset(AdversairesScenarios.Pose(Specs, 0f, 0f, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f)));
        for (int i = 0; i < 400; i++) solver.Step(1f / 400f, new DriverInputs { RequestedGear = 1, Throttle = .3f });
        return solver;
    }

    private static void Near(Vector3 expected, Vector3 actual)
    {
        float scale = MathF.Max(1f, expected.Length());
        Assert.True((expected - actual).Length() <= 1e-6f * scale, $"attendu {expected}, obtenu {actual}");
    }

    [Fact(DisplayName = "ExternalImpulse : ApplyContactImpulse(P, J) et ApplyExternalImpulse(J, (P - p) x J, 0) donnent les mêmes vitesses")]
    public void ExternalImpulse_MatchesContactImpulse()
    {
        Vector3 point = new(1.4f, -.7f, .1f), impulse = new(-2400f, 900f, 300f);
        VehicleSimulator contact = Rolling(), external = Rolling();
        VehicleRenderSnapshot before = external.ReadSnapshot();
        // _position est le centre de masse : le bras est pris depuis ce point, lu par le contact sur un point proche de la voiture.
        contact.ApplyContactImpulse(before.PositionMeters + point, impulse);
        external.ApplyExternalImpulse(impulse, Vector3.Cross(before.PositionMeters + point - Position(external), impulse), Vector3.Zero);
        contact.Step(1f / 400f, new DriverInputs { RequestedGear = 1, Throttle = .3f });
        external.Step(1f / 400f, new DriverInputs { RequestedGear = 1, Throttle = .3f });
        VehicleRenderSnapshot a = contact.ReadSnapshot(), b = external.ReadSnapshot();
        Near(a.LinearVelocityMps, b.LinearVelocityMps);
        Near(a.AngularVelocityRadPerSec, b.AngularVelocityRadPerSec);
        Near(a.PositionMeters, b.PositionMeters);
    }

    [Fact(DisplayName = "ExternalImpulse : l'impulsion change la vitesse, le décalage la position, au pas suivant")]
    public void ExternalImpulse_AppliedAtNextStep()
    {
        VehicleSimulator reference = Rolling(), pushed = Rolling();
        Vector3 impulse = new(0f, 1300f, 0f), shift = new(0f, .05f, 0f);
        pushed.ApplyExternalImpulse(impulse, Vector3.Zero, shift);
        Assert.Equal(reference.ReadSnapshot().LinearVelocityMps, pushed.ReadSnapshot().LinearVelocityMps);
        DriverInputs inputs = new() { RequestedGear = 1, Throttle = .3f };
        reference.Step(1f / 400f, inputs);
        pushed.Step(1f / 400f, inputs);
        VehicleRenderSnapshot a = reference.ReadSnapshot(), b = pushed.ReadSnapshot();
        Assert.InRange(b.LinearVelocityMps.Y - a.LinearVelocityMps.Y, .5f, 1.5f);
        Assert.InRange(b.PositionMeters.Y - a.PositionMeters.Y, .04f, .08f);
    }

    [Fact(DisplayName = "ExternalImpulse : Describe donne les sphères non écrasées et une réponse de corps utilisable avant le premier pas")]
    public void ExternalImpulse_DescribeBeforeFirstStep()
    {
        VehicleSimulator solver = AdversairesScenarios.Solver(Specs, opponent: true);
        solver.Reset(AdversairesScenarios.Pose(Specs, 0f, 0f));
        CarDescription before = solver.Describe();
        Assert.Equal(Specs.ChassisCollisionSpheres!.Length, before.SphereCount);
        Assert.True(before.Response.InverseMass.X > 0f && before.BoundingRadiusMeters > 1f);
        solver.Step(1f / 400f, new DriverInputs { RequestedGear = 1 });
        CarDescription after = solver.Describe();
        Assert.Equal(before.SphereCount, after.SphereCount);
        Assert.Equal(before.Response.InverseMass, after.Response.InverseMass);
    }

    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Field, Name = "_position")]
    private static extern ref Vector3 Position(VehicleSimulator solver);
}
