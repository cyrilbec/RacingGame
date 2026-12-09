namespace RacingGame.Physics.Contracts;

/// <summary>Air temperature and tyre blanket temperatures at the start of a run. A blanket at 0 means no blanket (tyres start at the air temperature).</summary>
public readonly record struct TireStartConditions(float AirTemperatureC = 20f, float BlanketFrontC = 0f, float BlanketRearC = 0f)
{
    public bool IsValid => AirTemperatureC is >= -30f and <= 60f && IsBlanketValid(BlanketFrontC) && IsBlanketValid(BlanketRearC);

    private static bool IsBlanketValid(float blanketC) => blanketC == 0f || blanketC is >= 40f and <= 100f;

    /// <summary>Blanket temperature of each axle at the middle of its optimal window, bounded to 40-100 °C.</summary>
    public static TireStartConditions Optimal(in VehicleSpecs specs, float airC)
    {
        TireModelSettings front = specs.GetTireModel(true);
        TireModelSettings rear = specs.GetTireModel(false);
        return new TireStartConditions(airC, OptimalBlanketC(front), OptimalBlanketC(rear));
    }

    private static float OptimalBlanketC(in TireModelSettings tire) =>
        Math.Clamp((tire.OptimalMinC + tire.OptimalMaxC) / 2f, 40f, 100f);
}
