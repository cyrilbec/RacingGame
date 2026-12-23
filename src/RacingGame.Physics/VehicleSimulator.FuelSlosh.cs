using System.Numerics;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly FuelSloshModel _fuelSlosh = new();

    private bool HasFuelSlosh => _specs.Fuel?.Slosh is not null && _specs.FuelTank is not null;

    /// <summary>Tank centre from the centre of mass of the sprung body, in body axes.</summary>
    private Vector3 FuelTankArm() =>
        _specs.FuelTank!.Value.TankCenterMeters - _specs.CenterOfMassFromAxleMidpointMeters - _chassis.CenterOffset;

    /// <summary>Adds the reaction of the sloshing fuel to the forces of the step (world axes, moment about the centre of mass).</summary>
    private void StepFuelSlosh(float dt, ref Vector3 totalForce, ref Vector3 totalMoment)
    {
        if (!HasFuelSlosh) return;
        _fuelSlosh.Step(_specs.Fuel!.Slosh!, _specs.Fuel.CapacityKg, _systems.AppliedFuelKg, FuelTankArm(), dt,
            out Vector3 force, out Vector3 moment);
        totalForce += Vector3.Transform(force, _orientation);
        totalMoment += Vector3.Transform(moment, _orientation);
    }

    private void ObserveFuelSlosh(Vector3 localAcceleration, Vector3 localAngularVelocity, Vector3 localAngularAcceleration, Quaternion inverseOrientation)
    {
        if (!HasFuelSlosh) return;
        _fuelSlosh.Observe(localAcceleration, localAngularVelocity, localAngularAcceleration,
            Vector3.Transform(Vector3.UnitZ, inverseOrientation), FuelTankArm(), Gravity);
    }
}
