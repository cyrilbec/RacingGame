using RacingGame.Physics.Configuration;

namespace RacingGame.Audio;

/// <summary>
/// Exhaust pops of <c>audio.backfire</c>: a burst after a lift-off or an upshift at high rpm, for cars whose simulation has no
/// anti-lag. Sound only: the physics and the flames of the clients are not concerned. No allocation, fixed seed.
/// </summary>
public sealed class BackfireScheduler(VehicleBackfireConfiguration settings, AudioProfile profile)
{
    private const float Released = .05f;
    private int _pending;
    private float _wait, _held;
    private uint _seed = 0x9E3779B9u;

    public void Reset()
    {
        _pending = 0;
        _wait = _held = 0f;
        _seed = 0x9E3779B9u;
    }

    /// <summary>One pop on an upshift with the pedal kept down at high rpm.</summary>
    public void Upshift(in AudioVehicleState v)
    {
        if (v.PedalThrottle01 >= settings.MinThrottle && High(in v)) Arm(1);
    }

    /// <summary>True when a pop is due this frame; at most one per frame.</summary>
    public bool Step(in AudioVehicleState v, float dt, out float strength)
    {
        strength = 0f;
        float elapsed = float.IsFinite(dt) ? Math.Clamp(dt, 0f, .25f) : 0f;
        if (v.PedalThrottle01 >= settings.MinThrottle) { _held = .25f; if (_pending > 1) _pending = 0; }
        else if (v.PedalThrottle01 <= Released)
        {
            // The pedal takes a few frames to travel: a lift counts if it was down a quarter of a second ago.
            if (_held > 0f && High(in v)) { Arm(settings.Pops); _held = 0f; }
        }
        _held = Math.Max(0f, _held - elapsed);
        if (_pending == 0) return false;
        _wait -= elapsed;
        if (_wait > 0f) return false;
        _pending--;
        _wait = settings.IntervalSeconds * (.6f + .8f * Next());
        strength = .5f + .5f * Next();
        return true;
    }

    private bool High(in AudioVehicleState v) => (!v.EngineRunningAvailable || v.EngineRunning) && v.Rpm >= settings.MinRpmFraction * profile.RedlineRpm;

    private void Arm(int pops)
    {
        _pending = Math.Max(_pending, pops);
        _wait = settings.IntervalSeconds * .5f;
    }

    private float Next()
    {
        _seed ^= _seed << 13;
        _seed ^= _seed >> 17;
        _seed ^= _seed << 5;
        return (_seed & 0xffffff) / 16777216f;
    }
}
