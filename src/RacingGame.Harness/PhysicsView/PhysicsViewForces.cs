using System.Runtime.CompilerServices;
using RacingGame.Physics;
using RacingGame.Physics.Components.Chassis;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;

namespace RacingGame.Harness.PhysicsView;

/// <summary>Effort de suspension d'une roue (N, positif vers le haut sur la caisse), réparti par organe. <c>Other</c> : le reste (frottement sec de l'amortisseur).</summary>
public readonly record struct SuspensionShare(float Spring, float Damper, float AntiRoll, float Heave, float Other);

/// <summary>
/// Répartition de l'effort de suspension publié, pour l'outil de visualisation. Aucune loi n'est recopiée : chaque part est une
/// différence d'appels aux fonctions du solveur, avec la course et la vitesse publiées au même pas.
/// </summary>
public sealed class PhysicsViewForces
{
    private readonly VehicleSpecs _specs;
    private readonly AxleKinematics?[] _axles;

    public PhysicsViewForces(in VehicleSpecs specs)
    {
        _specs = specs;
        _axles = [AxleKinematics.Create(in specs, true), AxleKinematics.Create(in specs, false)];
    }

    public SuspensionShare Split(int wheel, in WheelTelemetry own, in WheelTelemetry opposite, float rackMeters)
    {
        bool front = wheel < 2, right = (wheel & 1) != 0;
        float travel = own.SuspensionCompressionMeters, other = opposite.SuspensionCompressionMeters;
        float spring, heave = 0f, still, moving;
        if (_axles[front ? 0 : 1] is { } axle)
        {
            float rack = front ? rackMeters : 0f;
            axle.SampleWheel(right, travel, out KinematicPose pose, out _, rack);
            axle.SampleWheel(!right, other, out KinematicPose oppositePose, out _, rack);
            spring = axle.SpringTravelForce(in pose);
            heave = axle.CoilOver.HeaveSpring?.WheelForce(.5f * (travel + other), 0f) ?? 0f;
            still = SuspensionForceModel.GuidedForce(axle, in pose, travel, in oppositePose, other, 0f);
            moving = SuspensionForceModel.GuidedForce(axle, in pose, travel, in oppositePose, other, own.SuspensionSpeedMps, opposite.SuspensionSpeedMps);
        }
        else
        {
            AxleSuspensionSpecs suspension = _specs.GetSuspension(front);
            bool unsprung = _specs.GetUnsprungWheel(front).HasValue;
            spring = suspension.GetSpringForce(travel);
            still = SuspensionForceModel.ClassicForce(in suspension, unsprung, travel, other, 0f);
            moving = SuspensionForceModel.ClassicForce(in suspension, unsprung, travel, other, own.SuspensionSpeedMps);
        }
        return new SuspensionShare(spring, moving - still, still - spring - heave, heave, own.SuspensionForceNewtons - moving);
    }

    /// <summary>Couple de freinage demandé à la roue (N·m) : pédale, répartition, température du disque et ABS compris.</summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetWheelBrakeTorque")]
    public static extern float BrakeTorque(VehicleSimulator car, int wheel);
}
