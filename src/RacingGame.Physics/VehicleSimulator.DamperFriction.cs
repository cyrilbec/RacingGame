using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>
/// Frottement sec des amortisseurs et des articulations (<c>suspension.&lt;essieu&gt;.damperFriction</c>) : loi de Dahl, un effort d'état par
/// roue (<see cref="Components.PhysicsModelState.SoftnessState"/>, sauvé par l'instantané, remis à zéro par Reset). L'effort entre dans
/// l'effort de suspension de la roue (donc sur la roue et sur la caisse), sa pente tangente entre dans le pas implicite de la roue, et l'état
/// avance de façon exacte avec le débattement réellement parcouru, butées comprises.
/// </summary>
public sealed partial class VehicleSimulator
{
    /// <summary>Frottement et rapport de levier de la roue ; faux sans clé ou sans roue non suspendue.</summary>
    private bool DamperFrictionOf(int wheel, out DamperFrictionSpecs friction, out float ratio)
    {
        friction = default;
        ratio = 1f;
        if (!_specs.GetUnsprungWheel(wheel < 2).HasValue) return false;
        AxleSuspensionSpecs coil = _hasKinematics && KinematicsOf(wheel) is { } axle ? axle.CoilOver : _specs.GetSuspension(wheel < 2);
        if (coil.DamperFriction is not { } own) return false;
        friction = own;
        if (_hasKinematics && KinematicsOf(wheel) is not null) ratio = _kinematicWheels[wheel].Pose.SpringRatio;
        return ratio > 1e-3f;
    }

    /// <summary>Effort de frottement ramené à la course de la roue (N, positif en compression) : 0 sans la clé.</summary>
    private float DamperFrictionTravelForce(int wheel) =>
        DamperFrictionOf(wheel, out _, out float ratio) ? ratio * _modelState.SoftnessState[wheel] : 0f;

    /// <summary>Pente tangente de l'effort de frottement le long de la course (N/m), dans le sens du mouvement ; 0 sans la clé.</summary>
    private float DamperFrictionTangent(int wheel, float travelSpeed)
    {
        if (!DamperFrictionOf(wheel, out DamperFrictionSpecs friction, out float ratio)) return 0f;
        float force = _modelState.SoftnessState[wheel];
        float sign = travelSpeed != 0f ? MathF.Sign(travelSpeed) : MathF.Sign(force);
        return ratio * ratio * friction.Tangent(force, sign);
    }

    /// <summary>Fait avancer l'état de Dahl de la roue du débattement réellement parcouru pendant le pas (m).</summary>
    private void AdvanceDamperFriction(int wheel, float travelDelta)
    {
        if (!DamperFrictionOf(wheel, out DamperFrictionSpecs friction, out float ratio)) return;
        _modelState.SoftnessState[wheel] = friction.Advance(_modelState.SoftnessState[wheel], ratio * travelDelta);
    }
}
