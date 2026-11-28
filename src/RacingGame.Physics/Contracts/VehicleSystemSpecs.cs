namespace RacingGame.Physics.Contracts;

/// <summary>Pit-lane speed limiter. The throttle is capped progressively as the speed nears the limit.</summary>
public sealed record PitLimiterSpecs
{
    /// <summary>Speed limit in km/h; a stage may replace it.</summary>
    public const float DefaultSpeedLimitKph = 60f;
    public float SpeedLimitKph { get; init; } = DefaultSpeedLimitKph;
    /// <summary>The throttle cap falls linearly from 1 to 0 over this speed band under the limit, in m/s.</summary>
    public float FadeBandMps { get; init; } = 2f;
    /// <summary>Time to give the full throttle back once the limiter is released, in seconds.</summary>
    public float ReleaseSeconds { get; init; } = 0.6f;

    internal bool IsValid => SpeedLimitKph is > 5f and <= 400f && FadeBandMps is >= 0.2f and <= 20f &&
        ReleaseSeconds is >= 0.05f and <= 5f;
}

/// <summary>Fuel burn from the combustion power. The starting load comes from the <c>fuel</c> mass component or the menu.</summary>
public sealed record FuelSpecs
{
    /// <summary>Tank capacity in kg (required, greater than 0).</summary>
    public float CapacityKg { get; init; }
    /// <summary>Brake-specific consumption in g/kWh.</summary>
    public float SpecificConsumptionGPerKwh { get; init; } = 275f;
    /// <summary>Minimum flow while the engine runs and the fuel is not cut, in g/s.</summary>
    public float IdleFlowGramsPerSecond { get; init; } = 0.4f;
    /// <summary>The injectors are cut above 1.25 times the idle speed when the throttle is closed.</summary>
    public bool OverrunCut { get; init; } = true;
    public float LowFuelKg { get; init; } = 6f;
    /// <summary>When set, replaces <see cref="LowFuelKg"/> (threshold in litres).</summary>
    public float? LowFuelLiters { get; init; }
    public float DensityKgPerLiter { get; init; } = 0.745f;

    internal float LowFuelThresholdKg => LowFuelLiters is { } liters ? liters * DensityKgPerLiter : LowFuelKg;

    internal bool IsValid =>
        SpecificConsumptionGPerKwh is > 50f and <= 2000f && IdleFlowGramsPerSecond is >= 0f and <= 50f &&
        LowFuelKg is >= 0f and <= 1000f && (LowFuelLiters is null || LowFuelLiters is >= 0f and <= 1000f) &&
        DensityKgPerLiter is > 0.3f and <= 2f;
}

/// <summary>First-order engine water and oil temperatures. No effect on power.</summary>
public sealed record EngineThermalSpecs
{
    /// <summary>Ambient air in °C; the default of <see cref="EnvironmentConfig"/> when absent.</summary>
    public float? AmbientC { get; init; }
    public float InitialWaterC { get; init; } = 85f;
    public float InitialOilC { get; init; } = 85f;
    public float ThermostatC { get; init; } = 88f;
    /// <summary>The thermostat is fully open this far above its set point.</summary>
    public float ThermostatRangeC { get; init; } = 6f;
    /// <summary>Radiator share still flowing while the thermostat is closed.</summary>
    public float ClosedThermostatFlow { get; init; } = 0.12f;
    public float WaterCapacityJPerC { get; init; } = 60000f;
    /// <summary>Share of the combustion power that heats the coolant.</summary>
    public float WaterHeatFraction { get; init; } = 0.34f;
    /// <summary>Heat at an idling engine and above, independent of the load, in W.</summary>
    public float BaseHeatWatts { get; init; } = 5000f;
    public float WaterCoolingBaseWPerC { get; init; } = 450f;
    public float WaterCoolingAirWPerCPerMps { get; init; } = 42f;
    public float OilCapacityJPerC { get; init; } = 18000f;
    public float OilHeatFraction { get; init; } = 0.05f;
    public float OilWaterCouplingWPerC { get; init; } = 250f;
    public float OilCoolingBaseWPerC { get; init; } = 35f;
    public float OilCoolingAirWPerCPerMps { get; init; } = 7f;
    public const float DefaultWaterAlarmC = 112f;
    public const float DefaultOilAlarmC = 145f;
    public float WaterAlarmC { get; init; } = DefaultWaterAlarmC;
    public float OilAlarmC { get; init; } = DefaultOilAlarmC;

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
    public bool Enabled { get; init; } = true;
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
