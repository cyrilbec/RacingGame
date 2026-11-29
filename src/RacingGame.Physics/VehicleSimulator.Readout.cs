using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

// Read-only views of the last completed step: telemetry and render snapshot.
public sealed partial class VehicleSimulator
{
    /// <summary>Diagnostics from the last completed step. Read on the solver thread.</summary>
    public PhysicsTelemetry ReadTelemetry() => new()
    {
        SimulationTick = _tick,
        SpeedMps = _velocity.Length(),
        EngineRpm = _powertrain.EngineRpm,
        Engine = _powertrain.Engine,
        Drivetrain = _powertrain.Drivetrain,
        GearChange = _powertrain.Gearbox.Read(_inputs.RequestedGear),
        TotalForceNewtons = _totalForce,
        TotalMomentNm = _totalMoment,
        ChassisContactCount = _chassisContactCount,
        ChassisSoilContact = _chassisSoilContact,
        ChassisImpulseNewtonSeconds = _chassisImpulse,
        ForceFeedback = _steeringOutput,
        Aero = _aerodynamics.Telemetry,
        FrontLeft = _wheelTelemetry[0],
        FrontRight = _wheelTelemetry[1],
        RearLeft = _wheelTelemetry[2],
        RearRight = _wheelTelemetry[3],
        AbsBrakePressure = new(_aids.AbsPressure(0), _aids.AbsPressure(1), _aids.AbsPressure(2), _aids.AbsPressure(3)),
        AbsModulator = ReadAbsModulator(),
        TractionTorqueFraction = _aids.TractionTorqueFraction,
        FuelLevelKg = _systems.FuelKg,
        VehicleMassKg = _specs.MassKg,
        WaterTempC = _systems.WaterC,
        OilTempC = _systems.OilC,
        PitLimiterThrottleCap = _systems.PitCap
    };

    bool IPhysicsTelemetrySource.TryReadTelemetry(out PhysicsTelemetry telemetry)
    {
        telemetry = ReadTelemetry();
        return true;
    }

    public VehicleRenderSnapshot ReadSnapshot() => new()
    {
        SimulationTick = _tick,
        SimulationTimeSeconds = _simulationTime,
        PositionMeters = _position - Vector3.Transform(_chassis.CenterOffset, _orientation),
        Orientation = _orientation,
        LinearVelocityMps = VelocityAtOffset(-Vector3.Transform(_chassis.CenterOffset, _orientation)),
        AngularVelocityRadPerSec = _angularVelocity,
        SteeringAngleRad = _specs.Steering.HasValue ? CentralSteeringAngle :
            _inputs.SteeringWheelAngleRad / MathF.Max(_specs.SteeringRatio, 1e-3f),
        SuspensionHub = BuildSuspensionHub(),
        HasSuspensionHub = true,
        WheelSteeringAnglesRad = _wheelSteeringAngles,
        WheelCamberAnglesRad = _wheelCamberAngles,
        ForceFeedback = _steeringOutput,
        ActiveAero = _aerodynamics.ActiveAero,
        EngineRpm = _powertrain.EngineRpm,
        Gear = _powertrain.Gearbox.EngagedGear,
        Dashboard = BuildDashboardSignals(),
        CenterOfMassFromAxleMidpointMeters = _specs.CenterOfMassFromAxleMidpointMeters,
        GearChange = _powertrain.Gearbox.Read(_inputs.RequestedGear),
        IsBackfireTriggered = _backfireSnapshotRemaining > 0f,
        IsBrakeLightOn = _inputs.Brake > 0.06f,
        BrakeDiscTempFrontLeftC = _brakeDiscTempC[0],
        BrakeDiscTempFrontRightC = _brakeDiscTempC[1],
        BrakeDiscTempRearLeftC = _brakeDiscTempC[2],
        BrakeDiscTempRearRightC = _brakeDiscTempC[3],
        TireTempFrontLeftC = _tireTempC[0], TireTempFrontRightC = _tireTempC[1],
        TireTempRearLeftC = _tireTempC[2], TireTempRearRightC = _tireTempC[3],
        TireWear01 = new(_tireSpatial.MeanWear(0), _tireSpatial.MeanWear(1),
            _tireSpatial.MeanWear(2), _tireSpatial.MeanWear(3)),
        TireDeflectionMeters = new(
            _wheelTelemetry[0].HasContact ? _wheelTelemetry[0].TireDeflectionMeters : 0f,
            _wheelTelemetry[1].HasContact ? _wheelTelemetry[1].TireDeflectionMeters : 0f,
            _wheelTelemetry[2].HasContact ? _wheelTelemetry[2].TireDeflectionMeters : 0f,
            _wheelTelemetry[3].HasContact ? _wheelTelemetry[3].TireDeflectionMeters : 0f),
        HasTireDeflection = true,
        TireFlatSpotDepthMm = new(_tireFlatSpot.DepthMeters(0) * 1e3f, _tireFlatSpot.DepthMeters(1) * 1e3f,
            _tireFlatSpot.DepthMeters(2) * 1e3f, _tireFlatSpot.DepthMeters(3) * 1e3f),
        TireEmissions = new(TireEmission.Read(0), TireEmission.Read(1), TireEmission.Read(2), TireEmission.Read(3)),
        HasTireEmissions = true,
        TireDeformations = new(_tireDeformations[0], _tireDeformations[1], _tireDeformations[2], _tireDeformations[3]),
        HasTireDeformations = true,
        Damage = _damage is null ? default : _damage.State,
        HasDamage = _damage is not null,
        TirePressureBar = new(_tireSpatial.PressureBar(0), _tireSpatial.PressureBar(1),
            _tireSpatial.PressureBar(2), _tireSpatial.PressureBar(3)),
        TireOptimalTemperatureC = new(_specs.GetTireModel(true).OptimalMinC,
            _specs.GetTireModel(true).OptimalMaxC, _specs.GetTireModel(false).OptimalMinC,
            _specs.GetTireModel(false).OptimalMaxC),
        TireCells = _tireSpatial.GetSnapshot(),
        HasTireSpatialCells = true,
        HasWheelAngularSpeeds = true,
        WheelAngularSpeedFrontLeftRadPerSec = _wheelAngularSpeed[0],
        WheelAngularSpeedFrontRightRadPerSec = _wheelAngularSpeed[1],
        WheelAngularSpeedRearLeftRadPerSec = _wheelAngularSpeed[2],
        WheelAngularSpeedRearRightRadPerSec = _wheelAngularSpeed[3],
        SuspensionCompressionFrontLeftMeters = _suspensionCompression[0],
        SuspensionCompressionFrontRightMeters = _suspensionCompression[1],
        SuspensionCompressionRearLeftMeters = _suspensionCompression[2],
        SuspensionCompressionRearRightMeters = _suspensionCompression[3],
        TireSlipRatioFrontLeft = _tireSlip[0],
        TireSlipRatioFrontRight = _tireSlip[1],
        TireSlipRatioRearLeft = _tireSlip[2],
        TireSlipRatioRearRight = _tireSlip[3]
    };
}
