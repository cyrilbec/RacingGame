using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

/// <summary>
/// Snapshot of the solver state: everything that influences a future step, restorable bit for bit.
/// The order of the fields follows <see cref="ResetVehicle"/> and the partial files. A load needs an instance built with the same
/// configuration (specs, setup); the mass properties are rebuilt from the fuel level by the existing path.
/// <para>Not saved, by design (configuration, equal on any instance built the same way, or rebuilt by the load):
/// <c>_specs</c>, <c>_startSpecs</c>, <c>_startChassis</c>, <c>_startWheelOffsets</c>, <c>_chassis</c>, <c>_localWheelOffsets</c> (the starting values
/// are configuration, the current ones follow the fuel level through <see cref="ApplyFuelMass"/>); <c>_steeringReferenceCompression</c> and the
/// aerodynamic arms (rebuilt by <see cref="RefreshMassDependentCaches"/>); <c>_track</c>, <c>_barriers</c>, <c>_rubber</c>, <c>_water</c>, <c>_road</c>,
/// <c>_surfaceCatalog</c>, <c>_tireForceModel</c> (references to the world, saved by their own owners); <c>_advancesTrackState</c> (configuration); <c>_tirePatchFollowsSlope</c>, <c>_kerbTeeth</c>, <c>_slabJoints</c> (read from the track by <see cref="SetTrackQuery"/>); <c>_wheelKerbCoverage</c>, <c>_sampledKerbCoverage</c> (rewritten by every contact sampling before use); <c>_configured</c>, <c>_wheelInertiaKgM2</c>,
/// <c>_staticStiffness</c>, <c>_staticVelocityDamping</c>, <c>_surfaceProfiles</c>, <c>_longitudinalTreadRise*</c>, <c>_lateralTreadRise*</c>,
/// <c>_frontPivots</c>, <c>_ackermannSpread</c>, <c>_axleKinematics</c>, <c>_hasKinematics</c>, <c>_rackSteering</c>, <c>_upshiftRpm</c> (set by
/// Configure*); the damage specs; the delegates of the powertrain; the gearbox behavior.</para>
/// </summary>
public sealed partial class VehicleSimulator : ISimulationStateStore
{
    private int _stateSizeBytes = -1;

    /// <inheritdoc />
    public int PhysicsModelRevision => _modelState?.Revision ?? Contracts.PhysicsModelRevision.Historical;

    /// <summary>États du mode nouveau, ou null en mode historique (accès des contrôles).</summary>
    internal PhysicsModelState? ModelState => _modelState;

    /// <summary>Crée les états du mode nouveau à la composition (une fois par révision) ; null les retire.</summary>
    private void PreparePhysicsModelState(PhysicsModelSpecs? model)
    {
        if (model is null) _modelState = null;
        else if (_modelState is null || _modelState.Revision != model.Revision) { _modelState = new PhysicsModelState(model.Revision); _modelState.Reset(); }
    }

    /// <summary>Bytes written by <see cref="SaveState"/>: fixed once the vehicle is configured (measured once, no allocation afterwards).</summary>
    public int StateSizeBytes
    {
        get
        {
            if (_stateSizeBytes < 0)
            {
                StateWriter measure = StateWriter.Measuring();
                Save(ref measure);
                _stateSizeBytes = measure.Position;
            }
            return _stateSizeBytes;
        }
    }

    public void SaveState(Span<byte> destination)
    {
        if (destination.Length < StateSizeBytes)
            throw new ArgumentException("The destination is smaller than StateSizeBytes.", nameof(destination));
        StateWriter writer = new(destination);
        Save(ref writer);
    }

    public void LoadState(ReadOnlySpan<byte> source)
    {
        if (source.Length < StateSizeBytes)
            throw new ArgumentException("The source is smaller than StateSizeBytes.", nameof(source));
        // Le bloc du mode nouveau suit les octets historiques : une voiture historique refuse un état qui en porte un (jamais chargé en silence),
        // une voiture du mode nouveau refuse un état sans bloc ou d'une autre révision, avant toute écriture.
        if (_modelState is { } model) model.Validate(source[(StateSizeBytes - model.SizeBytes)..]);
        else if (FindModelBlock(source) is >= 0 and var block)
            throw new InvalidDataException(
                $"Cet état porte le mode nouveau de révision {PhysicsModelState.RevisionOf(source[block..])} : une voiture historique le refuse.");
        StateReader reader = new(source);
        Load(ref reader);
    }

