using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Race;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 136, prompt 01 : le corps fantôme d'une voiture distante.</summary>
public sealed class RemoteCarBodyTests
{
    private static readonly VehicleSpecs Specs = TestVehicles.Specs(TestVehicles.ReferenceId);
    private static readonly SimulationRate Rate = new(1000);

    private static (VehicleSimulator Solver, VehicleState State) Rolling()
    {
        VehicleSimulator solver = AdversairesScenarios.Solver(Specs, opponent: true);
        solver.Reset(AdversairesScenarios.Pose(Specs, 3f, -2f, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .4f)));
        VehicleState state = default;
        for (int i = 0; i < 500; i++)
            state = solver.Step(Rate.StepDeltaSeconds, new DriverInputs { RequestedGear = 1, Throttle = .3f, SteeringWheelAngleRad = .2f }).State;
        return (solver, state);
    }

    private static RemoteCarBody Ghost(VehicleSimulator solver, in VehicleState state, long step = 10)
    {
        RemoteCarBody body = new(solver.Describe(), Rate);
        body.SetSample(step, in state);
        body.PredictTo(step);
        return body;
    }

    private static void Near(float expected, float actual, float relative = 1e-4f) =>
        Assert.True(MathF.Abs(expected - actual) <= relative * MathF.Max(1f, MathF.Abs(expected)), $"attendu {expected}, obtenu {actual}");

    private static void Near(Vector3 expected, Vector3 actual, float relative = 1e-4f) =>
        Assert.True((expected - actual).Length() <= relative * MathF.Max(1f, expected.Length()), $"attendu {expected}, obtenu {actual}");

    [Fact(DisplayName = "RemoteCar : sphères, vitesse et masse inverse de contact identiques à celles du solveur à l'instant de l'échantillon")]
    public void RemoteCar_MatchesSolverAtSampleStep()
    {
        (VehicleSimulator solver, VehicleState state) = Rolling();
        RemoteCarBody ghost = Ghost(solver, in state);
        Assert.Equal(solver.CollisionSphereCount, ghost.CollisionSphereCount);
        for (int i = 0; i < ghost.CollisionSphereCount; i++)
        {
            solver.GetCollisionSphere(i, out Vector3 c, out float r, out float f, out float e);
            ghost.GetCollisionSphere(i, out Vector3 gc, out float gr, out float gf, out float ge);
            Near(c, gc, 2e-5f);
            Assert.Equal((r, f, e), (gr, gf, ge));
        }
        solver.GetBoundingSphere(out Vector3 center, out float radius);
        ghost.GetBoundingSphere(out Vector3 ghostCenter, out float ghostRadius);
        Near(center, ghostCenter, 2e-5f);
        Near(radius, ghostRadius);
        Vector3 point = center + new Vector3(1.8f, .6f, .1f), direction = Vector3.Normalize(new Vector3(-.8f, .5f, .1f));
        Near(solver.ContactVelocityAt(point), ghost.ContactVelocityAt(point), 2e-4f);
        Near(solver.InverseContactMass(point, direction), ghost.InverseContactMass(point, direction), 5e-4f);
    }

    [Fact(DisplayName = "RemoteCar : l'impulsion change la vitesse comme celle du solveur, puis TakeImpulse la restitue une seule fois")]
    public void RemoteCar_ImpulseAndTake()
    {
        (VehicleSimulator solver, VehicleState state) = Rolling();
        RemoteCarBody ghost = Ghost(solver, in state);
        solver.GetBoundingSphere(out Vector3 center, out _);
        Vector3 point = center + new Vector3(-1.6f, .5f, .05f), impulse = new(1800f, -700f, 120f);
        solver.ApplyContactImpulse(point, impulse);
        ghost.ApplyContactImpulse(point, impulse);
        Near(solver.ContactVelocityAt(point), ghost.ContactVelocityAt(point), 2e-4f);
        ghost.ApplyContactPositionShift(new Vector3(0f, .02f, 0f));
        Assert.True(ghost.TakeImpulse(out Vector3 linear, out Vector3 angular, out Vector3 shift, out uint sequence));
        Assert.Equal(1u, sequence);
        Near(impulse, linear, 1e-6f);
        Near(Vector3.Cross(point - ghost.PositionMeters + new Vector3(0f, .02f, 0f), impulse), angular, 1e-5f);
        Assert.Equal(new Vector3(0f, .02f, 0f), shift);
        Assert.False(ghost.TakeImpulse(out _, out _, out _, out _));
    }

    [Fact(DisplayName = "RemoteCar : la prédiction avance à vitesse constante et fait tourner la caisse dans le sens de la vitesse angulaire")]
    public void RemoteCar_PredictsAtConstantVelocity()
    {
        VehicleState state = new(new Vector3(10f, 0f, 0f), Quaternion.Identity, new Vector3(30f, 0f, 0f), new Vector3(0f, 0f, 1f), 0f, 1);
        (VehicleSimulator solver, _) = Rolling();
        RemoteCarBody ghost = new(solver.Describe(), Rate);
        ghost.SetSample(100, in state);
        ghost.PredictTo(300);
        float centerOffset = Vector3.Transform(solver.Describe().CenterOfMassOffsetMeters, ghost.Orientation).X;
        Near(10f + centerOffset + 30f * .2f, ghost.PositionMeters.X, 1e-3f);
        Vector3 forward = Vector3.Transform(Vector3.UnitX, ghost.Orientation);
        Near(MathF.Atan2(forward.Y, forward.X), .2f, 1e-4f);
        Assert.True(ghost.LinearVelocityMps.X > 29.9f);
        ghost.PredictTo(100);
        Assert.Equal(Quaternion.Identity, ghost.Orientation);
    }

    [Fact(DisplayName = "RemoteCar : sans vitesse angulaire, l'orientation de l'échantillon est conservée")]
    public void RemoteCar_KeepsOrientationWithoutSpin()
    {
        Quaternion q = Quaternion.CreateFromYawPitchRoll(.7f, .05f, -.02f);
        VehicleState state = new(Vector3.Zero, q, new Vector3(20f, 0f, 0f), Vector3.Zero, 0f, 1);
        (VehicleSimulator solver, _) = Rolling();
        RemoteCarBody ghost = new(solver.Describe(), Rate);
        ghost.SetSample(5, in state);
        ghost.PredictTo(500);
        Assert.Equal(q, ghost.Orientation);
    }

    [Fact(DisplayName = "RemoteCar : une impulsion en vol modifie la prédiction jusqu'à son acquittement, sans débordement de l'anneau")]
    public void RemoteCar_InFlightImpulseUntilAcknowledged()
    {
        (VehicleSimulator solver, VehicleState state) = Rolling();
        RemoteCarBody ghost = Ghost(solver, in state);
        solver.GetBoundingSphere(out Vector3 center, out _);
        ghost.ApplyContactImpulse(center + new Vector3(-1.6f, .5f, .05f), new Vector3(1800f, -700f, 120f));
        Assert.True(ghost.TakeImpulse(out _, out _, out _, out uint sequence));
        Assert.Equal(1, ghost.InFlightCount);
        Vector3 withoutImpulse = state.LinearVelocityMps;
        ghost.PredictTo(14);
        Assert.NotEqual(withoutImpulse, ghost.LinearVelocityMps);
        ghost.SetSample(12, in state, sequence);
        ghost.PredictTo(14);
        Assert.Equal(0, ghost.InFlightCount);
        Near(state.LinearVelocityMps + Vector3.Cross(state.AngularVelocityRadPerSec, Vector3.Transform(solver.Describe().CenterOfMassOffsetMeters, state.Orientation)), ghost.LinearVelocityMps, 1e-5f);
        Assert.Equal(0, ghost.InFlightOverflow);
    }
}
