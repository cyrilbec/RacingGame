using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator : IVehicleSimulation, IVehicleStepSource
{
    private ITrackCollisionQuery? _barriers;
    private TrackRubberState? _rubber;
    private bool _advancesTrackState = true;
    private readonly SurfaceCatalog _surfaceCatalog;

    public VehicleSimulator(SurfaceCatalog? surfaceCatalog = null)
    {
        _surfaceCatalog = surfaceCatalog ?? SurfaceCatalog.Default;
        _powertrain = new(DistributeWheelTorque, PredictNextWheelSpeeds);
    }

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
        _water = setup.Water;
        _advancesTrackState = setup.AdvancesTrackState;
        _road = _rubber?.Road ?? _water?.Road;
        PitLimitKphOverride = setup.PitLimitKph;
        _tireForceModel = setup.TireForceModel ?? BrushTireForceModel.Instance;
        if (setup.Damage != DamageMode.Off && setup.Specs.Damage is { } damage)
        {
            _damage = new DamageModel(damage);
            _damageFull = setup.Damage == DamageMode.Full;
            if (_damageFull && setup.Specs.ChassisCollisionSpheres is { } spheres) _crushedSpheres = (ChassisCollisionSphere[])spheres.Clone();
        }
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
        AdvanceSolver(fixedDeltaSeconds, in command);
        return ReadFrame();
    }

    public VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command)
    {
        AdvanceSolver(fixedDeltaSeconds, in command);
        return ReadStepResult();
    }

    /// <summary>Skeleton (plan 35): serial behaviour, no footprint.</summary>
    public void ReadFootprint(out WheelFootprint footprint) => footprint = default;

    public VehicleFrame ReadFrame() => VehicleFrame.FromSnapshot(ReadSnapshot());

    private void AdvanceSolver(float fixedDeltaSeconds, in DriverInputs command)
    {
        SetDriverInputs(in command);
        Step(fixedDeltaSeconds);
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