    // Voiture historique face à un état plus long que le sien : le bloc du mode nouveau suit les octets historiques, ou termine l'état
    // quand le manifeste livré a gagné des états que la copie d'origine n'a pas (hybride, push-to-pass). -1 sans bloc.
    private int FindModelBlock(ReadOnlySpan<byte> source)
    {
        if (source.Length < StateSizeBytes + sizeof(int)) return -1;
        if (PhysicsModelState.HasMagic(source[StateSizeBytes..])) return StateSizeBytes;
        int last = source.Length - PhysicsModelState.BlockSizeBytes;
        return last > 0 && PhysicsModelState.HasMagic(source[last..]) ? last : -1;
    }

    /// <summary>Same bytes as <c>WriteNullable</c> of the output, with the three padding bytes after <c>IsValid</c> written as zero (a raw struct copy would carry stack garbage).</summary>
    private void WriteSteeringOutput(ref StateWriter w)
    {
        w.Write(_steeringOutput.HasValue);
        ForceFeedbackOutput o = _steeringOutput.GetValueOrDefault();
        w.Write(o.SteeringWheelTorqueNm); w.Write(o.FrontLeftPivotMomentNm); w.Write(o.FrontRightPivotMomentNm);
        w.Write(o.IsValid); w.WriteStruct((byte)0); w.WriteStruct((byte)0); w.WriteStruct((byte)0);
        w.Write(o.LateralNm); w.Write(o.VerticalNm); w.Write(o.LongitudinalNm); w.Write(o.SpeedMps);
    }

    private void Save(ref StateWriter w)
    {
        // The vehicle systems come first: the load reads the fuel level to rebuild the mass properties before the pose.
        _systems.Save(ref w);
        w.WriteStruct(_inputs);
        w.Write(_position); w.Write(_velocity); w.Write(_angularVelocity); w.Write(_orientation);
        w.Write(_backfireSnapshotRemaining); w.Write(_tick); w.Write(_simulationTime);
        w.Write(_totalForce); w.Write(_totalMoment);
        w.Write(_chassisContactCount); w.Write(_chassisImpulse);
        w.Write(_chassisAcceleration); w.Write(_chassisAngularAcceleration);
        w.Write(_chassisSoilContact);
        w.WriteArray(_wheelAngularSpeed); w.WriteArray(_wheelAxialSpeeds); w.WriteArray(_suspensionCompression);
        w.WriteArray(_tireSlip); w.WriteArray(_effectiveSlipAngles); w.WriteArray(_effectiveSlipRates); w.WriteArray(_effectiveSlips);
        w.WriteArray(_tireSaturation); w.WriteArray(_staticDeflections); w.WriteArray(_tireDeformations); w.WriteArray(_wheelTelemetry);
        w.WriteArray(_sinkageMeters); w.WriteArray(_soilResistanceNewtons);
        w.WriteArray(_brakeDiscTempC); w.WriteArray(_tireTempC);
        w.WriteArray(_wheelSpinAngle); w.WriteArray(_wheelSpinDelta); w.WriteArray(_flatSpotDeficit);
        w.WriteArray(_wheelRoad); w.WriteStruct(_sampledRoad);
        w.WriteStruct(_bodyResponse);
        // Rewritten at the start of every step, but read by the readout and the hub drawing between two steps.
        w.WriteArray(_kinematicWheels); w.Write(_rackMeters);
        w.WriteArray(_previousPivotAngle); w.WriteArray(_treadTwist);
        w.WriteNullable(_wheelSteeringAngles); w.WriteNullable(_wheelCamberAngles); WriteSteeringOutput(ref w);
        w.Write(_dashboardGear); w.Write(_absLatch); w.Write(_tcLatch); w.Write(_limiterLatch);
        _tireSpatial.Save(ref w);
        _tireFlatSpot.Save(ref w);
        TireEmission.Save(ref w);
        _tireContamination.Save(ref w);
        _aerodynamics.Save(ref w);
        _powertrain.Save(ref w);
        _aids.Save(ref w);
        w.Write(_pendingLinearVelocity); w.Write(_pendingAngularVelocity);
        if (_damage is not null)
        {
            _damage.Save(ref w);
            // Full mode: the crushed copy of the collision spheres (moved by the crush, rebuilt only at the end of a step).
            if (_crushedSpheres is not null) w.WriteArray(_crushedSpheres);
        }
        _modelState?.Save(ref w);
    }

