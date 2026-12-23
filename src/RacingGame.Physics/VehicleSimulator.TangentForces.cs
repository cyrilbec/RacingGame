using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Components;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Surfaces du contact évaluées par le solveur pour <see cref="DiscreteBrushModel"/> (tampon préalloué, une entrée par surface).</summary>
    private readonly TireSurfaceContact[] _tangentSurfaces = new TireSurfaceContact[SurfaceCount];

    /// <summary>Température de contact des trois bandes thermiques d'une roue (°C), lue pour l'adhérence locale : tampon réécrit avant chaque lecture.</summary>
    private readonly float[] _laneContactTemperatures = new float[TireSpatialState.Lanes];

    /// <summary>
    /// Étape 4 du pas du mode nouveau pour une roue en contact : évalue chaque surface (profil, grip de sol, charge, aquaplanage, chaussée),
    /// puis appelle <see cref="DiscreteBrushModel.Step"/>. Les entrées viennent du début du pas ; la sortie est appliquée une fois par l'appelant.
    /// </summary>
    private TangentResult StepTangent(int wheel, ReadOnlySpan<TireSurface> patch, ReadOnlySpan<float> loadScales, int profileBase,
        float normalLoad, float relativeLoad, float longitudinalSpeed, float lateralSpeed, float treadSpeed, float slipVelocity,
        float inwardCamber, float thermalGrip, float lift, float twistDelta, float dt, float patchYawRate = 0f)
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
        PhysicsModelAxleSpecs axle = front ? _specs.PhysicsModel!.Front : _specs.PhysicsModel!.Rear;
        bool localFriction = _discreteBrush.UsesLocalFriction(axle);
        if (localFriction)
            for (int lane = 0; lane < _laneContactTemperatures.Length; lane++)
                _laneContactTemperatures[lane] = _tireSpatial.LaneContactTemperature(wheel, lane);
        // Hauteur de sol par bande : part de l'appui et poids des surfaces de chaque bande (vide hors zone de vibreur : brosse inchangée).
        int ribs = _ribGround.Count[wheel];
        TireTangentInput input = new(_tangentSurfaces.AsSpan(0, patch.Length), normalLoad, longitudinalSpeed, lateralSpeed, treadSpeed,
            slipVelocity, inwardCamber, thermalGrip, lift, twistDelta, dt, _specs.WheelRadius(front),
            _radialRate[wheel], _specs.Steering.HasValue, PressureRatioOf(wheel), tireSettings.WidthMeters, patchYawRate,
            localFriction ? _laneContactTemperatures : default, tireSettings,
            ribs > 0 ? _ribGround.Share.AsSpan(wheel * RibMax, ribs) : default,
            ribs > 0 ? _ribGround.Weights.AsSpan(wheel * RibMax * SurfaceCount, ribs * SurfaceCount) : default,
            _belt.RotationActive(wheel) ? _wheelAngularSpeed[wheel] * _specs.WheelRadius(front) : float.NaN,
            tireSettings.FlatSpotDepthMmPerMJ > 0f && _tireFlatSpot.IsLocalActive(wheel) ? _tireFlatSpot : null,
            -_wheelSpinAngle[wheel] + _wheelSpinDelta[wheel], -_wheelSpinAngle[wheel], _flatSpotDeficit[wheel], _tireTempC[wheel]);
        return _discreteBrush.Step(wheel, in input, axle);
    }
}
