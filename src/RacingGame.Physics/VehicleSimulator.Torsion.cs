using System.Numerics;
using RacingGame.Physics.Components.Chassis;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>
/// Torsion du châssis (<c>physics.chassis.torsion</c>) : un degré de liberté de roulis relatif <c>φ_t = φ_avant − φ_arrière</c> entre les deux
/// moitiés de la caisse, autour de l'axe longitudinal du châssis. Les moitiés ont les inerties de roulis <c>s I</c> (avant) et <c>(1 − s) I</c>
/// (arrière) ; l'angle moyen pondéré par ces inerties reste celui du corps rigide, de sorte que les ancrages des suspensions de l'avant tournent de
/// <c>(1 − s) φ_t</c> et ceux de l'arrière de <c>−s φ_t</c> par rapport à lui. Le couple de torsion est interne à la caisse : la quantité de
/// mouvement et le moment cinétique du corps rigide ne changent pas. Équation <c>I_t φ̈_t = ((1 − s) N_av − s N_arr) − k φ_t − c φ̇_t</c>, <c>I_t = s (1 − s) I</c>,
/// <c>N</c> le moment de roulis des efforts des roues de l'essieu autour du centre de gravité ; Euler linéairement implicite, état dans
/// <see cref="Components.PhysicsModelState.SoftnessState"/> (indices 4 et 5). Sans la clé, aucun de ces chemins n'est parcouru.
/// </summary>
public sealed partial class VehicleSimulator
{
    private const int TorsionAngleIndex = 4, TorsionRateIndex = 5;
    private const double MaxTorsionRad = .1;

    private ChassisTorsionSpecs? _torsion;
    /// <summary>Moment de roulis (N·m) des efforts de chaque essieu pendant le pas : tampon remis à zéro au début de chaque pas.</summary>
    private readonly float[] _axleRollMoment = new float[2];

    /// <summary>Angle de roulis de l'ancrage des suspensions de la roue par rapport au corps rigide (rad) ; 0 sans torsion.</summary>
    private float TorsionAxleAngle(int wheel)
    {
        if (_torsion is not { } torsion) return 0f;
        float angle = _modelState.SoftnessState[TorsionAngleIndex];
        return wheel < 2 ? (1f - torsion.FrontShare) * angle : -torsion.FrontShare * angle;
    }

    /// <summary>Position locale d'un ancrage tournée du roulis de torsion de son essieu autour de l'axe X du châssis.</summary>
    private Vector3 TorsionOffset(int wheel, Vector3 local)
    {
        float angle = TorsionAxleAngle(wheel);
        if (angle == 0f) return local;
        (float sin, float cos) = MathF.SinCos(angle);
        return new Vector3(local.X, local.Y * cos - local.Z * sin, local.Y * sin + local.Z * cos);
    }

    /// <summary>Vitesse (monde) de l'ancrage due à la vitesse de torsion de son essieu, en plus de celle du corps rigide.</summary>
    private Vector3 TorsionVelocity(int wheel, Vector3 worldOffset)
    {
        if (_torsion is not { } torsion) return Vector3.Zero;
        float rate = _modelState.SoftnessState[TorsionRateIndex];
        float axleRate = wheel < 2 ? (1f - torsion.FrontShare) * rate : -torsion.FrontShare * rate;
        return Vector3.Cross(Vector3.Transform(Vector3.UnitX, _orientation) * axleRate, worldOffset);
    }

    /// <summary>Vitesse de la caisse au point d'ancrage de la roue : corps rigide, plus la torsion si la clé est présente.</summary>
    private Vector3 FrameVelocityAt(int wheel, Vector3 worldOffset)
    {
        Vector3 velocity = VelocityAtOffset(worldOffset);
        if (_torsion is not null) velocity += TorsionVelocity(wheel, worldOffset);
        return velocity;
    }

    private void BeginTorsionStep()
    {
        if (_torsion is null) return;
        _axleRollMoment[0] = 0f;
        _axleRollMoment[1] = 0f;
    }

    /// <summary>Verse au moment de roulis de l'essieu la part de <paramref name="moment"/> (monde) autour de l'axe longitudinal du châssis.</summary>
    private void AccumulateAxleRoll(int wheel, Vector3 moment) =>
        _axleRollMoment[wheel < 2 ? 0 : 1] += Vector3.Dot(moment, Vector3.Transform(Vector3.UnitX, _orientation));

    /// <summary>Fin de pas : fait avancer le roulis de torsion, Euler linéairement implicite puis position avec la vitesse nouvelle.</summary>
    private void StepChassisTorsion(float dt)
    {
        if (_torsion is not { } torsion) return;
        float[] state = _modelState.SoftnessState;
        double share = torsion.FrontShare, inertia = _chassis.Inertia.Diagonal.X;
        double stiffness = torsion.StiffnessNmPerRadian, damping = torsion.DampingNmsPerRadian;
        double angle = state[TorsionAngleIndex], rate = state[TorsionRateIndex];
        double drive = (1d - share) * _axleRollMoment[0] - share * _axleRollMoment[1];
        rate += VerticalDynamics.ImplicitSpeedChange(share * (1d - share) * inertia, drive - stiffness * angle - damping * rate, rate, damping, stiffness, dt);
        angle += dt * rate;
        if (Math.Abs(angle) > MaxTorsionRad) { angle = Math.CopySign(MaxTorsionRad, angle); rate = 0d; }
        state[TorsionAngleIndex] = (float)angle;
        state[TorsionRateIndex] = (float)rate;
    }

    /// <summary>Énergie de la torsion (J) : ressort et énergie cinétique du mode relatif ; nulle sans la clé.</summary>
    private double TorsionEnergyJoules()
    {
        if (_torsion is not { } torsion) return 0d;
        double share = torsion.FrontShare, angle = _modelState.SoftnessState[TorsionAngleIndex], rate = _modelState.SoftnessState[TorsionRateIndex];
        return .5 * torsion.StiffnessNmPerRadian * angle * angle + .5 * share * (1d - share) * _chassis.Inertia.Diagonal.X * rate * rate;
    }
}