    private void Load(ref StateReader r)
    {
        _systems.Load(ref r);
        RebuildMassProperties(_systems.AppliedFuelKg);
        _inputs = r.ReadStruct<DriverInputs>();
        _position = r.ReadVector3(); _velocity = r.ReadVector3(); _angularVelocity = r.ReadVector3(); _orientation = r.ReadQuaternion();
        _backfireSnapshotRemaining = r.ReadSingle(); _tick = r.ReadInt64(); _simulationTime = r.ReadDouble();
        _totalForce = r.ReadVector3(); _totalMoment = r.ReadVector3();
        _chassisContactCount = r.ReadInt32(); _chassisImpulse = r.ReadVector3();
        _chassisAcceleration = r.ReadVector3(); _chassisAngularAcceleration = r.ReadVector3();
        _chassisSoilContact = r.ReadBoolean();
        r.ReadArray(_wheelAngularSpeed); r.ReadArray(_wheelAxialSpeeds); r.ReadArray(_suspensionCompression);
        r.ReadArray(_tireSlip); r.ReadArray(_effectiveSlipAngles); r.ReadArray(_effectiveSlipRates); r.ReadArray(_effectiveSlips);
        r.ReadArray(_tireSaturation); r.ReadArray(_staticDeflections); r.ReadArray(_tireDeformations); r.ReadArray(_wheelTelemetry);
        r.ReadArray(_sinkageMeters); r.ReadArray(_soilResistanceNewtons);
        r.ReadArray(_brakeDiscTempC); r.ReadArray(_tireTempC);
        r.ReadArray(_wheelSpinAngle); r.ReadArray(_wheelSpinDelta); r.ReadArray(_flatSpotDeficit);
        r.ReadArray(_wheelRoad); _sampledRoad = r.ReadStruct<RoadProjection>();
        _bodyResponse = r.ReadStruct<BodyResponse>();
        r.ReadArray(_kinematicWheels); _rackMeters = r.ReadSingle();
        r.ReadArray(_previousPivotAngle); r.ReadArray(_treadTwist);
        _wheelSteeringAngles = r.ReadNullable<Vector4>(); _wheelCamberAngles = r.ReadNullable<Vector4>();
        _steeringOutput = r.ReadNullable<ForceFeedbackOutput>();
        _dashboardGear = r.ReadInt32(); _absLatch = r.ReadSingle(); _tcLatch = r.ReadSingle(); _limiterLatch = r.ReadSingle();
        _tireSpatial.Load(ref r);
        _tireFlatSpot.Load(ref r);
        TireEmission.Load(ref r);
        _tireContamination.Load(ref r);
        _aerodynamics.Load(ref r);
        _powertrain.Load(ref r);
        _aids.Load(ref r);
        _pendingLinearVelocity = r.ReadVector3(); _pendingAngularVelocity = r.ReadVector3();
        _hasPendingContact = _pendingLinearVelocity != Vector3.Zero || _pendingAngularVelocity != Vector3.Zero;
        if (_damage is not null)
        {
            _damage.Load(ref r);
            if (_crushedSpheres is not null) r.ReadArray(_crushedSpheres);
        }
        _modelState?.Load(ref r);
    }

    /// <summary>
    /// Puts the mass properties (<c>_specs</c>, <c>_chassis</c>, wheel offsets, aerodynamic arms) back to what they were at the saved fuel
    /// level, by the path of the steps: the starting values, then <see cref="ApplyFuelMass"/> when the level moved. The position and the
    /// velocity that <see cref="ApplyFuelMass"/> shifts are overwritten by the load afterwards.
    /// </summary>
    private void RebuildMassProperties(float appliedFuelKg)
    {
        if (_specs.FuelTank is null && _startSpecs.FuelTank is null) return;
        _specs = _startSpecs;
        _chassis = _startChassis;
        Array.Copy(_startWheelOffsets, _localWheelOffsets, _startWheelOffsets.Length);
        if (_specs.Fuel is not null && _specs.FuelTank is not null && appliedFuelKg != _specs.FuelLoadKg) ApplyFuelMass(appliedFuelKg);
        else RefreshMassDependentCaches();
        _systems.SetAppliedFuelKg(appliedFuelKg);
    }
}
