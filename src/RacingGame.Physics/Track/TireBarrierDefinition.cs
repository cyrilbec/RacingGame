using System.Numerics;

namespace RacingGame.Physics.Track;

/// <summary>Fixed, unbreakable segment. ISO 8855, SI; normal points towards the road.</summary>
public sealed class TireBarrierDefinition
{
    public string Id { get; }
    public Vector3 FaceMeters { get; }
    public Vector3 Normal { get; }
    public Vector3 Up { get; }
    public Vector3 Tangent { get; }
    public float HalfWidthMeters { get; }
    public float HalfHeightMeters { get; }
    public float StrokeMeters { get; }
    public float CompressionNsPerM { get; }
    public float ReturnNsPerM { get; }
    public float RecoverySeconds { get; }
    /// <summary>Fraction (0 &lt; η ≤ 0,5) of the loading energy given back on a full unloading; 0 = legacy path, no hysteresis.</summary>
    public float UnloadEnergyFraction { get; }
    private readonly float[] _fractions, _forces;
    public string[] VisualBindings { get; }
    public Vector3 ClipCenterMeters { get; init; }
    public Vector3 ClipHalfSizeMeters { get; init; }
    public float VisualDepthMeters { get; init; }

    public TireBarrierDefinition(string id, Vector3 faceMeters, Vector3 normal, Vector3 up,
        float halfWidthMeters, float halfHeightMeters, float strokeMeters, float[] fractions, float[] forcesNewtons,
        float compressionNsPerM, float returnNsPerM, float recoverySeconds, string[]? visualBindings = null,
        float unloadEnergyFraction = 0)
    {
        if (unloadEnergyFraction != 0 && !(unloadEnergyFraction > 0 && unloadEnergyFraction <= .5f))
            throw new InvalidDataException("Tire barrier unloadEnergyFraction must be in (0, 0.5].");
        static bool Positive(float x) => float.IsFinite(x) && x > 0;
        static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        if (string.IsNullOrWhiteSpace(id) || !Finite(faceMeters) || !Finite(normal) || !Finite(up)
            || MathF.Abs(normal.LengthSquared() - 1) > .001f || MathF.Abs(up.LengthSquared() - 1) > .001f
            || MathF.Abs(Vector3.Dot(normal, up)) > .001f || !Positive(halfWidthMeters) || !Positive(halfHeightMeters)
            || !Positive(strokeMeters) || !Positive(compressionNsPerM) || !Positive(returnNsPerM) || !Positive(recoverySeconds)
            || fractions.Length < 2 || fractions.Length != forcesNewtons.Length
            || fractions[0] != 0 || forcesNewtons[0] != 0 || fractions[^1] != 1)
            throw new InvalidDataException("Invalid tire barrier geometry or response profile.");
        for (int i = 1; i < fractions.Length; i++)
            if (!float.IsFinite(fractions[i]) || fractions[i] <= fractions[i - 1]
                || !Positive(forcesNewtons[i]) || forcesNewtons[i] <= forcesNewtons[i - 1])
                throw new InvalidDataException("Tire barrier force/course must be finite and strictly increasing.");
        Id = id; FaceMeters = faceMeters; Normal = Vector3.Normalize(normal); Up = Vector3.Normalize(up);
        Tangent = Vector3.Cross(Up, Normal); HalfWidthMeters = halfWidthMeters; HalfHeightMeters = halfHeightMeters;
        StrokeMeters = strokeMeters; CompressionNsPerM = compressionNsPerM; ReturnNsPerM = returnNsPerM;
        RecoverySeconds = recoverySeconds; _fractions = (float[])fractions.Clone(); _forces = (float[])forcesNewtons.Clone();
        VisualBindings = visualBindings is null ? [] : (string[])visualBindings.Clone();
        UnloadEnergyFraction = unloadEnergyFraction;
    }

    public float ForceNewtons(float compressionMeters)
    {
        float x = Math.Clamp(compressionMeters / StrokeMeters, 0, 1);
        for (int i = 1; i < _fractions.Length; i++)
            if (x <= _fractions[i]) return float.Lerp(_forces[i - 1], _forces[i],
                (x - _fractions[i - 1]) / (_fractions[i] - _fractions[i - 1]));
        return _forces[^1];
    }

    /// <summary>Elastic energy (J), exact integral of the piecewise linear force/course.</summary>
    public float EnergyJoules(float compressionMeters)
    {
        float x = Math.Clamp(compressionMeters / StrokeMeters, 0, 1), energy = 0;
        for (int i = 1; i < _fractions.Length; i++)
        {
            float end = MathF.Min(x, _fractions[i]);
            if (end <= _fractions[i - 1]) break;
            float force = float.Lerp(_forces[i - 1], _forces[i], (end - _fractions[i - 1]) / (_fractions[i] - _fractions[i - 1]));
            energy += .5f * (_forces[i - 1] + force) * (end - _fractions[i - 1]) * StrokeMeters;
        }
        return energy;
    }

    public float AverageForceNewtons(float fromMeters, float toMeters) => MathF.Abs(toMeters - fromMeters) < 1e-5f
        ? ForceNewtons((fromMeters + toMeters) * .5f)
        : (EnergyJoules(toMeters) - EnergyJoules(fromMeters)) / (toMeters - fromMeters);

    /// <summary>Residual compression (m) where the unloading line reaches zero force after a peak (η &gt; 0).</summary>
    public float ResidualMeters(float peakMeters)
    {
        float force = ForceNewtons(peakMeters);
        if (!(force > 0)) return 0;
        return Math.Clamp(peakMeters - 2 * UnloadEnergyFraction * EnergyJoules(peakMeters) / force, 0, peakMeters);
    }

    /// <summary>Static force (N) at a compression for a given peak of the cycle: load curve at or above the peak, unloading line below.</summary>
    public float HysteresisForceNewtons(float compressionMeters, float peakMeters)
    {
        if (compressionMeters >= peakMeters) return ForceNewtons(compressionMeters);
        float residual = ResidualMeters(peakMeters), span = peakMeters - residual;
        if (span < 1e-6f) return 0;
        return ForceNewtons(peakMeters) * MathF.Max(0, (compressionMeters - residual) / span);
    }

    /// <summary>Mean static force over [start, end] with hysteresis: exact integral of the unloading line below the peak, of the load curve above.</summary>
    public float HysteresisAverageForceNewtons(float start, float end, float peak)
    {
        if (MathF.Abs(end - start) < 1e-5f) return HysteresisForceNewtons((start + end) * .5f, peak);
        float low = MathF.Min(start, end), high = MathF.Max(start, end), work = 0;
        if (low < peak)
        {
            float top = MathF.Min(high, peak), residual = ResidualMeters(peak), span = peak - residual;
            float from = MathF.Max(low, residual);
            if (span >= 1e-6f && top > from)
            {
                float slope = ForceNewtons(peak) / span;
                work += .5f * slope * ((top - residual) * (top - residual) - (from - residual) * (from - residual));
            }
        }
        if (high > peak) work += EnergyJoules(high) - EnergyJoules(MathF.Max(low, peak));
        return work / (high - low);
    }
}
