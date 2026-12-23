using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>
/// The mobile objects and the tire barriers are one state shared by every car (format 9 of the hybrid replay). The replay has no other car: what they did to those two states is
/// recorded where it changes them, and written back at the same place of the step. Without a recorder or a hybrid replay nothing here runs.
/// </summary>
public sealed partial class PhysicsSession
{
    private int _replayMobile, _replayBarrier;

    // The player first, then the other cars; recording keeps the bodies the others touched, replay writes them back, then the single update of the world.
    private void AdvanceMobileObjects(MobileObjectWorld mobiles, long step)
    {
        mobiles.ContactCar(solver as IChassisCollisionBody);
        mobiles.NoteOtherCars = _hybrid is not null && _world.Count > 0;
        for (int i = 0; i < _world.Count; i++) mobiles.ContactCar(_world.Body(i));
        mobiles.NoteOtherCars = false;
        if (_hybrid is { } recorder) mobiles.DrainTouched(recorder, step);
        else if (_hybridReplay is { } data) WriteRecordedMobiles(mobiles, data.Mobiles, step);
        mobiles.Advance();
    }

    private void WriteRecordedMobiles(MobileObjectWorld mobiles, HybridMobileEntry[] entries, long step)
    {
        while (_replayMobile < entries.Length && entries[_replayMobile].Step <= step)
        {
            ref readonly HybridMobileEntry e = ref entries[_replayMobile++];
            if (e.Step == step) mobiles.WriteTouched(e.Index, e.Velocity, e.AngularVelocity, e.NormalImpulse);
        }
    }

    private bool HasOtherTireContact(int count)
    {
        IChassisCollisionBody? player = solver as IChassisCollisionBody;
        for (int c = 0; c < count; c++)
            if (!ReferenceEquals(_tireContacts[c].Body, player)) return true;
        return false;
    }

    // After the impulse of a barrier was applied: the supports kept are the first <paramref name="active"/> contacts; the player is one of them or not.
    private void RecordTireBarrier(int barrier, int active, Vector3 impulse)
    {
        IChassisCollisionBody? player = solver as IChassisCollisionBody;
        bool has = false;
        Vector3 point = default;
        for (int c = 0; c < active && player is not null; c++)
            if (ReferenceEquals(_tireContacts[c].Body, player)) { has = true; point = _tireContacts[c].Point; break; }
        float peak = _tirePeak.Length > 0 && _tireBarriers[barrier].UnloadEnergyFraction > 0 ? _tirePeak[barrier] : 0;
        _hybrid?.TireBarrierRecorded(_tick + 1, barrier, _tireCompression[barrier], peak, has, point, has ? impulse : default);
    }

    private void SkipStaleBarrierEntries(long step)
    {
        HybridBarrierEntry[] entries = _hybridReplay!.Barriers;
        while (_replayBarrier < entries.Length && entries[_replayBarrier].Step < step) _replayBarrier++;
    }

    // Replay: the barrier the recording resolved with another car at this step takes its outcome (compression, peak, impulse of the player) instead of being resolved.
    private bool ReplayTireBarrier(int barrier)
    {
        HybridBarrierEntry[] entries = _hybridReplay!.Barriers;
        long step = _tick + 1;
        while (_replayBarrier < entries.Length && entries[_replayBarrier].Step == step && entries[_replayBarrier].Index < barrier) _replayBarrier++;
        if (_replayBarrier >= entries.Length) return false;
        ref readonly HybridBarrierEntry e = ref entries[_replayBarrier];
        if (e.Step != step || e.Index != barrier) return false;
        _replayBarrier++;
        _tireCompression[barrier] = e.Compression;
        if (_tirePeak.Length > 0 && _tireBarriers[barrier].UnloadEnergyFraction > 0) _tirePeak[barrier] = e.Peak;
        if (e.HasPlayerImpulse && solver is IChassisCollisionBody player) player.ApplyContactImpulse(e.Point, e.Impulse);
        return true;
    }
}
