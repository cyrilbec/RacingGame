using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Harness.References;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--determinism-report &lt;fichier&gt;</c> (plan 137, mesure 5) : empreintes de la simulation d'une machine, pour les comparer à celles d'une autre.
/// Lignes <c>clé=valeur</c> triées par clé ; deux rapports sont identiques si leurs clés hors <c>env.*</c> sont égales (<c>docs/determinisme.md</c>).
/// </summary>
internal static class DeterminismReportTool
{
    public const string Flag = "--determinism-report";
    public const string Usage = "         RacingGame.DevTools --determinism-report <fichier>";
    private const int AiLapSampleSteps = 100, AiLapHz = 1000, AiLapMaxSeconds = 600;
    private const string ContactRaceId = "b-sebring-adversaires-gt3r";

    public static int Run(string[] args)
    {
        int at = Array.IndexOf(args, Flag);
        if (at < 0 || at + 1 >= args.Length) { Console.Error.WriteLine($"Fichier de sortie requis.\n{Usage}"); return 2; }
        string output = args[at + 1];
        string? content = FindContent();
        if (content is null) { Console.Error.WriteLine("Dossier content introuvable depuis le dossier courant."); return 2; }

        SortedDictionary<string, string> report = new(StringComparer.Ordinal);
        Environment(report);
        report["solver.fingerprint"] = SolverFingerprint(Path.Combine(content, "vehicles"));
        report["ai-lap.sha256"] = AiLap(Path.Combine(content, "vehicles"), Path.Combine(content, "stages"));
        report["contact-race.sha256"] = ContactRace();
        report["optimal.skipped"] = "temps figés de TourOptimalScenarios : constantes seules dans un projet de tests, aucun calcul appelable depuis DevTools";

        if (Path.GetDirectoryName(Path.GetFullPath(output)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        StringBuilder text = new();
        foreach ((string key, string value) in report) text.Append(key).Append('=').Append(value).Append('\n');
        File.WriteAllBytes(output, new UTF8Encoding(false).GetBytes(text.ToString()));
        Console.WriteLine($"Rapport de déterminisme écrit : {output} ({report.Count} clés)");
        return 0;
    }

    private static void Environment(SortedDictionary<string, string> report)
    {
        report["env.os"] = RuntimeInformation.OSDescription;
        report["env.arch"] = RuntimeInformation.ProcessArchitecture.ToString();
        report["env.dotnet"] = RuntimeInformation.FrameworkDescription;
        report["env.avx2"] = System.Runtime.Intrinsics.X86.Avx2.IsSupported ? "true" : "false";
        report["env.fma"] = System.Runtime.Intrinsics.X86.Fma.IsSupported ? "true" : "false";
        report["env.vector"] = System.Numerics.Vector.IsHardwareAccelerated ? "true" : "false";
        foreach (System.Collections.DictionaryEntry variable in System.Environment.GetEnvironmentVariables())
            if (variable.Key is string name && name.StartsWith("DOTNET_", StringComparison.Ordinal))
                report["env." + name] = (variable.Value as string ?? "").Replace('\n', ' ').Replace('\r', ' ');
    }

    // Empreinte de toutes les manœuvres du solveur, pour chaque voiture livrée et chaque cadence de solver-m1.json : même nombre de pas que la référence.
    private static string SolverFingerprint(string vehicles)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string folder in Directory.GetDirectories(vehicles).Order(StringComparer.Ordinal))
        {
            string manifest = Path.Combine(folder, "vehicle.json");
            if (!File.Exists(manifest)) continue;
            VehicleSpecs specs = VehicleConfigLoader.LoadPackage(manifest).Physics.ToVehicleSpecs();
            if (specs.PhysicsModel is null) continue;
            foreach (int hz in SolverFingerprintScenarios.Rates)
                foreach (SolverFingerprintScenarios.Maneuver maneuver in SolverFingerprintScenarios.Maneuvers)
                {
                    SolverFingerprintScenarios.Result result = SolverFingerprintScenarios.Fingerprint(specs, maneuver, hz);
                    hash.AppendData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture,
                        $"{Path.GetFileName(folder)}|{result.Hz}|{result.Maneuver}|{result.Steps}|{result.Sha256}\n")));
                }
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    // Un tour d'IA du GT3 R à Sebring à 1 000 Hz : SHA-256 des états complets de la session pris tous les 100 pas.
    private static string AiLap(string vehicles, string stages)
    {
        string vehicleId = HarnessLoader.ReferenceVehicle;
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(vehicles, vehicleId, "vehicle.json")).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        StageSetup stage = HarnessLoader.LoadStage(stages, "sebring");
        DriverCapability capability = AiCapabilities.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        AiDriver driver = new(in specs, line, capability, ReplayLapRecorder.AiPace);
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(AiLapHz), DriverOverride: driver));
        PhysicsSession session = composed.Session;
        session.Reset(composed.Spawn);
        byte[] buffer = new byte[session.StateSizeBytes];
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        PublishedStep step = default;
        for (int index = 1; index <= AiLapMaxSeconds * AiLapHz && !step.Stage.IsFinished; index++)
        {
            step = session.Advance();
            if (index % AiLapSampleSteps != 0) continue;
            session.SaveState(buffer);
            hash.AppendData(buffer);
        }
        session.Dispose();
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    // La course de référence avec adversaires : SHA-256 du fichier .rgref que tools/references.ps1 enregistrerait.
    private static string ContactRace()
    {
        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("determinisme-") + ".rgref");
        try
        {
            ReferenceFile.Write(path, ReferenceCatalog.Get(ContactRaceId).Run());
            return ReferenceFile.Sha256(path);
        }
        finally { File.Delete(path); }
    }

    private static string? FindContent()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "content");
                if (Directory.Exists(Path.Combine(candidate, "vehicles")) && Directory.Exists(Path.Combine(candidate, "stages"))) return candidate;
            }
        return null;
    }
}
