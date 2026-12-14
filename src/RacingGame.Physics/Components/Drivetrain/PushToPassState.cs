using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>
/// Push-to-pass quota (plan 112, contrat moteur). Remaining quota <see cref="RemainingSeconds"/> in seconds (double), <see cref="Active"/>
/// and the reactivation delay <see cref="CooldownSeconds"/>. <see cref="Update"/> receives the rising edge of the button, not its level.
/// </summary>
internal sealed class PushToPassState(double totalSeconds, double maximumActivationSeconds, double cooldownSeconds)
{
    private readonly double _totalSeconds = totalSeconds;
    private double _activeElapsed;

    public double RemainingSeconds { get; private set; } = totalSeconds;
    public bool Active { get; private set; }
    public double CooldownSeconds { get; private set; }

    public void Reset()
    {
        RemainingSeconds = _totalSeconds;
        Active = false;
        CooldownSeconds = 0d;
        _activeElapsed = 0d;
    }

    /// <summary>One step: handles the button edge, spends the quota while active, then runs the delay down.</summary>
    public void Update(bool pressedEdge, double dt)
    {
        CooldownSeconds = Math.Max(0d, CooldownSeconds - dt);
        if (pressedEdge)
        {
            if (Active) Deactivate();
            else if (RemainingSeconds > 0d && CooldownSeconds <= 0d)
            {
                Active = true;
                _activeElapsed = 0d;
            }
        }
        if (!Active) return;
        RemainingSeconds -= dt;
        _activeElapsed += dt;
        if (RemainingSeconds <= 0d)
        {
            RemainingSeconds = 0d;
            Deactivate();
        }
        else if (maximumActivationSeconds > 0d && _activeElapsed >= maximumActivationSeconds) Deactivate();
    }

    private void Deactivate()
    {
        Active = false;
        CooldownSeconds = cooldownSeconds;
    }

    internal void Save(ref StateWriter w)
    {
        w.Write(RemainingSeconds); w.Write(Active); w.Write(CooldownSeconds); w.Write(_activeElapsed);
    }

    internal void Load(ref StateReader r)
    {
        RemainingSeconds = r.ReadDouble(); Active = r.ReadBoolean(); CooldownSeconds = r.ReadDouble(); _activeElapsed = r.ReadDouble();
    }
}
