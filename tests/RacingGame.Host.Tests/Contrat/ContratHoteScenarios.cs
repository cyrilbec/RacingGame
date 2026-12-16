
namespace RacingGame.Host.Tests;

/// <summary>
/// Plan 77 : contrôles du contrat d'hôte restés dans la suite headless (le reste est dans tests/RacingGame.Architecture.Tests, plan 126).
/// </summary>
internal static class ContratHoteScenarios
{
    public static void VerifyConstants()
    {
        // Les constantes du contrat sont des copies des valeurs du cœur : toute dérive échoue ici.
        List<string> diffs = [];
        void Same<T>(string name, T contract, T core) where T : IEquatable<T> { if (!contract.Equals(core)) diffs.Add($"{name} : contrat {contract}, cœur {core}"); }
        Same("MaxUnderpasses", RacingGame.Host.SceneConstants.MaxUnderpasses, RacingGame.Host.SceneRules.MaxUnderpasses);
        Same("RibbonCellMeters", RacingGame.Host.SceneConstants.RibbonCellMeters, RacingGame.Host.SceneRules.RibbonCellMeters);
        Same("SmallSceneryMeters", RacingGame.Host.SceneConstants.SmallSceneryMeters, RacingGame.Host.SceneRules.SmallSceneryMeters);
        Same("RibbonLiftMeters", RacingGame.Host.SceneConstants.RibbonLiftMeters, RacingGame.Host.SceneRules.RibbonLiftMeters);
        Same("MinJointMeshMeters", RacingGame.Host.SceneConstants.MinJointMeshMeters, RacingGame.Host.SceneRules.MinJointMeshMeters);
        Same("TracksideCellMeters", RacingGame.Host.SceneConstants.TracksideCellMeters, RacingGame.Host.SceneRules.TracksideCellMeters);
        Same("TracksideNearLodMeters", RacingGame.Host.SceneConstants.TracksideNearLodMeters, RacingGame.Host.SceneRules.TracksideNearLodMeters);
        Same("TracksideFarLodMeters", RacingGame.Host.SceneConstants.TracksideFarLodMeters, RacingGame.Host.SceneRules.TracksideFarLodMeters);
        Same("VergeTexels", RacingGame.Host.SceneConstants.VergeTexels, RacingGame.Host.SceneRules.VergeTexels);
        Same("VergeTexelMeters", RacingGame.Host.SceneConstants.VergeTexelMeters, RacingGame.Host.SceneRules.VergeTexelMeters);
        Same("VergeMaxMeters", RacingGame.Host.SceneConstants.VergeMaxMeters, RacingGame.Host.SceneRules.VergeMaxMeters);
        Same("VergeWindowMeters", RacingGame.Host.SceneConstants.VergeWindowMeters, RacingGame.Host.SceneRules.VergeWindowMeters);
        Same("GrassTexelMeters", RacingGame.Host.SceneConstants.GrassTexelMeters, RacingGame.Host.GrassDamageGrid.TexelMeters);
        Same("RutTexelMeters", RacingGame.Host.SceneConstants.RutTexelMeters, RacingGame.Host.SoilRutGrid.TexelMeters);
        Same("WakeMaxCars", RacingGame.Host.SceneConstants.WakeMaxCars, RacingGame.Host.WakeSelector.MaxCars);
        Same("WakeMinSpeedMps", RacingGame.Host.SceneConstants.WakeMinSpeedMps, RacingGame.Host.WakeSelector.MinSpeedMps);
        Same("FfbTelemetryCapacity", RacingGame.Host.HostBufferLimits.FfbTelemetryCapacity, RacingGame.Host.HostBuffers.FfbTelemetryCapacity);
        Same("GroundFieldTexels", RacingGame.Host.HostBufferLimits.GroundFieldTexels, RacingGame.Host.HostBuffers.GroundFieldTexels);
        Same("SoilRutTexels", RacingGame.Host.HostBufferLimits.SoilRutTexels, RacingGame.Host.HostBuffers.SoilRutTexels);
        Require(diffs.Count == 0, string.Join(" ; ", diffs));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
