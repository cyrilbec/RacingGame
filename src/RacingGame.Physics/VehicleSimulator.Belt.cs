using System.Numerics;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>
/// Ceinture du pneu (anneau rigide, <see cref="TireBeltModel"/>) côté solveur : la jante et la ceinture ont deux vitesses ; le couple moteur et le
/// frein agissent sur la jante, la vitesse de bande donnée à la brosse et le couple de contact sont ceux de la ceinture. L'ABS, l'antipatinage,
/// le différentiel et la télémétrie lisent la jante (<c>_wheelAngularSpeed</c>), comme un capteur. Sans clé <c>belt</c>, aucun de ces chemins
/// n'est pris : les mêmes opérations qu'avant, au bit près.
/// </summary>
public sealed partial class VehicleSimulator
{
    private readonly TireBeltModel _belt = new();

    /// <summary>Compose la ceinture de chaque essieu et retire de la raideur de carcasse de la brosse la part de souplesse portée par le ressort ceinture/jante.</summary>
    private void ConfigureBelt()
    {
        // Adversaires : calcul léger (brosse réduite), sans ceinture, quelle que soit la clé du manifeste.
        if (_brushElements < Contracts.PhysicsModelRevision.ElementCount) { _belt.Disable(_modelState.Belt); return; }
        _belt.Configure(_modelState.Belt, in _specs, out float frontScale, out float rearScale);
        if (frontScale == 1f && rearScale == 1f) return;
        PhysicsModelSpecs model = _specs.PhysicsModel!;
        PhysicsModelAxleSpecs front = frontScale == 1f ? model.Front
            : model.Front.WithCarcassLongitudinalStiffness(model.Front.CarcassLongitudinalStiffnessNPerM * frontScale);
        PhysicsModelAxleSpecs rear = rearScale == 1f ? model.Rear
            : model.Rear.WithCarcassLongitudinalStiffness(model.Rear.CarcassLongitudinalStiffnessNPerM * rearScale);
        _specs.PhysicsModel = model.WithAxles(front, rear);
    }

    /// <summary>Vitesse de rotation de la bande de roulement (rad/s) : celle de la ceinture, ou celle de la jante sans ceinture.</summary>
    private float TreadAngularSpeed(int wheel) => _belt.RotationActive(wheel) ? _belt.BeltSpeed(wheel) : _wheelAngularSpeed[wheel];

    /// <summary>
    /// Raideur de carcasse totale (la brosse porte celle du patch, plus rigide) et dérivée de l'effort de brosse par rapport à la vitesse de bande
    /// (<c>c_x·dt·r²</c>, réduite par le glissement) que l'intégration de la rotation prend implicitement.
    /// </summary>
    private float BeltCarcass(int wheel, float patchCarcass, float saturation, float rollingRadius, float dt, out float tangent)
    {
        tangent = patchCarcass * dt * MathF.Max(.1f, 1f - MathF.Min(saturation, 1f)) * rollingRadius * rollingRadius;
        return patchCarcass * _belt.CarcassTotalRatio(wheel);
    }

    /// <summary>
    /// Efforts du contact vers le moyeu à travers la ceinture : corrige la charge normale, les efforts longitudinal et latéral et le moment de lacet
    /// (<paramref name="forces"/> et <paramref name="groundForce"/> sont ceux du moyeu au retour). L'effort longitudinal du contact, qui freine la
    /// ceinture, est conservé pour le couple de roue.
    /// </summary>
    private void BeltTransmit(int wheel, float normalLoad, Vector3 normal, Vector3 forward, Vector3 left, float dt, ref TireForces forces,
        ref Vector3 groundForce, out float normalDelta)
    {
        _belt.SetContact(wheel, forces.Longitudinal, forces.BeltTangent);
        _belt.Transmit(wheel, dt, normalLoad, forces.Longitudinal, forces.Lateral, forces.AligningMoment,
            out normalDelta, out float longitudinalDelta, out float lateralDelta, out float momentDelta);
        forces = forces with
        {
            Longitudinal = forces.Longitudinal + longitudinalDelta,
            Lateral = forces.Lateral + lateralDelta,
            AligningMoment = forces.AligningMoment + momentDelta
        };
        groundForce += normal * normalDelta;
    }

    /// <summary>
    /// Pas de rotation de la roue avec ceinture. La rotation libre (trapèze) porte le couple moteur sur la jante et le couple de contact sur la
    /// ceinture ; la résistance au roulement et le frein, dissipatifs, sont ensuite retranchés de la jante seule (son inertie), sans jamais renverser
    /// sa vitesse : à l'arrêt, freins serrés, la jante est tenue à zéro et la ceinture se vide par son amortisseur et celui du pneu.
    /// </summary>
    private float PredictBeltWheelSpeed(int wheel, float wheelSpeed, float driveTorque, float brakeTorque, float resistanceTorque, float dt,
        out float brakeDelta, out float beltSpeed, out float windup)
    {
        float rimInertia = _belt.RimInertia(wheel);
        _belt.SolveRotation(wheel, wheelSpeed, driveTorque, resistanceTorque, dt, out float rim, out beltSpeed);
        float rollingTorque = _rollingMoment[wheel] * MathF.Min(1f, MathF.Abs(wheelSpeed));
        float rollingDelta = MathF.Min(MathF.Abs(rim), rollingTorque / rimInertia * dt);
        rim = MathF.CopySign(MathF.Abs(rim) - rollingDelta, rim);
        brakeDelta = MathF.Min(MathF.Abs(rim), brakeTorque / rimInertia * dt);
        rim = Math.Clamp(MathF.CopySign(MathF.Abs(rim) - brakeDelta, rim), -_maxWheelSpeed, _maxWheelSpeed);
        beltSpeed = Math.Clamp(beltSpeed, -_maxWheelSpeed, _maxWheelSpeed);
        windup = _belt.NextWindup(wheel, wheelSpeed, rim, beltSpeed, dt);
        return rim;
    }
}
