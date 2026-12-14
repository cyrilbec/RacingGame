using System.Numerics;

namespace RacingGame.Physics.Components.Aero;

/// <summary>
/// Wake field settings (contract "Sillage"). Each field is stored as an offset from its default, so that
/// <c>default(AeroWakeSettings)</c> (and reflection-created instances) carry the contract defaults.
/// </summary>
public record struct AeroWakeSettings
{
    private float _width, _origin, _onset, _range, _max, _minSpeed;

    public float WidthFactor { readonly get => _width + .5f; set => _width = value - .5f; }
    public float VirtualOriginFactor { readonly get => _origin + 4f; set => _origin = value - 4f; }
    public float OnsetMeters { readonly get => _onset + 2f; set => _onset = value - 2f; }
    public float RangeMeters { readonly get => _range + 150f; set => _range = value - 150f; }
    public float MaxDeficit { readonly get => _max + .9f; set => _max = value - .9f; }
    public float MinSpeedMps { readonly get => _minSpeed + 5f; set => _minSpeed = value - 5f; }
}

/// <summary>Pure far-wake field of a leader car: Gaussian momentum deficit, quadratic combination. No allocation.</summary>
public static class AeroWakeField
{
    /// <summary>Deficit of one leader at <paramref name="point"/>. Leader state is the previous step; air velocity = velocity - wind.</summary>
    public static float Deficit(Vector3 point, Vector3 leaderPosition, Vector3 leaderAirVelocity,
        float areaM2, float dragAreaM2, AeroWakeSettings settings)
    {
        float speedSquared = leaderAirVelocity.LengthSquared();
        if (!(speedSquared >= settings.MinSpeedMps * settings.MinSpeedMps) || !(areaM2 > 0f) || !(dragAreaM2 > 0f)) return 0f;
        return DeficitAlongAxis(point, leaderPosition, leaderAirVelocity / MathF.Sqrt(speedSquared), MathF.Sqrt(areaM2), dragAreaM2, settings);
    }

    /// <summary>
    /// Same value as <see cref="Deficit"/> with the leader constants hoisted by the caller: <paramref name="axis"/> the unit air velocity
    /// of the leader, <paramref name="sqrtAreaM2"/> the root of its body area. The caller has checked the speed, area and drag guards.
    /// </summary>
    public static float DeficitAlongAxis(Vector3 point, Vector3 leaderPosition, Vector3 axis, float sqrtAreaM2, float dragAreaM2, AeroWakeSettings settings)
    {
        Vector3 delta = point - leaderPosition;
        float x = -Vector3.Dot(delta, axis); // behind the leader: opposite to its air velocity
        if (!(x > 0f) || x > settings.RangeMeters) return 0f;
        float r2 = MathF.Max(0f, delta.LengthSquared() - x * x);
        float root = sqrtAreaM2;
        float sigma = settings.WidthFactor * root * MathF.Cbrt(1f + x / (settings.VirtualOriginFactor * root));
        float sigma2 = sigma * sigma;
        float t = MathF.Min(x / settings.OnsetMeters, 1f);
        float onset = t * t * (3f - 2f * t);
        return onset * dragAreaM2 / (4f * MathF.PI * sigma2) * MathF.Exp(-r2 / (2f * sigma2));
    }

    /// <summary>Quadratic combination of two deficits, capped at <paramref name="maxDeficit"/>. Fold leaders in index order.</summary>
    public static float Combine(float maxDeficit, float a, float b) => MathF.Min(maxDeficit, MathF.Sqrt(a * a + b * b));
}
