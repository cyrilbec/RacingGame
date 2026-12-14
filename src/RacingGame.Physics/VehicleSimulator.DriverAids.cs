using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Aids;
using RacingGame.Physics.Components.Brakes;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly DriverAidsModel _aids = new();
    private readonly BrakeModel _brakes = new();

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

    private float RemovedBrakeTorque(int wheel) =>
        _inputs.Brake * _brakes.MaxTorque(wheel, in _specs, BrakeFrontShare()) * (1f - _aids.AbsPressure(wheel));

    private float? BrakeFrontShare() => _specs.Cockpit?.BrakeBias is not null ? FrontBrakeShare() : null;

    private float GetWheelBrakeTorque(int wheel) =>
        _brakes.WheelTorque(wheel, in _specs, BrakeFrontShare(), _inputs.Brake, _inputs.Handbrake, _aids.AbsPressure(wheel));
}
