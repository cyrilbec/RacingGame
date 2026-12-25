using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

// Lecture du moteur et de la transmission à la fin d'un pas, pour le son.
internal sealed partial class PowertrainModel
{
    public void ReadDriveline(float throttle01, float speedMps, out DrivelineSample sample)
    {
        sample = new DrivelineSample
        {
            EngineRpm = _engineRpm, Combustion01 = _combustion01, Throttle01 = throttle01, BoostAbsoluteBar = _turboBoostAbsoluteBar,
            InputRpm = _transmissionInputSpeed * RpmPerRadPerSecond, ShaftTorqueNm = _shaftTorque, LashImpactRadPerSec = _lashImpact,
            SpeedMps = speedMps, Gear = Gearbox.EngagedGear, Running = _engineRunning,
            Cut = (_engineTelemetry.CutCause & (CombustionCutCause.Limiter | CombustionCutCause.Shift)) != 0
        };
        if (_cylinders is not { } cylinders) return;
        sample.CrankDeg = cylinders.CrankDeg;
        sample.CylinderCount = cylinders.Strength.Length;
        cylinders.Strength.CopyTo(sample.Strengths);
    }
}
