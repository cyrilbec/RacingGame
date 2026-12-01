using System.Globalization;
using RacingGame.Physics.Configuration;

namespace RacingGame.Physics.Headless;

/// <summary>Scénario « calibrage réel » : un contrôle par bande de <see cref="CalibrationTargets.For"/> du groupe (plan 20, prompt 05).</summary>
internal static class CalibrationTargetScenarios
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>Mesure le groupe comme <c>--calibrate-real</c> puis exige chaque bande ; toutes les bandes hors sont listées dans un seul échec.</summary>
    public static void Verify(string vehicleFolder, VehicleConfiguration configuration, string group, Func<string, VehicleConfiguration> load)
    {
        List<(string Id, float Value)> values = [];
        HandlingBenchScenarios.Sink = values;
        try { HandlingBenchScenarios.RunGroup(group, vehicleFolder, configuration, load); }
        finally { HandlingBenchScenarios.Sink = null; }

        List<string> failures = [];
        foreach (CalibrationTargets.Band band in CalibrationTargets.For(vehicleFolder))
        {
            if (band.Group != group || CalibrationTargets.Informative.Contains((vehicleFolder, band.Id))) continue;
            bool found = false;
            foreach ((string id, float value) in values)
            {
                if (id != band.Id && !id.StartsWith(band.Id + " ", StringComparison.Ordinal)) continue;
                found = true;
                if (!band.Contains(value))
                    failures.Add(string.Create(C, $"REF {id} : {value.ToString("G3", C)} hors [{band.Min:G3} ; {band.Max:G3}]"));
            }
            if (!found) failures.Add($"REF {band.Id} : non mesurée");
        }
        if (failures.Count > 0)
            throw new InvalidOperationException($"{failures.Count} bande(s) hors : {string.Join(" ; ", failures)}");
    }
}
