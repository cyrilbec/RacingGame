namespace RacingGame.Physics.Contracts;

/// <summary>Pit-lane speed limiter. The throttle is capped progressively as the speed nears the limit.</summary>
public sealed record PitLimiterSpecs
{
    /// <summary>Speed limit in km/h; a stage may replace it.</summary>
    public const float DefaultSpeedLimitKph = 60f;
    public float SpeedLimitKph { get; set; } = DefaultSpeedLimitKph;
    /// <summary>The throttle cap falls linearly from 1 to 0 over this speed band under the limit, in m/s.</summary>
    public float FadeBandMps { get; set; } = 2f;
    /// <summary>Time to give the full throttle back once the limiter is released, in seconds.</summary>
    public float ReleaseSeconds { get; set; } = 0.6f;

    internal bool IsValid => SpeedLimitKph is > 5f and <= 400f && FadeBandMps is >= 0.2f and <= 20f &&
        ReleaseSeconds is >= 0.05f and <= 5f;
}

/// <summary>Fuel burn from the combustion power. The starting load comes from the <c>fuel</c> mass component or the menu.</summary>
public sealed record FuelSpecs
{
    /// <summary>Tank capacity in kg (required, greater than 0).</summary>
    public float CapacityKg { get; init; }
    /// <summary>Brake-specific consumption in g/kWh.</summary>
    public float SpecificConsumptionGPerKwh { get; set; } = 275f;
    /// <summary>Minimum flow while the engine runs and the fuel is not cut, in g/s.</summary>
    public float IdleFlowGramsPerSecond { get; set; } = 0.4f;
    /// <summary>The injectors are cut above 1.25 times the idle speed when the throttle is closed.</summary>
    public bool OverrunCut { get; set; } = true;
    public float LowFuelKg { get; set; } = 6f;
    /// <summary>When set, replaces <see cref="LowFuelKg"/> (threshold in litres).</summary>
    public float? LowFuelLiters { get; init; }
    public float DensityKgPerLiter { get; set; } = 0.745f;
    /// <summary>Sloshing of the fuel in the tank; absent = the fuel is rigidly attached to the chassis.</summary>
    public FuelSloshSpecs? Slosh { get; init; }

    internal float LowFuelThresholdKg => LowFuelLiters is { } liters ? liters * DensityKgPerLiter : LowFuelKg;

    internal bool IsValid =>
        SpecificConsumptionGPerKwh is > 50f and <= 2000f && IdleFlowGramsPerSecond is >= 0f and <= 50f &&
        LowFuelKg is >= 0f and <= 1000f && (LowFuelLiters is null || LowFuelLiters is >= 0f and <= 1000f) &&
        DensityKgPerLiter is > 0.3f and <= 2f && (Slosh is null || Slosh.IsValid);
}

/// <summary>
/// Sloshing of the fuel, as a damped mobile mass in the tank (longitudinal and lateral), for a race tank full of foam and baffles.
/// The mobile mass is <c>2 f (1 - f) × MobileFractionAtHalf × capacity</c> (f = filling): none when full or empty, largest at half level.
/// The natural frequencies follow the first sloshing mode of a rectangular tank, <c>ω² = π g / L tanh(π f H / L)</c>; the travel is bounded
/// by the walls at a quarter of each dimension (the centre of the mobile fluid cannot reach the wall).
/// </summary>
public sealed record FuelSloshSpecs
{
    /// <summary>Largest travel of the mobile mass, as a fraction of the tank dimension in that direction.</summary>
    public const float TravelFraction = 0.25f;

    /// <summary>Inner dimension along X (m).</summary>
    public float LengthMeters { get; init; }
    /// <summary>Inner dimension along Y (m).</summary>
    public float WidthMeters { get; init; }
    /// <summary>Inner height (m): the fluid height is the filling times this value.</summary>
    public float HeightMeters { get; init; }
    /// <summary>Share of the fuel mass that is mobile at half level (0 to 0.5); small with foam and baffles.</summary>
    public float MobileFractionAtHalf { get; init; }
    /// <summary>Damping ratio of the mobile mass (0.2 to 1.5); high with foam and baffles.</summary>
    public float DampingRatio { get; init; } = 0.8f;

    internal bool IsValid => LengthMeters is >= 0.1f and <= 3f && WidthMeters is >= 0.1f and <= 3f && HeightMeters is >= 0.05f and <= 1f &&
        MobileFractionAtHalf is >= 0f and <= 0.5f && DampingRatio is >= 0.2f and <= 1.5f;
}

