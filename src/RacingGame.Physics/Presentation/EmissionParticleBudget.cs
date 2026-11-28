namespace RacingGame.Physics.Presentation;

/// <summary>
/// Converts one cumulative emitted-mass counter (kg, since the last reset) into a whole number of particles per presented
/// frame. The mass is the difference between two images, so the result depends neither on the display rate nor on skipped
/// publications. A counter that decreases, or a first reading, only sets the reference and emits nothing.
/// </summary>
public sealed class EmissionParticleBudget
{
    /// <summary>Most particles one emitter may spawn in one frame; the excess is dropped, not carried over.</summary>
    public const int MaxPerFrame = 48;

    private double _reference;
    private double _remainderKg;
    private bool _hasReference;

    /// <summary>Forgets the reference and the remainder (new attempt): the next reading emits nothing.</summary>
    public void Reset()
    {
        _reference = 0.0;
        _remainderKg = 0.0;
        _hasReference = false;
    }

    /// <summary>Particles to spawn for this reading of the counter, at <paramref name="particleMassKg"/> per particle.</summary>
    public int Take(double counterKg, double particleMassKg, int maxParticles = MaxPerFrame)
    {
        if (!double.IsFinite(counterKg)) return 0;
        if (!_hasReference || counterKg < _reference)
        {
            _reference = counterKg;
            _remainderKg = 0.0;
            _hasReference = true;
            return 0;
        }
        _remainderKg += counterKg - _reference;
        _reference = counterKg;
        if (!(particleMassKg > 0.0))
        {
            _remainderKg = 0.0;
            return 0;
        }
        double whole = Math.Floor(_remainderKg / particleMassKg);
        _remainderKg -= whole * particleMassKg;
        return (int)Math.Min(whole, Math.Max(maxParticles, 0));
    }
}
