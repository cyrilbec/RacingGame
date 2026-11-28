using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator : IVehicleSimulation
{
    private ITrackCollisionQuery? _barriers;
    private TrackRubberState? _rubber;

    public VehicleSimulator() => _powertrain = new(DistributeWheelTorque, PredictNextWheelSpeeds);

    public VehicleSimulator(SimulationSetup setup) : this()
    {
        var atmosphere = setup.Atmosphere ?? AtmosphereSpecs.Standard;
        if (!atmosphere.IsValid)
            throw new ArgumentException("Invalid atmosphere density or wind velocity.", nameof(setup));
        _aerodynamics.SetAtmosphere(atmosphere);
        SetVehicleSpecs(setup.Specs);
        SetTrackQuery(setup.Surface);
        _barriers = setup.Barriers;
        _rubber = setup.Rubber;
        PitLimitKphOverride = setup.PitLimitKph;
        _tireForceModel = setup.TireForceModel ?? BrushTireForceModel.Instance;
    }

    public VehicleFrame Reset(in VehicleSpawn spawn)
    {
        ResetVehicle(spawn.PositionMeters, spawn.Orientation);
        SetDriverInputs(new DriverInputs { RequestedGear = spawn.InitialGear });
        _powertrain.Gearbox.Reset(_inputs.RequestedGear);
        return VehicleFrame.FromSnapshot(ReadSnapshot());
    }

    public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
    {
        SetDriverInputs(in command);
        Step(fixedDeltaSeconds);
        return VehicleFrame.FromSnapshot(ReadSnapshot());
    }

    /// <summary>Advances one fixed step with optional wake modifiers from an external simulation.</summary>
    public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command, in AeroWake wake)
    {
        if (!wake.IsValid) throw new ArgumentException("Wake factors must be in [0, 1].", nameof(wake));
        SetDriverInputs(in command);
        StepCore(fixedDeltaSeconds, wake);
        return VehicleFrame.FromSnapshot(ReadSnapshot());
    }
}