/// <summary>First-order engine water and oil temperatures. No effect on power.</summary>
public sealed record EngineThermalSpecs
{
    /// <summary>Ambient air in °C; the default of <see cref="EnvironmentConfig"/> when absent.</summary>
    public float? AmbientC { get; init; }
    public float InitialWaterC { get; set; } = 85f;
    public float InitialOilC { get; set; } = 85f;
    public float ThermostatC { get; set; } = 88f;
    /// <summary>The thermostat is fully open this far above its set point.</summary>
    public float ThermostatRangeC { get; set; } = 6f;
    /// <summary>Radiator share still flowing while the thermostat is closed.</summary>
    public float ClosedThermostatFlow { get; set; } = 0.12f;
    public float WaterCapacityJPerC { get; set; } = 60000f;
    /// <summary>Share of the combustion power that heats the coolant.</summary>
    public float WaterHeatFraction { get; set; } = 0.34f;
    /// <summary>Heat at an idling engine and above, independent of the load, in W.</summary>
    public float BaseHeatWatts { get; set; } = 5000f;
    public float WaterCoolingBaseWPerC { get; set; } = 450f;
    public float WaterCoolingAirWPerCPerMps { get; set; } = 42f;
    public float OilCapacityJPerC { get; set; } = 18000f;
    public float OilHeatFraction { get; set; } = 0.05f;
    public float OilWaterCouplingWPerC { get; set; } = 250f;
    public float OilCoolingBaseWPerC { get; set; } = 35f;
    public float OilCoolingAirWPerCPerMps { get; set; } = 7f;
    public const float DefaultWaterAlarmC = 112f;
    public const float DefaultOilAlarmC = 145f;
    public float WaterAlarmC { get; set; } = DefaultWaterAlarmC;
    public float OilAlarmC { get; set; } = DefaultOilAlarmC;

    internal bool IsValid => (AmbientC is null || AmbientC is >= -50f and <= 60f) &&
        InitialWaterC is >= -50f and <= 200f && InitialOilC is >= -50f and <= 250f &&
        ThermostatC is > 40f and <= 130f && ThermostatRangeC is > 0f and <= 40f && ClosedThermostatFlow is >= 0f and <= 1f &&
        WaterCapacityJPerC > 1000f && OilCapacityJPerC > 1000f &&
        WaterHeatFraction is >= 0f and <= 1f && OilHeatFraction is >= 0f and <= 1f && BaseHeatWatts >= 0f &&
        WaterCoolingBaseWPerC >= 0f && WaterCoolingAirWPerCPerMps >= 0f && OilWaterCouplingWPerC >= 0f &&
        OilCoolingBaseWPerC >= 0f && OilCoolingAirWPerCPerMps >= 0f &&
        WaterAlarmC > ThermostatC && OilAlarmC > 60f;
}

/// <summary>Upshift point published to the shift lights. Computed from the torque curve unless overridden.</summary>
public sealed record UpshiftSpecs
{
    public bool Enabled { get; set; } = true;
    /// <summary>Subtracted from the computed point of every gear, in rpm.</summary>
    public float MarginRpm { get; init; }
    /// <summary>Per-gear replacement ("1".."n"), in rpm.</summary>
    public Dictionary<string, float>? Overrides { get; init; }

    internal bool IsValid(int gearCount) => MarginRpm is >= 0f and <= 3000f &&
        (Overrides is null || Overrides.All(pair => int.TryParse(pair.Key, out int gear) && gear >= 1 && gear <= gearCount &&
            pair.Value is > 500f and <= 30000f));
}

/// <summary>Where each gear's torque-curve upshift point lies, from wheel thrust. Pure, shared by the solver and the tests.</summary>
public static class UpshiftRpmCalculator
{
    /// <summary>
    /// Result for forward gear 1..n. The point of gear N is the engine speed where the wheel thrust of gear N falls
    /// below the thrust N+1 would give at the same road speed, capped at the limiter. The top gear gets the cap.
    /// </summary>
    public static float[] Compute(ReadOnlySpan<EngineTorquePoint> curve, ReadOnlySpan<float> ratios,
        float idleRpm, float capRpm)
    {
        float[] result = new float[ratios.Length];
        for (int gear = 0; gear < ratios.Length; gear++)
        {
            result[gear] = capRpm;
            if (gear + 1 >= ratios.Length || curve.Length == 0) continue;
            float ratio = ratios[gear], next = ratios[gear + 1];
            for (float rpm = idleRpm; rpm <= capRpm; rpm += 10f)
            {
                float thrust = EngineTorqueMap.Sample(curve, rpm) * ratio;
                float nextThrust = EngineTorqueMap.Sample(curve, rpm * next / ratio) * next;
                if (nextThrust > thrust) { result[gear] = rpm; break; }
            }
        }
        return result;
    }
}
