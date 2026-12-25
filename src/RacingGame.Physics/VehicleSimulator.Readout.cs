using RacingGame.Physics.Track;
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
        EngineThrottle01 = _combustionThrottle,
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
        PitLimiterThrottleCap = _systems.PitCap,
        HybridEnergyKj = _powertrain.HybridEnergyKj,
        HybridPowerKw = _powertrain.HybridPowerKw,
        HybridEnergyFraction = _powertrain.HybridEnergyFraction,
        PushToPassRemainingSeconds = (float)(_powertrain.PushToPass?.RemainingSeconds ?? 0d),
        PushToPassActive = _powertrain.PushToPass?.Active ?? false,
        PushToPassCooldownSeconds = (float)(_powertrain.PushToPass?.CooldownSeconds ?? 0d)
    };

    /// <inheritdoc />
    public void ReadDriveline(out DrivelineSample sample) =>
        _powertrain.ReadDriveline(_combustionThrottle, _velocity.Length(), out sample);

    bool IPhysicsTelemetrySource.TryReadTelemetry(out PhysicsTelemetry telemetry)
    {
        telemetry = ReadTelemetry();
        return true;
    }

    // Single source of the fields shared by ReadSnapshot (heavy frame) and ReadStepResult (light step).
    private Vector3 ReadPosition() => _position - Vector3.Transform(_chassis.CenterOffset, _orientation);
    private Vector3 ReadLinearVelocity() => VelocityAtOffset(-Vector3.Transform(_chassis.CenterOffset, _orientation));
    private bool ReadBackfire() => _backfireSnapshotRemaining > 0f;
    private Vector4 ReadWheelSpeeds() => new(_wheelAngularSpeed[0], _wheelAngularSpeed[1], _wheelAngularSpeed[2], _wheelAngularSpeed[3]);
    private Vector4 ReadCompression() => new(_suspensionCompression[0], _suspensionCompression[1], _suspensionCompression[2], _suspensionCompression[3]);

    private VehicleStepResult ReadStepResult() => new(
        new VehicleState(ReadPosition(), _orientation, ReadLinearVelocity(), _angularVelocity,
            _powertrain.EngineRpm, _powertrain.Gearbox.EngagedGear),
        ReadWheelSpeeds(), _wheelSteeringAngles, ReadCompression(), ReadBackfire(),
        _steeringOutput, _powertrain.Gearbox.Read(_inputs.RequestedGear))
    {
        WaterSprayKgPerS = new Vector4(_wheelTelemetry[0].Emission.WaterSprayKgPerS, _wheelTelemetry[1].Emission.WaterSprayKgPerS,
            _wheelTelemetry[2].Emission.WaterSprayKgPerS, _wheelTelemetry[3].Emission.WaterSprayKgPerS),
        WaterDepthMeters = new Vector4(_wheelTelemetry[0].WaterDepthMeters, _wheelTelemetry[1].WaterDepthMeters,
            _wheelTelemetry[2].WaterDepthMeters, _wheelTelemetry[3].WaterDepthMeters),
        OffRoadShare01 = OffRoadShare(out bool wetTarmac),
        WetTarmac = wetTarmac,
        BrakeLightOn = _inputs.Brake > 0.06f,
        DragAreaM2 = _aerodynamics.DragAreaM2,
        Damage = _damage is { } damage ? damage.State : null,
    };

    private float OffRoadShare(out bool wetTarmac)
    {
        int valid = 0, off = 0;
        wetTarmac = false;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            if (!_wheelTelemetry[wheel].HasContact) continue;
            valid++;
            switch (_wheelTelemetry[wheel].Surface)
            {
                case SurfaceType.Grass or SurfaceType.Gravel or SurfaceType.Sand or SurfaceType.Dirt: off++; break;
                case SurfaceType.TarmacWet: wetTarmac = true; break;
            }
        }
        return valid == 0 ? 0f : (float)off / valid;
    }

    public VehicleRenderSnapshot ReadSnapshot() => new()
    {
        SimulationTick = _tick,
        SimulationTimeSeconds = _simulationTime,
        PositionMeters = ReadPosition(),
        Orientation = _orientation,
        LinearVelocityMps = ReadLinearVelocity(),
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
        IsBackfireTriggered = ReadBackfire(),
        IsBrakeLightOn = _inputs.Brake > 0.06f,
        BrakeDiscTempFrontLeftC = _brakes.DiscTempC[0],
        BrakeDiscTempFrontRightC = _brakes.DiscTempC[1],
        BrakeDiscTempRearLeftC = _brakes.DiscTempC[2],
        BrakeDiscTempRearRightC = _brakes.DiscTempC[3],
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
        TireBulkTemperatureC = new(_tireSpatial.CarcassTemperature(0), _tireSpatial.CarcassTemperature(1),
            _tireSpatial.CarcassTemperature(2), _tireSpatial.CarcassTemperature(3)),
        TireGasTemperatureC = new(_tireSpatial.GasTemperature(0), _tireSpatial.GasTemperature(1),
            _tireSpatial.GasTemperature(2), _tireSpatial.GasTemperature(3)),
        TireCells = _tireSpatial.GetSnapshot(),
        HasTireSpatialCells = true,
        HasWheelAngularSpeeds = true,
        WheelAngularSpeedFrontLeftRadPerSec = ReadWheelSpeeds().X,
        WheelAngularSpeedFrontRightRadPerSec = ReadWheelSpeeds().Y,
        WheelAngularSpeedRearLeftRadPerSec = ReadWheelSpeeds().Z,
        WheelAngularSpeedRearRightRadPerSec = ReadWheelSpeeds().W,
        SuspensionCompressionFrontLeftMeters = ReadCompression().X,
        SuspensionCompressionFrontRightMeters = ReadCompression().Y,
        SuspensionCompressionRearLeftMeters = ReadCompression().Z,
        SuspensionCompressionRearRightMeters = ReadCompression().W,
        TireSlipRatioFrontLeft = _tireSlip[0],
        TireSlipRatioFrontRight = _tireSlip[1],
        TireSlipRatioRearLeft = _tireSlip[2],
        TireSlipRatioRearRight = _tireSlip[3],
        Powertrain = _powertrain.Presentation
    };
}
