using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Route échantillonnée tous les 2 m (repère ISO) : stations, tangentes, plus proche échantillon.</summary>
public sealed class ReplayTrack
{
    public const float StepMeters = 2f;

    private readonly Vector3[] _centers;

    public ReplayTrack(ReadOnlySpan<Vector3> centers, float lapMeters)
    {
        _centers = centers.ToArray();
        LapMeters = lapMeters;
    }

    public float LengthMeters => _centers.Length > 1 ? (_centers.Length - 1) * StepMeters : 0f;
    public float LapMeters { get; }

    public Vector3 CenterAt(float station)
    {
        int n = _centers.Length;
        if (n == 0) return Vector3.Zero;
        if (n == 1) return _centers[0];
        float f = Math.Clamp(station, 0f, LengthMeters) / StepMeters;
        int i = (int)MathF.Floor(f);
        if (i >= n - 1) return _centers[n - 1];
        return Vector3.Lerp(_centers[i], _centers[i + 1], f - i);
    }

    public Vector3 ForwardAt(float station)
    {
        Vector3 d = CenterAt(station + 2f) - CenterAt(station - 2f);
        d.Z = 0f;
        float length = d.Length();
        return length < 1e-6f ? Vector3.UnitX : d / length;
    }

    public float NearestStation(Vector3 position)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < _centers.Length; i++)
        {
            float distance = Vector3.DistanceSquared(_centers[i], position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return best * StepMeters;
    }

    public float AheadMeters(float from, float to)
    {
        float d = to - from;
        if (LapMeters > 0f) d -= LapMeters * MathF.Floor(d / LapMeters);
        return d;
    }
}
