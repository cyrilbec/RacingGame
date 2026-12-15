using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Systems;

/// <summary>
/// Energy and crush of each body zone (docs/degats.md). The solver records, per chassis contact, the zone, the
/// impulses and the energy it dissipated during the step; <see cref="EndStep"/> then groups the contacts of a zone into
/// events and cumulates the permanent crush.
/// </summary>
internal sealed class DamageModel
{
    private const int Zones = DamageZoneValues.Length;
    private const float ImpulseWindowSeconds = .1f;
    // Time constant of the tyre load seen by the leak thresholds: a shock of impulse J reads J / tau whatever the step, a one-step spike does not.
    private const float LeakLoadFilterSeconds = .01f;

    private readonly DamageSpecs _specs;
    private readonly DamageZoneSpec[] _zoneSpecs = new DamageZoneSpec[Zones];
    // Contacts of the step, folded by zone (preallocated, so nothing is allocated while stepping).
    private readonly double[] _stepEnergyJ = new double[Zones];
    private readonly float[] _stepNormalImpulse = new float[Zones];
    private readonly float[] _stepTangentImpulse = new float[Zones];
    // Event of each zone.
    private readonly double[] _eventEnergyJ = new double[Zones];
    private readonly float[] _eventCrushMeters = new float[Zones];
    private readonly float[] _sinceContactSeconds = new float[Zones];
    private readonly bool[] _eventActive = new bool[Zones];
    private readonly bool[] _eventCounted = new bool[Zones];
    // Wheels: impulse of the corner contacts of the step and of the current event of each wheel.
    private readonly DamageWheelSpecs _wheelSpecs;
    private readonly float[] _stepWheelImpulse = new float[4];
    private readonly float[] _stepWheelLateral = new float[4];
    private readonly float[] _wheelEventImpulse = new float[4];
    private readonly float[] _wheelEventLateral = new float[4];
    private readonly float[] _wheelEventApplied = new float[4];
    private readonly float[] _wheelSinceContact = new float[4];
    private readonly float[] _wheelLeakLoadN = new float[4];
    private readonly bool[] _wheelEventActive = new bool[4];
    private DamageState _state = DamageState.Intact;

    public DamageModel(DamageSpecs specs)
    {
        _specs = specs;
        _wheelSpecs = specs.Wheels;
        for (int zone = 0; zone < Zones; zone++) _zoneSpecs[zone] = specs.Zone((DamageZone)zone);
    }

    /// <summary>State computed at the end of the last step.</summary>
    public ref readonly DamageState State => ref _state;

    /// <summary>Back to the intact vehicle.</summary>
    public void Reset()
    {
        _state = DamageState.Intact;
        Array.Clear(_eventEnergyJ);
        Array.Clear(_eventCrushMeters);
        Array.Clear(_sinceContactSeconds);
        Array.Clear(_eventActive);
        Array.Clear(_eventCounted);
        Array.Clear(_wheelEventImpulse);
        Array.Clear(_wheelEventLateral);
        Array.Clear(_wheelEventApplied);
        Array.Clear(_wheelSinceContact);
        Array.Clear(_wheelLeakLoadN);
        Array.Clear(_wheelEventActive);
        BeginStep();
    }

    // The specs (_specs, _zoneSpecs, _wheelSpecs) are configuration read from the vehicle: not saved. The contacts of the step are saved
    // too, so a state taken in the middle of a step would still load whole.
    internal void Save(ref StateWriter w)
    {
        w.WriteStruct(_state);
        w.WriteArray(_stepEnergyJ); w.WriteArray(_stepNormalImpulse); w.WriteArray(_stepTangentImpulse);
        w.WriteArray(_eventEnergyJ); w.WriteArray(_eventCrushMeters); w.WriteArray(_sinceContactSeconds);
        w.WriteArray(_eventActive); w.WriteArray(_eventCounted);
        w.WriteArray(_stepWheelImpulse); w.WriteArray(_stepWheelLateral); w.WriteArray(_wheelEventImpulse);
        w.WriteArray(_wheelEventLateral); w.WriteArray(_wheelEventApplied); w.WriteArray(_wheelSinceContact); w.WriteArray(_wheelEventActive); w.WriteArray(_wheelLeakLoadN);
    }

