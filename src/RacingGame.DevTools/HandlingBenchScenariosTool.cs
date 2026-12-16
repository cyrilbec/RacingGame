using RacingGame.Harness;
using RacingGame.Physics.Configuration;

namespace RacingGame.DevTools;

/// <summary>Rapport <c>--calibrate-real</c> ; le calcul des groupes est dans <see cref="HandlingBenchGroups"/>.</summary>
internal static class HandlingBenchScenariosTool
{
    /// <summary>Rapport <c>--calibrate-real</c> : sans groupe, les trois ; une ligne <c>DUREE</c> par groupe calculé.</summary>
    public static int Report(string vehicle, VehicleConfiguration configuration, string? group, Func<string, VehicleConfiguration> load)
    {
        foreach (string name in group is null ? new[] { "dry", "wet", "qss" } : new[] { group })
            HandlingBenchGroups.RunGroup(name, vehicle, configuration, load);
        return 0;
    }
}
