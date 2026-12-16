using System.Text.RegularExpressions;
using RacingGame.Physics.Headless;

/// <summary>
/// Plan 77 : contrôles du contrat d'hôte restés dans la suite headless (le reste est dans tests/RacingGame.Architecture.Tests, plan 126).
/// </summary>
internal static class ContratHoteScenarios
{
    private static readonly Regex PlanTag = new(@"^(?:\[plan (\d+-[a-z0-9-]+)\]|plan (\d+), prompt \d+ : )");

    public static void VerifyNoException()
    {
        string src = SourceRoot();
        string plans = Path.Combine(Path.GetDirectoryName(src)!, "docs", "plans");
        HashSet<string> existing = Directory.GetDirectories(plans).Select(Path.GetFileName).Where(n => n is not null && n != "archives").ToHashSet()!;
        List<string> failures = [];
        foreach ((string table, IReadOnlyDictionary<string, string> entries) in FrontiereClientScenarios.ExceptionTables())
            foreach ((string key, string reason) in entries)
            {
                Match m = PlanTag.Match(reason);
                bool planned = m.Success && (m.Groups[1].Success ? existing.Contains(m.Groups[1].Value) : existing.Any(p => p.StartsWith(m.Groups[2].Value + "-", StringComparison.Ordinal)));
                if (!planned) failures.Add($"{table}[{key}]");
            }
        Require(failures.Count == 0, $"{failures.Count} exception(s) sans plan : {string.Join(", ", failures.Take(20))}");
    }

    public static void VerifyConstants()
    {
        // Les constantes du contrat sont des copies des valeurs du cœur : toute dérive échoue ici.
        List<string> diffs = [];
        void Same<T>(string name, T contract, T core) where T : IEquatable<T> { if (!contract.Equals(core)) diffs.Add($"{name} : contrat {contract}, cœur {core}"); }
        Same("MaxUnderpasses", RacingGame.Host.SceneConstants.MaxUnderpasses, RacingGame.Host.SceneRules.MaxUnderpasses);
        Same("RibbonCellMeters", RacingGame.Host.SceneConstants.RibbonCellMeters, RacingGame.Host.SceneRules.RibbonCellMeters);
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

    private static string SourceRoot([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        string beside = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source) ?? "", ".."));
        if (File.Exists(Path.Combine(beside, "RacingGame.Physics", "RacingGame.Physics.csproj"))) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "src", "RacingGame.Physics", "RacingGame.Physics.csproj")))
                return Path.Combine(dir.FullName, "src");
        throw new InvalidOperationException("sources introuvables : le contrôle du contrat lit src/");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
