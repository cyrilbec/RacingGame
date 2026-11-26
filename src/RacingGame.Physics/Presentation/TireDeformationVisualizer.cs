using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Presentation;

/// <summary>
/// Tuning of <see cref="TireDeformationVisualizer"/> (the <c>visual.tireDeformation</c> block of the manifest, angle in radians).
/// </summary>
/// <param name="RadialGain">Multiplies the published radial compression.</param>
/// <param name="LateralGain">Multiplies the published lateral offset.</param>
/// <param name="LongitudinalGain">Multiplies the published longitudinal offset.</param>
/// <param name="BulgeFactor">Axial bulge of the sidewall per metre of compression.</param>
/// <param name="InfluenceAngleRad">Half-angle around the contact where the carcass moves (rad).</param>
/// <param name="MaxDeflectionFraction">Bound of every displacement, as a fraction of the sidewall height.</param>
/// <param name="SmoothingSeconds">Time constant of the exponential display smoothing (s, 0 = none).</param>
public readonly record struct TireDeformationVisualSettings(float RadialGain, float LateralGain, float LongitudinalGain,
    float BulgeFactor, float InfluenceAngleRad, float MaxDeflectionFraction, float SmoothingSeconds);

/// <summary>
/// Tire geometry measured on the mesh, in the wheel frame: a = axial (+left), f = forward, d = down. Units are whatever the
/// vertices use (metres for <see cref="TireDeformationVisualizer.Update"/>, mesh units for <see cref="TireDeformationVisualizer.Displace"/>).
/// </summary>
public readonly record struct TireVisualGeometry(float OuterRadius, float RimRadius, float HalfWidth)
{
    /// <summary>Smallest number of vertices a tire mesh must have to be measured.</summary>
    public const int MinimumPoints = 16;

    /// <summary>
    /// Measures a tire from its vertices (x = a, y = f, z = d): outer radius = largest radial distance, rim radius = smallest,
    /// half width = largest |a|. Fails on too few points, non-finite values, or a rim above 95 % of the outer radius.
    /// </summary>
    public static bool TryMeasure(ReadOnlySpan<Vector3> pointsAfd, out TireVisualGeometry geometry)
    {
        geometry = default;
        if (pointsAfd.Length < MinimumPoints) return false;
        float outer = float.MinValue, rim = float.MaxValue, half = 0f;
        foreach (Vector3 p in pointsAfd)
        {
            float rho = MathF.Sqrt(p.Y * p.Y + p.Z * p.Z);
            if (!float.IsFinite(rho) || !float.IsFinite(p.X)) return false;
            outer = MathF.Max(outer, rho);
            rim = MathF.Min(rim, rho);
            half = MathF.Max(half, MathF.Abs(p.X));
        }
        if (!(outer > 0f) || !(half > 0f) || rim >= .95f * outer) return false;
        geometry = new(outer, rim, half);
        return true;
    }
}

/// <summary>Shape actually drawn, in metres/radians, already gained, clamped and smoothed.</summary>
public readonly record struct TireShapeParameters(bool Enabled, float Radial, float Lateral, float Longitudinal,
    float GroundInclinationRad, float BulgeFactor, float CosInfluence);

/// <summary>
/// Turns the model-independent <see cref="TireDeformation"/> into the shape the renderer draws: gains, bounds, smoothing and the
/// reference displacement of a vertex. Knows nothing about the tire model that produced the contract, nor about the engine.
/// </summary>
public sealed class TireDeformationVisualizer
{
    private const int Wheels = 4, Channels = 4;
    private const float MaxInclinationRad = .2f;
    private const float RestThresholdMeters = 1e-5f;

    private readonly TireDeformationVisualSettings _settings;
    private readonly float _cosInfluence;
    private readonly float[] _state = new float[Wheels * Channels];

    public TireDeformationVisualizer(TireDeformationVisualSettings settings)
    {
        _settings = settings;
        _cosInfluence = MathF.Min(MathF.Cos(settings.InfluenceAngleRad), .9999f);
    }

    /// <summary>Puts the four tires back at rest.</summary>
    public void Reset() => Array.Clear(_state);

