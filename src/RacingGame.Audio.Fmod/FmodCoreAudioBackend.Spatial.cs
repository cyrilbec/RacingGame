using System.Numerics;

namespace RacingGame.Audio.Fmod;

/// <summary>Distance et panoramique des sources du générateur Core vues de l'auditeur.</summary>
public sealed unsafe partial class FmodCoreAudioBackend
{
    private float DistanceGain(Vector3 source, Vector3 listener)
    {
        Vector3 delta = source - listener;
        float distance = delta.Length();
        if (!float.IsFinite(distance)) return 0f;
        float min = Math.Max(0.1f, FiniteClamp(_profile.MinDistanceMeters, 0.1f, 100f));
        float max = Math.Max(min + 0.1f, FiniteClamp(_profile.MaxDistanceMeters, min + 0.1f, 10000f));
        if (distance >= max) return 0f;
        return distance <= min ? 1f : min / distance * Math.Clamp((max - distance) / (max - min), 0f, 1f);
    }

    private static float Pan(Vector3 source, Vector3 listener, Vector3 right)
    {
        Vector3 direction = source - listener;
        float length = direction.Length();
        return float.IsFinite(length) && length > 1e-4f ? Math.Clamp(Vector3.Dot(direction / length, right), -1f, 1f) : 0f;
    }

    private static Vector3 NormalizeOr(Vector3 value, Vector3 fallback)
    {
        float length = value.Length();
        return float.IsFinite(length) && length > 1e-4f ? value / length : fallback;
    }

    private static float FiniteClamp(float value, float min, float max) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : min;
}
