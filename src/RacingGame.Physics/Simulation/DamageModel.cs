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
    private DamageState _state = DamageState.Intact;

    public DamageModel(DamageSpecs specs)
    {
        _specs = specs;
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
        BeginStep();
    }

    /// <summary>Clears the contacts recorded by the previous step.</summary>
    public void BeginStep()
    {
        Array.Clear(_stepEnergyJ);
        Array.Clear(_stepNormalImpulse);
        Array.Clear(_stepTangentImpulse);
    }

    /// <summary>Records one chassis contact: its zone, its impulses (N·s) and the energy (J) it dissipated.</summary>
    public void Record(DamageZone zone, float normalImpulse, float tangentImpulse, double energyJ)
    {
        int index = (int)zone;
        _stepNormalImpulse[index] += normalImpulse;
        _stepTangentImpulse[index] += tangentImpulse;
        _stepEnergyJ[index] += energyJ;
    }

    /// <summary>
    /// Folds the contacts of the step into the events and the crush. Contacts of a zone closer than
    /// <see cref="DamageSpecs.EventGapSeconds"/> belong to one event, whose crush is
    /// <c>max(0, E − elastic) / plateau</c>, cumulated and bounded by the zone maximum.
    /// </summary>
    public void EndStep(float dt)
    {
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
}