    internal void Load(ref StateReader r)
    {
        _state = r.ReadStruct<DamageState>();
        r.ReadArray(_stepEnergyJ); r.ReadArray(_stepNormalImpulse); r.ReadArray(_stepTangentImpulse);
        r.ReadArray(_eventEnergyJ); r.ReadArray(_eventCrushMeters); r.ReadArray(_sinceContactSeconds);
        r.ReadArray(_eventActive); r.ReadArray(_eventCounted);
        r.ReadArray(_stepWheelImpulse); r.ReadArray(_stepWheelLateral); r.ReadArray(_wheelEventImpulse);
        r.ReadArray(_wheelEventLateral); r.ReadArray(_wheelEventApplied); r.ReadArray(_wheelSinceContact); r.ReadArray(_wheelEventActive); r.ReadArray(_wheelLeakLoadN);
    }

    /// <summary>Clears the contacts recorded by the previous step.</summary>
    public void BeginStep()
    {
        Array.Clear(_stepEnergyJ);
        Array.Clear(_stepNormalImpulse);
        Array.Clear(_stepTangentImpulse);
        Array.Clear(_stepWheelImpulse);
        Array.Clear(_stepWheelLateral);
    }

    /// <summary>Records one chassis contact: its zone, its impulses (N·s) and the energy (J) it dissipated.</summary>
    public void Record(DamageZone zone, float normalImpulse, float tangentImpulse, double energyJ,
        Vector3 localImpulse = default, float frontShare = .5f)
    {
        int index = (int)zone;
        _stepNormalImpulse[index] += normalImpulse;
        _stepTangentImpulse[index] += tangentImpulse;
        _stepEnergyJ[index] += energyJ;
        // Corner zones hit their own wheel; a side zone shares the impulse between the two wheels of the side by the X lever arm.
        switch (zone)
        {
            case DamageZone.FrontLeft: AddWheel(0, localImpulse, 1f); break;
            case DamageZone.FrontRight: AddWheel(1, localImpulse, 1f); break;
            case DamageZone.RearLeft: AddWheel(2, localImpulse, 1f); break;
            case DamageZone.RearRight: AddWheel(3, localImpulse, 1f); break;
            case DamageZone.Left: AddWheel(0, localImpulse, frontShare); AddWheel(2, localImpulse, 1f - frontShare); break;
            case DamageZone.Right: AddWheel(1, localImpulse, frontShare); AddWheel(3, localImpulse, 1f - frontShare); break;
        }
    }

    private void AddWheel(int wheel, Vector3 localImpulse, float share)
    {
        _stepWheelImpulse[wheel] += localImpulse.Length() * share;
        _stepWheelLateral[wheel] += localImpulse.Y * share;
    }

    /// <summary>
    /// Folds the contacts of the step into the events and the crush. Contacts of a zone closer than
    /// <see cref="DamageSpecs.EventGapSeconds"/> belong to one event, whose crush is
    /// <c>max(0, E − elastic) / plateau</c>, cumulated and bounded by the zone maximum.
    /// </summary>
    public void EndStep(float dt, ReadOnlySpan<float> tireLoadsN = default, float engineRpm = 0f, float waterC = 0f, float oilC = 0f)
    {
        UpdateWheels(dt, tireLoadsN);
        for (int zone = 0; zone < Zones; zone++)
        {
            bool touched = _stepNormalImpulse[zone] > 0f;
            if (!touched)
            {
                if (_eventActive[zone])
                {
                    _sinceContactSeconds[zone] += dt;
                    if (_sinceContactSeconds[zone] >= _specs.EventGapSeconds) _eventActive[zone] = false;
                }
                continue;
            }

            if (!_eventActive[zone])
            {
                _eventActive[zone] = true;
                _eventCounted[zone] = false;
                _eventEnergyJ[zone] = 0;
                _eventCrushMeters[zone] = 0f;
            }
            _sinceContactSeconds[zone] = 0f;
            _eventEnergyJ[zone] += _stepEnergyJ[zone];
            _state.TotalAbsorbedEnergyJ += (float)_stepEnergyJ[zone];
            _state.LastEventEnergyJ[zone] = (float)_eventEnergyJ[zone];

            DamageZoneSpec law = _zoneSpecs[zone];
            double excess = _eventEnergyJ[zone] - law.ElasticEnergyJ;
            if (excess <= 0) continue;
            if (!_eventCounted[zone])
            {
                _eventCounted[zone] = true;
                _state.EventCount++;
            }
            float target = (float)(excess / law.PlateauForceN);
            float added = target - _eventCrushMeters[zone];
            _eventCrushMeters[zone] = target;
            _state.CrushMeters[zone] = MathF.Min(law.MaxCrushMeters, _state.CrushMeters[zone] + added);
        }
        UpdateAero();
        UpdateCooling(dt);
        UpdateEngine(dt, engineRpm, waterC, oilC);
        BeginStep();
    }

