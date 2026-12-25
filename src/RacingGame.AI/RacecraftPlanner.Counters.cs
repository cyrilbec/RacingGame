using RacingGame.Session.Race;

namespace RacingGame.AI;

/// <summary>Why an attack was given up before the two cars ran side by side.</summary>
internal enum AttackAbort { Braking, Side, Time, Lost, Other }

/// <summary>Why a decision that could have started an attack did not.</summary>
internal enum AttackRefusal { Cooldown, Speed, Range, Braking, Gain, Side }

// Counters of the attacks, for the diagnosis of the races (plan 145): nothing here is read back by a decision.
public sealed partial class RacecraftPlanner
{
    private const int AbortCauses = (int)AttackAbort.Other + 1, RefusalCauses = (int)AttackRefusal.Side + 1;
    private readonly int[] _attacks = new int[RaceView.Capacity];
    private readonly int[] _aborts = new int[RaceView.Capacity * AbortCauses];
    private readonly int[] _refusals = new int[RaceView.Capacity * RefusalCauses];
    // Cause of the end of the attack under way, should this decision end it.
    private AttackAbort _abort;

    internal int TargetId => _target;
    internal int Attacks(int target) => _attacks[target];
    internal int Aborts(int target, AttackAbort cause) => _aborts[target * AbortCauses + (int)cause];
    internal int Refusals(int target, AttackRefusal cause) => _refusals[target * RefusalCauses + (int)cause];

    private void CountModeChange(RacecraftMode mode, int target)
    {
        if (_mode == RacecraftMode.Attack && mode != RacecraftMode.Alongside) _aborts[_target * AbortCauses + (int)_abort]++;
        if (mode == RacecraftMode.Attack) _attacks[target]++;
    }

    private bool Abort(AttackAbort cause)
    {
        _abort = cause;
        return false;
    }

    private bool Refuse(int target, AttackRefusal cause)
    {
        _refusals[target * RefusalCauses + (int)cause]++;
        return false;
    }

    private void ResetCounters()
    {
        Array.Clear(_attacks);
        Array.Clear(_aborts);
        Array.Clear(_refusals);
        _abort = AttackAbort.Other;
    }
}
