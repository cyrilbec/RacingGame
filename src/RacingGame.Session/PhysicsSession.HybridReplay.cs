using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>
/// Replay of a race against other cars (format 7): the player is simulated again from its commands, the other cars come from the recorded states
/// (<see cref="ReplayRaceConnection"/>, interpolated at each step). What the others did to the player is injected at the recorded steps instead of
/// being resolved: the waiting contact, the cells of the track they wrote and the wake the player was in. Nothing runs without a hybrid replay.
/// </summary>
public sealed partial class PhysicsSession
{
    private HybridReplayData? _hybridReplay;
    private int _replayContact, _replayEffect, _replayWake;
    private AeroWake _replayWakeNow = AeroWake.CleanAir;

    /// <summary>True when the session replays a recorded race against other cars.</summary>
    public bool IsHybridReplay => _hybridReplay is not null;

    /// <summary>Replays <paramref name="data"/>: call after <see cref="ConfigureRace"/> with a <see cref="ReplayRaceConnection"/>, before the loop runs.</summary>
    public void ConfigureHybridReplay(HybridReplayData data)
    {
        if (_connection is not ReplayRaceConnection || _remote is null)
            throw new InvalidOperationException("A hybrid replay needs ConfigureRace with a ReplayRaceConnection.");
        _hybridReplay = data ?? throw new ArgumentNullException(nameof(data));
        ConfigureCorrectionReplay(data.Corrections);
        _playerSimulator = solver as VehicleSimulator;
        _remote.ReplayMode = true;
        RestartHybridReplay();
    }

    private void RestartHybridReplay()
    {
        _replayContact = _replayEffect = _replayWake = _replayMobile = _replayBarrier = 0;
        _replayWakeNow = AeroWake.CleanAir;
    }

    // At a reset: the cars come back to the start of the recording (descriptions and the first two samples), published at their first pose.
    private void ResetHybridReplayCars()
    {
        RestartHybridReplay();
        _remote!.ResetReplay();
        ((ReplayRaceConnection)_connection!).Rewind();
        _connection!.Drain(0, _remote);
        _remote.InterpolateTo(0);
    }

    // Start of the step, after the delivery of the states: the others at this step, then what they wrote on the track and the wake the player is in.
    private void BeginHybridReplayStep(long step)
    {
        HybridReplayData data = _hybridReplay!;
        _remote!.InterpolateTo(step);
        HybridEffectEntry[] effects = data.Effects;
        while (_replayEffect < effects.Length && effects[_replayEffect].Step <= step)
        {
            HybridEffectEntry entry = effects[_replayEffect++];
            _trackWater?.WriteCells(entry.WaterCells, entry.Water);
            _trackRubber?.WriteCells(entry.RubberCells, entry.Rubber);
        }
        HybridWakeEntry[] wakes = data.Wakes;
        while (_replayWake < wakes.Length && wakes[_replayWake].Step <= step) _replayWakeNow = wakes[_replayWake++].Wake;
    }

    // End of the step: the contact the recording left waiting for the player replaces the resolution against the ghosts.
    private void EndHybridReplayStep(long step)
    {
        HybridContactEntry[] contacts = _hybridReplay!.Contacts;
        while (_replayContact < contacts.Length && contacts[_replayContact].Step <= step)
        {
            PendingContactState state = contacts[_replayContact++].State;
            _playerSimulator?.WritePendingContact(in state);
        }
    }
}
