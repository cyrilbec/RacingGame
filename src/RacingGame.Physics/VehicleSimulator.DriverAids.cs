using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Aids;
using RacingGame.Physics.Components.Brakes;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly DriverAidsModel _aids = new();

    private void ResetDriverAids() => _aids.Reset();

    private void UpdateDriverAids(float frontDriveShare, float dt)
    {
        Span<float> slips = stackalloc float[4];
        for (int wheel = 0; wheel < 4; wheel++) slips[wheel] = _wheelTelemetry[wheel].LongitudinalSlipRatio;
        _aids.Update(in _specs, AbsLevel, TcLevel, _inputs.Brake, _velocity.Length(), slips, frontDriveShare, dt);
    }

    private AbsModulatorTelemetry ReadAbsModulator()
    {
        if (_specs.Abs?.Cycle is null) return default;
        return new AbsModulatorTelemetry
        {
            Phase = new((float)_aids.Phase(0), (float)_aids.Phase(1), (float)_aids.Phase(2), (float)_aids.Phase(3)),
            CycleCount = new(_aids.CycleCount(0), _aids.CycleCount(1), _aids.CycleCount(2), _aids.CycleCount(3)),
            LastDumpStartSeconds = new(_aids.LastDumpStart(0), _aids.LastDumpStart(1), _aids.LastDumpStart(2), _aids.LastDumpStart(3)),
            CycleDepth = new(_aids.CycleDepth(0), _aids.CycleDepth(1), _aids.CycleDepth(2), _aids.CycleDepth(3)),
            RemovedBrakeTorqueNm = new(RemovedBrakeTorque(0), RemovedBrakeTorque(1), RemovedBrakeTorque(2), RemovedBrakeTorque(3))
        };
    }

    private float RemovedBrakeTorque(int wheel) => _inputs.Brake * MaxBrakeTorque(wheel) * (1f - _aids.AbsPressure(wheel));

    private float MaxBrakeTorque(int wheel)
    {
        bool front = wheel < 2;
        float maxBrakeTorque = front ? _specs.EffectiveFrontBrakeTorqueNm : _specs.EffectiveRearBrakeTorqueNm;
        if (_specs.Cockpit?.BrakeBias is not null)
        {
            // The total torque stays the same; the bias moves the share between the axles.
            float total = _specs.EffectiveFrontBrakeTorqueNm + _specs.EffectiveRearBrakeTorqueNm;
            maxBrakeTorque = total * (front ? FrontBrakeShare() : 1f - FrontBrakeShare());
        }
        if (_specs.BrakeThermal is { } thermal)
        {
            BrakeDiscThermalSpecs disc = front ? thermal.Front : thermal.Rear;
            maxBrakeTorque *= BrakeThermal.FrictionFactor(disc.FrictionCurve, disc.NominalFriction, _brakeDiscTempC[wheel]);
        }
        return maxBrakeTorque;
    }

    private float GetWheelBrakeTorque(int wheel) =>
        _inputs.Brake * MaxBrakeTorque(wheel) * _aids.AbsPressure(wheel) + (wheel >= 2 ? _inputs.Handbrake * 2400f : 0f);
}