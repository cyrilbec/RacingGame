namespace RacingGame.AI.Limit;

/// <summary>
/// The foot of a driver who feels a wheel lock or spin: the pedal follows the demand, comes off in proportion to the slip past the best one and goes back
/// on as soon as the wheel grips again. The same law holds the car on the bench that measures the envelope and on the track.
/// </summary>
public struct SlipRegulator
{
    private const float ReleasePerSlip = 160f, ReapplyPerSecond = 4f, Floor = .3f;
    private float _cap;

    public static readonly SlipRegulator Released = new() { _cap = 1f };

    /// <summary>Slip ratio to hold while the car uses <paramref name="lateralShare"/> of its lateral limit.</summary>
    public static float Target(float straight, float lateralShare) => straight * MathF.Sqrt(1f - .6f * lateralShare * lateralShare);

    /// <summary>Slip of an axle: its worst wheel on a straight, its outer wheel in a corner, where the inner one carries almost nothing and says nothing of the grip left.</summary>
    public static float Axle(float inner, float outer, float lateralShare) =>
        float.Lerp(MathF.Max(inner, outer), outer, Math.Clamp((lateralShare - .2f) / .4f, 0f, 1f));

    public float Limit(float dt, float demand, float slip, float target)
    {
        if (demand <= 0f) { _cap = 1f; return 0f; }
        if (slip > target)
        {
            // The release starts from the pedal in use, not from a cap left far above it.
            float held = MathF.Min(_cap, demand);
            _cap = MathF.Max(held - ReleasePerSlip * (slip - target) * held * dt, MathF.Min(held, Floor * demand));
        }
        else _cap = MathF.Min(1f, _cap + ReapplyPerSecond * dt);
        return MathF.Min(demand, _cap);
    }
}
