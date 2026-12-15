using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator : IVehicleSimulation, IVehicleStepSource, IWindReceiver, ITireAmbientReceiver
{
    private ITrackCollisionQuery? _barriers;
    private TrackRubberState? _rubber;
    private bool _advancesTrackState = true;
    private readonly SurfaceCatalog _surfaceCatalog;

    public VehicleSimulator(SurfaceCatalog? surfaceCatalog = null)
    {
        _surfaceCatalog = surfaceCatalog ?? SurfaceCatalog.Default;
        _tangent = CreateTangent();
        _powertrain = new(DistributeWheelTorque, PredictNextWheelSpeeds);
    }

    /// <inheritdoc />
    public void SetWind(Vector3 velocityMps) => _aerodynamics.SetWind(velocityMps);

    public VehicleSimulator(SimulationSetup setup) : this()
    {
        var atmosphere = setup.Atmosphere ?? AtmosphereSpecs.Standard;
        if (!atmosphere.IsValid)
            throw new ArgumentException("Invalid atmosphere density or wind velocity.", nameof(setup));
        _aerodynamics.SetAtmosphere(atmosphere);
        _brushElements = setup.BrushElements ?? Contracts.PhysicsModelRevision.ElementCount;
        _tireAirC = _tireAirStartC = _tireRoadC = setup.Tires?.AirTemperatureC ?? 20f;
        _tireBlanketFrontC = setup.Tires?.BlanketFrontC ?? 0f;
        _tireBlanketRearC = setup.Tires?.BlanketRearC ?? 0f;
        SetVehicleSpecs(setup.Specs);
        SetTrackQuery(setup.Surface);
        _barriers = setup.Barriers;
        _rubber = setup.Rubber;
        _water = setup.Water;
        _advancesTrackState = setup.AdvancesTrackState;
        _road = _rubber?.Road ?? _water?.Road;
        PitLimitKphOverride = setup.PitLimitKph;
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

    public VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command, in AeroWake wake)
    {
        if (!wake.IsValid) throw new ArgumentException("Wake factors must be in [0, 1].", nameof(wake));
        SetDriverInputs(in command);
        StepCore(fixedDeltaSeconds, wake);
        return ReadStepResult();
    }

    public bool TryReadWakeGeometry(out float bodyAreaM2, out float frontAxleMeters, out float rearAxleMeters)
    {
        bodyAreaM2 = _specs.Aerodynamics?.Body?.AreaM2 ?? 0f;
        frontAxleMeters = _specs.FrontAxleOffsetMeters;
        rearAxleMeters = _specs.RearAxleOffsetMeters;
        return bodyAreaM2 > 0f;
    }

    // Footprint of the last step: world contact of each wheel, the road projection its grid accesses
    // were made at, and whether the wheel carried a load. Rewritten by every step, cleared by ResetVehicle; not part of the snapshot
    // (the session drops its footprints at Reset and LoadState).
    private readonly Vector2[] _footprintPoint = new Vector2[4];
    private readonly RoadProjection[] _footprintRoad = new RoadProjection[4];
    private readonly bool[] _footprintLoaded = new bool[4];

    /// <summary>
    /// World contacts of the four wheels after the last step. <c>OffGrid</c> when no grid is shared, a wheel carried no load (its
    /// projection may be stale), a wheel is more than half the grid width plus the access reach from the axis, or the station is
    /// within the reach of the wrap of the grid stations (the end of a route that is not a loop, the seam of a loop whose ends are
    /// more than 1 m apart: the cells there are neighbours although the cars are not): the session then steps in series.
    /// </summary>
    public void ReadFootprint(out WheelFootprint footprint)
    {
        footprint = default;
        if (_road is null || (_rubber is null && _water is null)) return;
        footprint.FrontLeft = _footprintPoint[0]; footprint.FrontRight = _footprintPoint[1];
        footprint.RearLeft = _footprintPoint[2]; footprint.RearRight = _footprintPoint[3];
        float reach = MathF.Max(_rubber?.AccessReachMeters ?? 0f, _water?.AccessReachMeters ?? 0f);
        float limit = (_rubber?.Grid.HalfWidthMeters ?? _water!.Layout.HalfWidthMeters) + reach;
        float length = _road.Length;
        bool wraps = !_road.IsLoop || _road.ClosingGapMeters > 1f;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            RoadProjection road = _footprintRoad[wheel];
            if (!_footprintLoaded[wheel] || !float.IsFinite(road.Station) || !float.IsFinite(road.Offset) || MathF.Abs(road.Offset) > limit ||
                (wraps && (road.Station < reach || road.Station > length - reach)))
                footprint.OffGrid = true;
        }
    }

    // A loaded wheel records its contact; a wheel that carried no load stays unloaded (cleared before the tyre branch) so that ReadFootprint reports OffGrid.
    private void RecordFootprint(int wheel, Vector3 contactOffset)
    {
        Vector3 point = _position + contactOffset;
        _footprintPoint[wheel] = new(point.X, point.Y);
        _footprintLoaded[wheel] = true;
        if (_rubber is null && _water is not null) _footprintRoad[wheel] = _wheelRoad[wheel];
    }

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
