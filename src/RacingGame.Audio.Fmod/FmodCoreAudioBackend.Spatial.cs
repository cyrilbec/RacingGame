using System.Numerics;

namespace RacingGame.Audio.Fmod;

/// <summary>Distance et panoramique des sources du générateur Core vues de l'auditeur.</summary>
public sealed unsafe partial class FmodCoreAudioBackend
{
    private float DistanceGain(Vector3 source, Vector3 listener) => SpatialModel.DistanceGain(source, listener, _profile);

    private static float Pan(Vector3 source, Vector3 listener, Vector3 right) => SpatialModel.Pan(source, listener, right);

    private static Vector3 NormalizeOr(Vector3 value, Vector3 fallback)
    {
        float length = value.Length();
        return float.IsFinite(length) && length > 1e-4f ? value / length : fallback;
    }

    private static float FiniteClamp(float value, float min, float max) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : min;
}
