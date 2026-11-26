namespace RacingGame.Session.Driving;

/// <summary>Automatic driving with one digital brake/reverse action.</summary>
internal sealed class LegacyKeyboardReverse
{
    private const int ReverseHoldSteps = 88;
    private int _holdSteps;

    public void Reset() => _holdSteps = 0;

    public (float Throttle, float Brake) Apply(long step, in DriverObservation observation,
        DriverTransmission transmission, float throttle, float brake, bool down)
    {
        float speed = observation.ForwardSpeedMps;
        if (down)
        {
            _holdSteps = Math.Min(_holdSteps + 1, ReverseHoldSteps);
            if (speed > 0.7f)
            {
                if (transmission.HasShiftSchedule)
                    transmission.ApplyAutomaticShift(step, in observation, 0f);
                return (0f, Math.Clamp((speed - 0.15f) * 1.5f, 0f, 1f));
            }
            if (transmission.Gear == -1) return (0.72f, 0f);
            if (MathF.Abs(speed) < 0.75f && _holdSteps == ReverseHoldSteps)
                transmission.RequestGear(step, -1);
            return (0f, speed < -0.6f ? 1f : 0.35f);
        }

        Reset();
        if (transmission.Gear >= 0)
        {
            transmission.ApplyAutomaticShift(step, in observation, throttle);
            return (throttle, brake);
        }
        if (throttle > 0f)
        {
            if (speed < -0.5f) return (0f, 1f);
            transmission.RequestGear(step, 1);
            return (throttle, brake);
        }
        if (MathF.Abs(speed) < 0.35f) transmission.RequestGear(step, 1);
        return (0f, brake);
    }
}
