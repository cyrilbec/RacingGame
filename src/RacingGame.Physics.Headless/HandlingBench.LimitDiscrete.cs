using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;

namespace RacingGame.Physics.Headless;

/// <summary>Banc de limite d'un pneu en brosse discrétisée (plan 123) : le pneu isolé est mené en régime établi par <see cref="DiscreteBrushModel"/>, comme dans le solveur.</summary>
internal static partial class HandlingBench
{
    private const int DiscreteStages = 20, DiscreteStepsPerStage = 30;
    private const float DiscreteDt = .001f;

    /// <summary>Roue isolée d'une voiture <c>discreteBrush</c> : rayon, raideur radiale nominale, essieu et indice de roue (0 avant gauche, 2 arrière gauche).</summary>
    internal readonly record struct DiscreteTire(float WheelRadius, float RateNPerMeter, PhysicsModelAxleSpecs Axle, int Wheel);

    /// <summary>Dernier pas d'une rampe de glissement (de 0 au glissement demandé en 20 paliers de 30 ms) : état établi, sans régime parasite de départ à froid.</summary>
    private static TangentResult DiscreteSteady(in SurfacePhysicsProfile profile, float gripScale, in DiscreteTire tire, float load, float speed,
        float slipX, float slipY, float inwardCamber)
    {
        int elements = DiscreteBrushModel.MaxElements;
        DiscreteBrushModel model = new(new float[8], new float[4], new float[4 * 2 * elements], new int[4], elements);
        TireSurfaceContact[] surfaces = [new() { Weight = 1f, Profile = profile, GripScale = gripScale, Paved = true }];
        TangentResult result = default;
        for (int stage = 1; stage <= DiscreteStages; stage++)
        {
            float share = stage / (float)DiscreteStages;
            for (int step = 0; step < DiscreteStepsPerStage; step++)
            {
                TireTangentInput input = new(surfaces, load, speed, -slipY * share, speed, slipX * share, inwardCamber, 1f, 0f, 0f, DiscreteDt,
                    tire.WheelRadius, tire.RateNPerMeter, false, 0f);
                result = model.Step(tire.Wheel, in input, tire.Axle);
            }
        }
        return result;
    }

    /// <summary>Roue isolée de l'essieu demandé si la voiture est en <c>discreteBrush</c>, sinon <c>null</c> (banc de l'ancienne brosse).</summary>
    private static DiscreteTire? DiscreteTireOf(VehicleSpecs specs, bool front) =>
        specs.PhysicsModel is { TireModel: TireModelKind.DiscreteBrush } model
            ? new DiscreteTire(specs.WheelRadius(front), specs.GetUnsprungWheel(front) is { } unsprung ? unsprung.TireRateNPerMeter : 0f,
                front ? model.Front : model.Rear, front ? 0 : 2)
            : null;
}