    /// <summary>
    /// Shape of one tire for this frame. <paramref name="published"/> null (the model publishes nothing) or without contact
    /// relaxes to rest; <c>Enabled</c> is false once every component is below 1e-5 (m or rad). No allocation.
    /// </summary>
    public TireShapeParameters Update(int wheel, in TireDeformation? published, in TireVisualGeometry geometryMeters, float dt)
    {
        if ((uint)wheel >= Wheels) throw new ArgumentOutOfRangeException(nameof(wheel));
        float radial = 0f, lateral = 0f, longitudinal = 0f, inclination = 0f;
        if (published is { InContact: true } tire)
        {
            radial = Finite(tire.RadialDeflectionMeters) * _settings.RadialGain;
            lateral = Finite(tire.LateralDeflectionMeters) * _settings.LateralGain;
            longitudinal = Finite(tire.LongitudinalDeflectionMeters) * _settings.LongitudinalGain;
            inclination = Finite(tire.GroundInclinationRad);
        }

        float bound = _settings.MaxDeflectionFraction * (geometryMeters.OuterRadius - geometryMeters.RimRadius);
        float blend = _settings.SmoothingSeconds <= 0f || dt <= 0f ? 1f : 1f - MathF.Exp(-dt / _settings.SmoothingSeconds);
        int offset = wheel * Channels;
        bool enabled = Relax(ref _state[offset], Math.Clamp(radial, 0f, bound), blend);
        enabled |= Relax(ref _state[offset + 1], Math.Clamp(lateral, -bound, bound), blend);
        enabled |= Relax(ref _state[offset + 2], Math.Clamp(longitudinal, -bound, bound), blend);
        enabled |= Relax(ref _state[offset + 3], Math.Clamp(inclination, -MaxInclinationRad, MaxInclinationRad), blend);
        return new(enabled, _state[offset], _state[offset + 1], _state[offset + 2], _state[offset + 3], _settings.BulgeFactor, _cosInfluence);
    }

    /// <summary>
    /// CPU twin of the vertex shader: same steps, same order, same names. The point is (a, f, d) in the wheel frame; the geometry
    /// and the shape lengths must share one unit.
    /// </summary>
    public static Vector3 Displace(Vector3 pointAfd, in TireShapeParameters shape, in TireVisualGeometry geometry)
    {
        float a = pointAfd.X, f = pointAfd.Y, d = pointAfd.Z;
        float R = geometry.OuterRadius, Rb = geometry.RimRadius, W = geometry.HalfWidth;
        float delta = shape.Radial, vy = shape.Lateral, vx = shape.Longitudinal, phi = shape.GroundInclinationRad;

        // 1. Radial distance; rim and disabled tires do not move.
        float rho = MathF.Sqrt(f * f + d * d);
        if (!shape.Enabled || rho <= Rb || rho < 1e-6f) return pointAfd;

        // 2. Weight along the sidewall: 0 at the rim, 1 on the tread.
        float s = Math.Clamp((rho - Rb) / (R - Rb), 0f, 1f);
        float wr = s * s * (3f - 2f * s);

        // 3. Weight around the contact: 1 at its centre, 0 outside the influence angle.
        float cosTheta = d / rho;
        float wc = SmoothStep(shape.CosInfluence, 1f, cosTheta);

        // 4. Ground plane (tilted by phi) flattening the tread, C1 blend over the transition thickness t.
        float tanPhi = MathF.Tan(phi);
        float t = .5f * (delta + W * MathF.Abs(tanPhi));
        float h = R - delta - t / 2f - a * tanPhi;
        float e = d - h;
        float c = t < 1e-6f ? MathF.Max(e, 0f) : e >= t ? e - t / 2f : e > 0f ? e * e / (2f * t) : 0f;
        float dPrime = d - c;

        // 5. Sidewall bulge, outward from the wheel plane.
        float cTheta = MathF.Max(0f, R * cosTheta - (R - delta));
        float aPrime = a + Sign(a) * shape.BulgeFactor * cTheta * MathF.Sin(MathF.PI * s);

        // 6. Carcass shift of the contact patch.
        aPrime += vy * wr * wc;
        float fPrime = f + vx * wr * wc;

        return new(aPrime, fPrime, dPrime);
    }

    /// <summary>Moves one channel toward its target and tells whether it is still above the rest threshold.</summary>
    private static bool Relax(ref float value, float target, float blend)
    {
        value += (target - value) * blend;
        return MathF.Abs(value) >= RestThresholdMeters;
    }

    private static float Finite(float value) => float.IsFinite(value) ? value : 0f;

    private static float Sign(float value) => value > 0f ? 1f : value < 0f ? -1f : 0f;

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float k = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return k * k * (3f - 2f * k);
    }
}
