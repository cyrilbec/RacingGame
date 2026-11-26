using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>The mass properties follow the fuel level in steps of this size, in kg (quasi-static update).</summary>
    public const float FuelMassUpdateStepKg = 0.25f;

    private float _fuelAppliedKg;
    private VehicleSpecs _startSpecs;
    private SprungChassis _startChassis;
    private readonly Vector3[] _startWheelOffsets = new Vector3[4];

    /// <summary>Starts a step with mass properties that match the fuel burned so far (never in the middle of an integration).</summary>
    private void UpdateFuelMass()
    {
        if (_specs.Fuel is null || _specs.FuelTank is null) return;
        float level = _fuelKg;
        if (MathF.Abs(level - _fuelAppliedKg) >= FuelMassUpdateStepKg || (level <= 0f && _fuelAppliedKg > 0f))
            ApplyFuelMass(level);
    }

    /// <summary>Remembers the mass properties installed by <c>SetVehicleSpecs</c>, restored by every reset.</summary>
    private void CaptureStartMass()
    {
        _startSpecs = _specs;
        _startChassis = _chassis;
        Array.Copy(_localWheelOffsets, _startWheelOffsets, _startWheelOffsets.Length);
        _fuelAppliedKg = _specs.Fuel is not null ? _specs.FuelLoadKg : 0f;
    }

    private void RestoreStartMass()
    {
        if (_specs.FuelTank is null && _startSpecs.FuelTank is null) return;
        _specs = _startSpecs;
        _chassis = _startChassis;
        Array.Copy(_startWheelOffsets, _localWheelOffsets, _startWheelOffsets.Length);
        _fuelAppliedKg = _specs.FuelLoadKg;
        RefreshMassDependentCaches();
    }

    private void ApplyFuelMass(float fuelKg)
    {
        MassProperties p = _specs.FuelTank!.Value.At(fuelKg);
        VehicleSpecs next = _specs; // struct copy
        next.MassKg = p.MassKg;
        next.FrontWeightDistribution = 0.5f + p.CenterMeters.X / next.WheelbaseMeters;
        next.CenterOfMassLateralOffsetMeters = p.CenterMeters.Y;
        next.CenterOfMassHeightMeters = p.CenterMeters.Z;
        next.InertiaTensorKgM2 = p.InertiaKgM2;
        next.InertiaOffDiagonalKgM2 = p.InertiaOffDiagonalKgM2;
        // next.FuelLoadKg stays the starting load: resets read it.
        if (!SprungChassis.TryCreate(in next, out SprungChassis chassis)) return;

        // The body does not move: only the centre of mass shifts, so the axle midpoint stays fixed in the world.
        Vector3 axle = _position - Vector3.Transform(_chassis.CenterOffset, _orientation)
            - Vector3.Transform(_specs.CenterOfMassFromAxleMidpointMeters, _orientation);
        Vector3 newPosition = axle + Vector3.Transform(next.CenterOfMassFromAxleMidpointMeters, _orientation)
            + Vector3.Transform(chassis.CenterOffset, _orientation);
        _velocity += Vector3.Cross(_angularVelocity, newPosition - _position);
        _position = newPosition;
        _chassis = chassis;
        _specs = next;
        for (int wheel = 0; wheel < _localWheelOffsets.Length; wheel++)
            _localWheelOffsets[wheel] = next.GetWheelOffset(wheel) - chassis.CenterOffset;
        _fuelAppliedKg = fuelKg;
        RefreshMassDependentCaches();
    }

    /// <summary>Recomputes the values derived from the centre of mass or the weight distribution that are cached by the Configure methods.</summary>
    private void RefreshMassDependentCaches()
    {
        UpdateAerodynamicArms();
        _steeringReferenceCompression = _specs.EstimateStaticRideHeight(true).SuspensionCompressionMeters;
    }
}