    private float MaxCrush(DamageZone a, DamageZone b, DamageZone c) =>
        MathF.Max(_state.CrushMeters[(int)a], MathF.Max(_state.CrushMeters[(int)b], _state.CrushMeters[(int)c]));

    private float MaxEventEnergy(DamageZone a, DamageZone b, DamageZone c) =>
        MathF.Max(_state.LastEventEnergyJ[(int)a], MathF.Max(_state.LastEventEnergyJ[(int)b], _state.LastEventEnergyJ[(int)c]));

    /// <summary>
    /// Splitter (zones front) and wing (zones rear and roof): the downforce loss grows linearly with the crush up to half of the
    /// detached loss at the crush limit; an event above the detach energy past that crush detaches the part for good, and the loss is
    /// then complete. The drag change follows the wing the same way.
    /// </summary>
    private void UpdateAero()
    {
        DamageAeroSpecs law = _specs.Aero;
        float frontCrush = MaxCrush(DamageZone.Front, DamageZone.FrontLeft, DamageZone.FrontRight);
        float rearCrush = MathF.Max(MaxCrush(DamageZone.RearLeft, DamageZone.Rear, DamageZone.RearRight), _state.CrushMeters[(int)DamageZone.Roof]);
        float rearEnergy = MathF.Max(MaxEventEnergy(DamageZone.RearLeft, DamageZone.Rear, DamageZone.RearRight), _state.LastEventEnergyJ[(int)DamageZone.Roof]);
        if (!_state.SplitterDetached && frontCrush >= law.SplitterCrushMeters &&
            MaxEventEnergy(DamageZone.Front, DamageZone.FrontLeft, DamageZone.FrontRight) > law.SplitterDetachEnergyJ) _state.SplitterDetached = true;
        if (!_state.WingDetached && rearCrush >= law.WingCrushMeters && rearEnergy > law.WingDetachEnergyJ) _state.WingDetached = true;
        float front = _state.SplitterDetached ? 1f : .5f * MathF.Min(1f, frontCrush / law.SplitterCrushMeters);
        float rear = _state.WingDetached ? 1f : .5f * MathF.Min(1f, rearCrush / law.WingCrushMeters);
        _state.FrontDownforceScale = 1f - law.FrontDownforceLossDetached * front;
        _state.RearDownforceScale = 1f - law.RearDownforceLossDetached * rear;
        _state.DragScale = 1f + law.DragChangeDetached * rear;
    }

    /// <summary>Radiator crush closes the air path; past the leak crush the coolant runs out.</summary>
    private void UpdateCooling(float dt)
    {
        DamageCoolingSpecs law = _specs.Cooling;
        float crush = _state.CrushMeters[(int)law.RadiatorZone];
        _state.CoolingEfficiency01 = Math.Clamp(1f - law.EfficiencyLossPerMeter * crush, 0f, 1f);
        if (crush > law.LeakCrushMeters)
            _state.CoolantFraction01 = MathF.Max(0f, _state.CoolantFraction01 - law.CoolantLossPerSecond * dt);
    }

    /// <summary>
    /// Engine damage in [0, 1]: overheat above the water and oil thresholds, (rpm - overrevRpm)^2 * k * dt above the overrev regime.
    /// Past instantFailureRpm or at 1 the engine seizes until the reset.
    /// </summary>
    private void UpdateEngine(float dt, float rpm, float waterC, float oilC)
    {
        if (_state.EngineSeized) return;
        DamageEngineSpecs law = _specs.Engine;
        float heat = MathF.Max(0f, waterC - law.OverheatWaterC) + MathF.Max(0f, oilC - law.OverheatOilC);
        float added = heat * law.OverheatDamagePerCSecond * dt;
        if (rpm > law.OverrevRpm) added += (rpm - law.OverrevRpm) * (rpm - law.OverrevRpm) * law.OverrevDamagePerRpm2Second * dt;
        _state.EngineDamage01 = MathF.Min(1f, _state.EngineDamage01 + added);
        if (rpm >= law.InstantFailureRpm || _state.EngineDamage01 >= 1f)
        {
            _state.EngineDamage01 = 1f;
            _state.EngineSeized = true;
        }
    }

