using System.Numerics;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Per-frame average of the hood camera support: (pitch, roll, heave) = (Sum - previous Sum) / (Steps - previous Steps).
/// </summary>
internal sealed class HoodMountSampler
{
    private bool _has;
    private long _attempt, _steps;
    private double _pitchSum, _rollSum, _heaveSum;

    /// <summary>Average over the physics steps since the previous call; instantaneous on the first call, a new attempt or non-increasing steps; zero when <paramref name="p"/> is null.</summary>
    public Vector3 Sample(in HoodMountPresentation? p, long attempt)
    {
        if (p is not { } m)
        {
            _has = false;
            return Vector3.Zero;
        }
        Vector3 result;
        if (_has && attempt == _attempt && m.Steps > _steps)
        {
            double n = m.Steps - _steps;
            result = new Vector3((float)((m.PitchSum - _pitchSum) / n), (float)((m.RollSum - _rollSum) / n), (float)((m.HeaveSum - _heaveSum) / n));
        }
        else result = new Vector3(m.PitchRad, m.RollRad, m.HeaveMeters);
        _has = true;
        _attempt = attempt;
        _steps = m.Steps;
        _pitchSum = m.PitchSum;
        _rollSum = m.RollSum;
        _heaveSum = m.HeaveSum;
        return result;
    }
}
