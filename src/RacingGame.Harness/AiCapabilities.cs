using RacingGame.AI;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

/// <summary>Capacité d'un véhicule mesurée sur le solveur, partagée par les contrôles de l'IA et les outils d'enregistrement.</summary>
public static class AiCapabilities
{
    private static readonly Dictionary<string, DriverCapability> Capabilities = [];

    /// <summary>Measures the vehicle on the solver once (a few seconds) and keeps the result for the other checks.</summary>
    public static DriverCapability CapabilityOf(string id, in VehicleSpecs specs)
    {
        if (Capabilities.TryGetValue(id, out DriverCapability? known)) return known;
        CalibrationEnvelope.Envelope e = CalibrationEnvelope.MeasureEnvelope(specs);
        return Capabilities[id] = new DriverCapability(e.AccelerationMps2, e.DecelerationMps2, e.LateralBaseG,
            e.LateralPerSpeedSqG, e.MaxSpeedMps);
    }
}
