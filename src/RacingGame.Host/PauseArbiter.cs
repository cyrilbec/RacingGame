using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>Raisons de pause de la boucle temps réel (contrat-frontiere.md, « Pause »).</summary>
internal enum PauseReason { Editing = 0, Replay = 1, User = 2, Countdown = 3 }

/// <summary>
/// Seul appelant de <see cref="RealtimePhysicsLoop.SetPaused"/> : la boucle est en pause tant qu'au moins une raison est levée.
/// </summary>
internal sealed class PauseArbiter
{
    private readonly RealtimePhysicsLoop _loop;
    private readonly bool[] _raised = new bool[4];

    public PauseArbiter(RealtimePhysicsLoop loop) => _loop = loop;

    public bool IsRaised(PauseReason reason) => _raised[(int)reason];

    public bool AnyRaised => _raised[0] || _raised[1] || _raised[2] || _raised[3];

    public void Set(PauseReason reason, bool raised)
    {
        _raised[(int)reason] = raised;
        bool wanted = AnyRaised;
        if (_loop.IsPaused != wanted) _loop.SetPaused(wanted);
    }
}
