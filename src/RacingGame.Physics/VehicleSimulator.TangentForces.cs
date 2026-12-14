using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Components;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Surfaces du contact évaluées par le solveur pour <see cref="TireTangentModel"/> (tampon préalloué, une entrée par surface).</summary>
    private readonly TireSurfaceContact[] _tangentSurfaces = new TireSurfaceContact[SurfaceCount];

    /// <summary>
    /// Étape 4 du pas du mode nouveau pour une roue en contact : évalue chaque surface (profil, grip de sol, charge, aquaplanage, chaussée),
    /// puis appelle <see cref="TireTangentModel.Step"/>. Les entrées viennent du début du pas ; la sortie est appliquée une fois par l'appelant.
    /// </summary>
    private TangentResult StepTangent(int wheel, ReadOnlySpan<TireSurface> patch, ReadOnlySpan<float> loadScales, int profileBase,
        float normalLoad, float relativeLoad, float longitudinalSpeed, float lateralSpeed, float treadSpeed, float slipVelocity,
        float inwardCamber, float thermalGrip, float lift, float twistDelta, float dt)
    {
        bool front = wheel < 2;
        TireModelSettings tireSettings = _specs.GetTireModel(front);
        float speed = MathF.Abs(longitudinalSpeed);
        for (int i = 0; i < patch.Length; i++)
        {
            float weight = patch[i].Weight;
            _tangentSurfaces[i].Weight = weight;
            if (weight <= 0f) continue;
            SurfacePhysicsProfile profile = SurfaceProfile(profileBase, i, patch[i], relativeLoad);
            float gripScale = SurfaceGripScale(i, patch[i], tireSettings, wheel) * loadScales[i];
            gripScale *= AquaplaningScale(in profile, in patch[i], i, speed, lift);
            _tangentSurfaces[i].Profile = profile;
            _tangentSurfaces[i].GripScale = gripScale;
            _tangentSurfaces[i].Paved = IsPaved(i);
        }
        TireTangentInput input = new(_tangentSurfaces.AsSpan(0, patch.Length), normalLoad, longitudinalSpeed, lateralSpeed, treadSpeed,
            slipVelocity, inwardCamber, thermalGrip, lift, twistDelta, dt, _specs.WheelRadius(front),
            _specs.GetUnsprungWheel(front)!.Value.TireRateNPerMeter, _specs.Steering.HasValue);
        PhysicsModelAxleSpecs axle = front ? _specs.PhysicsModel!.Front : _specs.PhysicsModel!.Rear;
        return _discreteBrush is null ? _tangent.Step(wheel, in input, axle) : _discreteBrush.Step(wheel, in input, axle);
    }
}
