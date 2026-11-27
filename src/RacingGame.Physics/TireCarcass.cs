namespace RacingGame.Physics;

/// <summary>Carcass dynamics of the tyre in rolling coordinates (lot S4 of the tire-physics plan): longitudinal relaxation and
/// lateral spring-damper. Pure and allocation-free; exact for a target held constant over the step, so the response does not
/// depend on the step size.</summary>
internal static class TireCarcass
{
    /// <summary>Slowest travel speed (m/s) used to turn a relaxation length into a time constant.</summary>
    internal const float MinTravelSpeedMps = .5f;

    /// <summary>First-order lag of a slip ratio towards <paramref name="target"/> over the distance rolled; length 0 returns the target.</summary>
    internal static float Relax(float target, float previous, float travelSpeed, float lengthMeters, float dt) =>
        lengthMeters > 0f ? float.Lerp(target, previous, MathF.Exp(-MathF.Max(MinTravelSpeedMps, travelSpeed) * dt / lengthMeters)) : target;

    /// <summary>One step of e'' + 2 zeta w e' + w^2 (e - target) = 0 in time, with w = speed / length. Updates the value and its rate.</summary>
    internal static float SpringDamper(float target, ref float value, ref float rate, float travelSpeed, float lengthMeters,
        float damping, float dt)
    {
        float w = MathF.Max(MinTravelSpeedMps, travelSpeed) / MathF.Max(lengthMeters, 1e-3f);
        float u0 = value - target, v0 = rate, zw = damping * w, decay = MathF.Exp(-zw * dt);
        float u, v;
        if (MathF.Abs(damping - 1f) < .01f)
        {
            float k = v0 + w * u0;
            u = decay * (u0 + k * dt);
            v = decay * (v0 - w * k * dt);
        }
        else if (damping < 1f)
        {
            float wd = w * MathF.Sqrt(1f - damping * damping), c = MathF.Cos(wd * dt), s = MathF.Sin(wd * dt);
            u = decay * (u0 * c + (v0 + zw * u0) / wd * s);
            v = decay * (v0 * c - (zw * v0 + w * w * u0) / wd * s);
        }
        else
        {
            float r = w * MathF.Sqrt(damping * damping - 1f), c = MathF.Cosh(r * dt), s = MathF.Sinh(r * dt);
            u = decay * (u0 * c + (v0 + zw * u0) / r * s);
            v = decay * (v0 * c - (zw * v0 + w * w * u0) / r * s);
        }
        value = target + u;
        rate = v;
        return value;
    }
}
