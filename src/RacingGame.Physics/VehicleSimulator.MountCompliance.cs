using System.Numerics;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Chassis;
using RacingGame.Physics.Components;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private MountComplianceCoefficients MountComplianceOf(int wheel) =>
        (wheel < 2 ? _specs.PhysicsModel!.Front : _specs.PhysicsModel!.Rear).MountCompliance;

    /// <summary>
    /// Début de pas du mode nouveau (contrat C5) : met à jour de façon exacte la compliance <c>δ</c> de chaque roue d'un essieu qui en
    /// déclare une, à partir de l'effort de contact du pas précédent (les états du début du pas, donc sans boucle algébrique avec la carcasse
    /// du pneu du pas courant). Une roue sans contact revient vers 0. Un essieu rigide (<c>C = 0</c>) ne lit ni n'écrit rien.
    /// </summary>
    private bool BeginMountCompliance(float dt)
    {
        if (MountComplianceOf(0).IsZero && MountComplianceOf(2).IsZero) return false;
        StepMountCompliance(dt);
        return true;
    }

    private void StepMountCompliance(float dt)
    {
        PhysicsModelState model = _modelState;
        int saturated = 0;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            MountComplianceCoefficients compliance = MountComplianceOf(wheel);
            if (compliance.IsZero) continue;
            Span<float> state = model.MountCompliance.AsSpan(MountComplianceDynamics.StatesPerWheel * wheel, MountComplianceDynamics.StatesPerWheel);
            WheelTelemetry previous = _wheelTelemetry[wheel];
            if (!previous.HasContact) { MountComplianceDynamics.Release(state, in compliance, dt); continue; }
            // Effort latéral vers l'intérieur de la caisse : +Y est à gauche, donc l'intérieur est −Y pour une roue gauche.
            double inward = (wheel & 1) == 0 ? -previous.LateralForceNewtons : previous.LateralForceNewtons;
            if (MountComplianceDynamics.Step(state, in compliance, inward, previous.LongitudinalForceNewtons, dt)) saturated |= 1 << wheel;
        }
        model.MountComplianceSaturationMask = saturated;
    }

    /// <summary>
    /// Pincement et carrossage induits par la compliance (<c>δ</c> du début du pas) : l'axe de chaque roue tourne dans le repère châssis comme
    /// pour la géométrie endommagée (ouverture : rotation autour de Z, carrossage haut vers l'extérieur : rotation autour de X).
    /// </summary>
    private void ApplyMountComplianceGeometry(Span<WheelSteering> steering)
    {
        PhysicsModelState model = _modelState;
        Quaternion inverse = Quaternion.Conjugate(_orientation);
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float toeOut = model.MountCompliance[MountComplianceDynamics.StatesPerWheel * wheel];
            float camber = model.MountCompliance[MountComplianceDynamics.StatesPerWheel * wheel + 1];
            if (toeOut == 0f && camber == 0f) continue;
            float side = (wheel & 1) == 0 ? 1f : -1f;
            Vector3 axle = Vector3.Transform(steering[wheel].Axle, inverse);
            axle = Vector3.Transform(axle, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -side * camber));
            axle = Vector3.Transform(axle, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, side * toeOut));
            Vector3 forward = Vector3.Normalize(Vector3.Cross(axle, Vector3.UnitZ));
            steering[wheel] = steering[wheel] with
            {
                Forward = Vector3.Transform(forward, _orientation), Axle = Vector3.Transform(axle, _orientation),
                Yaw = MathF.Atan2(-axle.X, axle.Y), Camber = MathF.Asin(Math.Clamp(-side * axle.Z, -1f, 1f))
            };
        }
    }

    /// <summary>Recul du moyeu (m, vers l'arrière) de la compliance du début du pas, en repère monde ; nul sans compliance.</summary>
    private Vector3 MountSetbackOffset(int wheel)
    {
        float setback = _modelState.MountCompliance[MountComplianceDynamics.StatesPerWheel * wheel + 2];
        return setback == 0f ? Vector3.Zero : Vector3.Transform(new Vector3(-setback, 0f, 0f), _orientation);
    }
}
