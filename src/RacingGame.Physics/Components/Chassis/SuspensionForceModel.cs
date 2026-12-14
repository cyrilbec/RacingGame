using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Components.Chassis;

/// <summary>
/// Effort d'un élément de suspension (N, positif vers le haut sur le châssis) : branche classique (ressort, amortisseur, barre
/// anti-roulis par la compression) et branche guidée (effort le long de la course d'un essieu cinématique). Fonctions pures,
/// sans état ni allocation ; le solveur choisit la branche et conserve la sortie anticipée sans roue non suspendue.
/// </summary>
internal static class SuspensionForceModel
{
    /// <summary>Effort classique : ressort et amortisseur (mis à l'échelle de la rugosité) plus l'anti-roulis de l'essieu.</summary>
    public static float ClassicForce(in AxleSuspensionSpecs suspension, bool hasUnsprung, float compression, float oppositeCompression,
        float compressionSpeed, float roughnessScale)
    {
        float damping = suspension.GetDamperCoefficient(compressionSpeed);
        float opposite = oppositeCompression;
        float antiRoll = hasUnsprung || opposite > 0f ? suspension.AntiRollRateNPerMeter * (compression - opposite) : 0f;
        return (suspension.GetSpringForce(compression) + damping * compressionSpeed) * roughnessScale + antiRoll;
    }

    /// <summary>Effort d'une roue guidée : travail virtuel du ressort, de l'amortisseur et de la barre le long du chemin du moyeu.</summary>
    public static float GuidedForce(AxleKinematics axle, in KinematicPose pose, float compression, in KinematicPose oppositePose,
        float oppositeCompression, float compressionSpeed, float dt, float unsprungMassKg) =>
        axle.TravelForce(in pose, compression, in oppositePose, oppositeCompression, compressionSpeed, dt, unsprungMassKg);
}
