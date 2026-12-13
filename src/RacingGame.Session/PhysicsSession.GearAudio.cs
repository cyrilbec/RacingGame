using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    /// <summary>
    /// One gear sound per shift: a gearbox that opens to neutral during the shift is announced when it leaves the old gear, with the
    /// direction of the requested gear.
    /// </summary>
    private void AnnounceGearShift(int from, int to, PhysicsTelemetry? telemetry)
    {
        if (from == 0 && _shiftAnnounced) { _shiftAnnounced = false; return; }
        int target = to;
        _shiftAnnounced = false;
        if (to == 0 && telemetry is { } t && t.GearChange.Phase != GearShiftPhase.Idle && t.GearChange.RequestedGear != 0)
        {
            target = t.GearChange.RequestedGear;
            _shiftAnnounced = true;
        }
        _audioEvents.TryWrite(new SimulationAudioEvent(Attempt, _tick, SimulationAudioEventKind.GearShift, 1f) { Downshift = target < from });
    }
}
