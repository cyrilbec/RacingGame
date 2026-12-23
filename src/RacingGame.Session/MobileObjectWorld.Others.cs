using System.Numerics;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>
/// What the hybrid replay keeps of the contacts of the other cars: the bodies they touched in a step (preallocated, nothing without a recorder) and, at a replay, the
/// state they left those bodies in, written back after the contact of the player and before <see cref="Advance"/>.
/// </summary>
internal sealed partial class MobileObjectWorld
{
    private int[] _touched = [];
    private bool[] _isTouched = [];
    private int _touchedCount;

    /// <summary>True while the contacts of the cars after the player are those of the other cars and a recorder wants to know which bodies they touched.</summary>
    internal bool NoteOtherCars { get; set; }

    private void AllocateTouchedStorage()
    {
        _touched = new int[_bodies.Length];
        _isTouched = new bool[_bodies.Length];
    }

    private void NoteTouched(int i)
    {
        if (_isTouched[i]) return;
        _isTouched[i] = true;
        _touched[_touchedCount++] = i;
    }

    /// <summary>Gives the bodies touched since the last call to <paramref name="recorder"/> (state after the contacts of every car) and forgets them; <paramref name="recorder"/> null only forgets.</summary>
    internal void DrainTouched(HybridReplayRecorder? recorder, long step)
    {
        for (int k = 0; k < _touchedCount; k++)
        {
            int i = _touched[k];
            _isTouched[i] = false;
            ref MobileObjectState s = ref States[i];
            recorder?.MobileTouchedRecorded(step, i, s.VelocityMps, s.AngularVelocityRadPerSec, _normalImpulses[i]);
        }
        _touchedCount = 0;
    }

    /// <summary>
    /// Replay: puts a body in the state the other cars left it in. A contact changes only the velocities, the rest time (zero), the wake state and the normal
    /// impulse of the step; the pose, the force window and the break are read again by <see cref="Advance"/> from this state.
    /// </summary>
    internal void WriteTouched(int index, Vector3 velocity, Vector3 angularVelocity, float normalImpulse)
    {
        if ((uint)index >= (uint)States.Length) return;
        ref MobileObjectState s = ref States[index];
        if (!s.Active) return;
        s.VelocityMps = velocity;
        s.AngularVelocityRadPerSec = angularVelocity;
        s.Sleeping = false;
        s.RestSeconds = 0;
        _normalImpulses[index] = normalImpulse;
        MarkMoved(index);
    }
}
