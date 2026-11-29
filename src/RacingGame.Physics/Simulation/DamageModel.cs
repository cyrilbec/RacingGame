using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Simulation;

/// <summary>
/// Energy and crush of each body zone (plan 14, docs/degats.md). The solver records, per chassis contact, the zone, the
/// impulses and the energy it dissipated during the step; <see cref="EndStep"/> then groups the contacts of a zone into
/// events and cumulates the permanent crush. The state is published, never read back by the solver in this prompt.
/// </summary>
internal sealed class DamageModel
{
    private const int Zones = DamageZoneValues.Length;
    private const float ImpulseWindowSeconds = .1f;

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
    // Wheels (prompt 04): impulse of the corner contacts of the step and of the current event of each wheel.
    private readonly DamageWheelSpecs _wheelSpecs;
    private readonly float[] _stepWheelImpulse = new float[4];
    private readonly float[] _stepWheelLateral = new float[4];
    private readonly float[] _wheelEventImpulse = new float[4];
    private readonly float[] _wheelEventLateral = new float[4];
    private readonly float[] _wheelEventApplied = new float[4];
    private readonly float[] _wheelSinceContact = new float[4];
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
        Array.Clear(_wheelEventActive);
        BeginStep();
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
    public void EndStep(float dt, ReadOnlySpan<float> tireLoadsN = default)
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
        BeginStep();
    }

    /// <summary>
    /// Wheels hit by an event: the impulse of the corner contacts, plus the tyre load above <c>bendLoadN</c> (integrated over the step),
    /// bends toe, camber and rack in proportion to the excess over <c>bendImpulseNs</c>; the sign follows the lateral impulse
    /// (pushed inward = toe-in). Past <c>breakImpulseNs</c> or <c>breakLoadN</c> the wheel breaks. A tyre load past the leak
    /// thresholds sets a permanent leak rate.
    /// </summary>
    private void UpdateWheels(float dt, ReadOnlySpan<float> loads)
    {
        DamageWheelSpecs law = _wheelSpecs;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float load = wheel < loads.Length ? loads[wheel] : 0f;
            float loadImpulse = MathF.Max(0f, load - law.BendLoadN) * dt;
            float side = (wheel & 1) == 0 ? 1f : -1f;
            if (load >= law.BurstLoadN) Component(ref _state.TireLeakBarPerSecond, wheel) = MathF.Max(Component(ref _state.TireLeakBarPerSecond, wheel), law.BurstBarPerSecond);
            else if (load >= law.SlowLeakLoadN) Component(ref _state.TireLeakBarPerSecond, wheel) = MathF.Max(Component(ref _state.TireLeakBarPerSecond, wheel), law.SlowLeakBarPerSecond);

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
