using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>
    /// Multiplicateur d'adhérence de la température de la gomme, tel que le solveur le lit (<see cref="TireTemperatureGrip"/>).
    /// Sonde du rapport de ressenti (<c>--feel-report</c>) : une seule formule, jamais recopiée dans l'outil.
    /// </summary>
    internal static float TemperatureGripFactor(float temperatureC, TireModelSettings settings) => TireTemperatureGrip(temperatureC, settings);
}