    /// <summary>
    /// Wheels hit by an event: the impulse of the corner contacts, plus the tyre load above <c>bendLoadN</c> (integrated over the step),
    /// bends toe, camber and rack in proportion to the excess over <c>bendImpulseNs</c>; the sign follows the lateral impulse
    /// (pushed inward = toe-in). Past <c>breakImpulseNs</c> or <c>breakLoadN</c> the wheel breaks. A tyre load past the leak
    /// thresholds, filtered with a fixed 10 ms time constant (so the verdict does not depend on the step rate), sets a permanent leak rate.
    /// </summary>
    private void UpdateWheels(float dt, ReadOnlySpan<float> loads)
    {
        DamageWheelSpecs law = _wheelSpecs;
        float leakAlpha = 1f - MathF.Exp(-dt / LeakLoadFilterSeconds);
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float load = wheel < loads.Length ? loads[wheel] : 0f;
            // Exact first-order filter: the leak thresholds read a load that does not depend on the step rate.
            float leakLoad = _wheelLeakLoadN[wheel] += (load - _wheelLeakLoadN[wheel]) * leakAlpha;
            float loadImpulse = MathF.Max(0f, load - law.BendLoadN) * dt;
            float side = (wheel & 1) == 0 ? 1f : -1f;
            if (leakLoad >= law.BurstLoadN) Component(ref _state.TireLeakBarPerSecond, wheel) = MathF.Max(Component(ref _state.TireLeakBarPerSecond, wheel), law.BurstBarPerSecond);
            else if (leakLoad >= law.SlowLeakLoadN) Component(ref _state.TireLeakBarPerSecond, wheel) = MathF.Max(Component(ref _state.TireLeakBarPerSecond, wheel), law.SlowLeakBarPerSecond);

            bool touched = _stepWheelImpulse[wheel] > 0f || loadImpulse > 0f;
            if (!touched)
            {
                if (_wheelEventActive[wheel])
                {
                    _wheelSinceContact[wheel] += dt;
                    if (_wheelSinceContact[wheel] >= _specs.EventGapSeconds) _wheelEventActive[wheel] = false;
                }
                continue;
            }
            if (!_wheelEventActive[wheel])
            {
                _wheelEventActive[wheel] = true;
                _wheelEventImpulse[wheel] = _wheelEventLateral[wheel] = _wheelEventApplied[wheel] = 0f;
            }
            _wheelSinceContact[wheel] = 0f;
            // Leaky sum over ImpulseWindowSeconds: a shock counts in full, a long rub only by its steady push times the window.
            _wheelEventImpulse[wheel] = _wheelEventImpulse[wheel] * MathF.Max(0f, 1f - dt / ImpulseWindowSeconds) + _stepWheelImpulse[wheel] + loadImpulse;
            _wheelEventLateral[wheel] += _stepWheelLateral[wheel];
            if ((_state.BrokenWheelMask & (1 << wheel)) != 0) continue;

            if (_wheelEventImpulse[wheel] >= law.BreakImpulseNs || load >= law.BreakLoadN)
            {
                _state.BrokenWheelMask |= (byte)(1 << wheel);
                Component(ref _state.ToeOffsetRad, wheel) = law.BrokenToeRad;
                Component(ref _state.CamberOffsetRad, wheel) = law.BrokenCamberRad;
                continue;
            }
            float excess = _wheelEventImpulse[wheel] - law.BendImpulseNs;
            if (excess <= 0f) continue;
            float added = excess - _wheelEventApplied[wheel];
            if (added <= 0f) continue;
            _wheelEventApplied[wheel] = excess;
            float inward = _wheelEventLateral[wheel] * side > 0f ? -1f : 1f;
            Component(ref _state.ToeOffsetRad, wheel) += law.ToePerNsRad * added * inward;
            Component(ref _state.CamberOffsetRad, wheel) -= law.CamberPerNsRad * added * inward;
            if (wheel < 2)
                _state.RackOffsetRad = Math.Clamp(_state.RackOffsetRad - side * law.RackOffsetPerNsRad * added * inward,
                    -law.MaxRackOffsetRad, law.MaxRackOffsetRad);
        }
    }

    private static ref float Component(ref Vector4 value, int index) => ref Unsafe.Add(ref value.X, index);
}
