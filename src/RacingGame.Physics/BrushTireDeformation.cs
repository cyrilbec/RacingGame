using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;

[assembly: InternalsVisibleTo("RacingGame.Physics.Headless")]

namespace RacingGame.Physics;

/// <summary>Inputs of <see cref="BrushTireDeformation.Estimate"/>: what the brush tire model knows about one tire.
/// Carcass stiffnesses are the effective stiffnesses of the tire as a spring (N/m); the contact normal and the axle
/// direction (pointing left) are expressed in the same world frame.</summary>
internal readonly record struct BrushDeformationInput(
    bool InContact, float NormalLoadNewtons, float LongitudinalForceNewtons, float LateralForceNewtons,
    float LongitudinalCarcassStiffnessNPerMeter, float LateralCarcassStiffnessNPerMeter,
    float RadialDeflectionMeters, Vector3 ContactNormal, Vector3 AxleLeft);

/// <summary>Brush-model producer of the model-independent <see cref="TireDeformation"/> contract. This is the only
/// code that knows how the brush model turns forces into carcass deflection; a replacement tire model publishes
/// the same contract from its own state. Pure and allocation-free.</summary>
internal static class BrushTireDeformation
{
    /// <summary>Largest carcass shift published along X or Y (m): beyond it the geometry stops being a believable tire.</summary>
    internal const float MaxCarcassDeflectionMeters = 0.05f;
    /// <summary>Largest ground inclination published (rad).</summary>
    internal const float MaxGroundInclinationRad = 0.3f;
    /// <summary>Lateral relaxation length (m) used for the carcass stiffness when no surface defines one.</summary>
    internal const float FallbackRelaxationLengthMeters = 0.25f;

    internal static TireDeformation Estimate(in BrushDeformationInput input)
    {
        if (!input.InContact || !(input.NormalLoadNewtons > 0f)) return default;

        float radial = Finite(MathF.Max(0f, input.RadialDeflectionMeters));
        float lateral = Bounded(input.LateralForceNewtons, input.LateralCarcassStiffnessNPerMeter);
        float longitudinal = Bounded(input.LongitudinalForceNewtons, input.LongitudinalCarcassStiffnessNPerMeter);
        // A normal leaning toward +Y means the ground falls away toward +Y.
        float dot = Math.Clamp(Vector3.Dot(input.ContactNormal, input.AxleLeft), -1f, 1f);
        float inclination = Finite(-MathF.Asin(dot));
        inclination = Math.Clamp(inclination, -MaxGroundInclinationRad, MaxGroundInclinationRad);
        return new TireDeformation(true, radial, lateral, longitudinal, inclination);
    }

    private static float Bounded(float force, float stiffness)
    {
        if (!(stiffness > 0f) || !float.IsFinite(stiffness)) return 0f;
        float deflection = force / stiffness;
        return float.IsFinite(deflection)
            ? Math.Clamp(deflection, -MaxCarcassDeflectionMeters, MaxCarcassDeflectionMeters) : 0f;
    }

    private static float Finite(float value) => float.IsFinite(value) ? value : 0f;
}
