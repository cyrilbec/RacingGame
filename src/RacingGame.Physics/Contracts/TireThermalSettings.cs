using System.Text.Json.Serialization;

namespace RacingGame.Physics.Contracts;

/// <summary>Three-node thermal model of one axle (tread surface, carcass bulk, inner gas). Values are simulation estimates.
/// Every field is required in the <c>thermal</c> block of <c>tires.frontModel</c> or <c>tires.rearModel</c>.</summary>
public readonly record struct TireThermalSettings
{
    /// <summary>Heat capacity of the tread surface, 24 cells together (J/°C, 300 to 4000).</summary>
    public required float SurfaceHeatCapacityJPerC { get; init; }
    /// <summary>Heat capacity of the inner gas (J/°C, 10 to 200).</summary>
    public required float GasHeatCapacityJPerC { get; init; }
    /// <summary>Share of the hysteresis work heating the carcass (0 to 0.6).</summary>
    public required float HysteresisLossFraction { get; init; }
    /// <summary>Conductance surface to bulk, 24 cells together (W/°C, 20 to 2000).</summary>
    public required float SurfaceToBulkWPerC { get; init; }
    /// <summary>Conductance bulk to inner gas (W/°C, 1 to 200).</summary>
    public required float BulkToGasWPerC { get; init; }
    /// <summary>Conductance inner gas to air through the rim (W/°C, 0 to 100).</summary>
    public required float GasToAirWPerC { get; init; }
    /// <summary>Surface to air convection, constant part (W/°C, 0 to 200).</summary>
    public required float SurfaceAirWPerC { get; init; }
    /// <summary>Surface to air convection, speed part (W/(°C·m/s), 0 to 10).</summary>
    public required float SurfaceAirWPerCPerMps { get; init; }
    /// <summary>Bulk to air convection, constant part (W/°C, 0 to 100).</summary>
    public required float BulkAirWPerC { get; init; }
    /// <summary>Bulk to air convection, speed part (W/(°C·m/s), 0 to 5).</summary>
    public required float BulkAirWPerCPerMps { get; init; }
    /// <summary>Conductance surface to road, contact cells only (W/°C, 0 to 2000).</summary>
    public required float RoadWPerC { get; init; }
    /// <summary>Gauge pressure at 20 °C with the tyre cold, before warm-up (bar, 0.8 to 3).</summary>
    public required float ColdPressureBar { get; init; }

    // Jante du mode nouveau (contrat C5, G_j) : facultative, absente = estimation de TireThermalLayers.DefaultRim*. Internes pour ne pas
    // changer l'empreinte des types publics ; la thermique historique ne les lit pas.
    /// <summary>Heat capacity of the wheel rim (J/°C, 500 to 30000), new calculation mode only.</summary>
    [JsonInclude] internal float? RimHeatCapacityJPerC { get; init; }
    /// <summary>Conductance carcass to rim, G_j (W/°C, 0.1 to 200), new calculation mode only.</summary>
    [JsonInclude] internal float? CarcassToRimWPerC { get; init; }
    /// <summary>Rim to air convection, constant part (W/°C, 0 to 200), new calculation mode only.</summary>
    [JsonInclude] internal float? RimAirWPerC { get; init; }
    /// <summary>Rim to air convection, speed part (W/(°C·m/s), 0 to 10), new calculation mode only.</summary>
    [JsonInclude] internal float? RimAirWPerCPerMps { get; init; }

    public bool IsValid =>
        (RimHeatCapacityJPerC is null or >= 500f and <= 30000f) && (CarcassToRimWPerC is null or >= .1f and <= 200f) &&
        (RimAirWPerC is null or >= 0f and <= 200f) && (RimAirWPerCPerMps is null or >= 0f and <= 10f) &&
        SurfaceHeatCapacityJPerC is >= 300f and <= 4000f && GasHeatCapacityJPerC is >= 10f and <= 200f &&
        HysteresisLossFraction is >= 0f and <= .6f && SurfaceToBulkWPerC is >= 20f and <= 2000f &&
        BulkToGasWPerC is >= 1f and <= 200f && GasToAirWPerC is >= 0f and <= 100f &&
        SurfaceAirWPerC is >= 0f and <= 200f && SurfaceAirWPerCPerMps is >= 0f and <= 10f &&
        BulkAirWPerC is >= 0f and <= 100f && BulkAirWPerCPerMps is >= 0f and <= 5f &&
        RoadWPerC is >= 0f and <= 2000f && ColdPressureBar is >= .8f and <= 3f;
}
