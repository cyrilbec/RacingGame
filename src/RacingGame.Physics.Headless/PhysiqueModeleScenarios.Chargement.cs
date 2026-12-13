using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « physique : » du prompt 02 du plan 108 : le mode nouveau se choisit par le manifeste (chargement, signature, trajectoire
/// optimale, planification des adversaires à 550 Hz, états et Reset). Les calculs du mode nouveau ne sont pas encore branchés : les
/// cas vérifient la sélection et la compatibilité historique, pas la dynamique.
/// </summary>
internal static partial class PhysiqueModeleScenarios
{
    private const string Porsche = "2024_porsche_992_gt3_r";

    // ---- manifestes du mode nouveau ----------------------------------------------------------------------------------

    private const string AxleJson = "{\"radialStiffnessNPerM\":300000,\"radialDampingNsPerM\":200,\"unsprungMassKg\":35," +
        "\"brushStiffnessLongitudinalNPerM2\":7000000,\"brushStiffnessLateralNPerM2\":6900000,\"carcassLongitudinalStiffnessNPerM\":250000," +
        "\"carcassLateralStiffnessNPerM\":250000,\"carcassTorsionalStiffnessNmPerRad\":600,\"brakeMount\":\"outboard\"}";

    private static readonly string ValidBlock = $"{{\"revision\":1,\"front\":{AxleJson},\"rear\":{AxleJson},\"suspension\":{{\"producer\":\"tables\"}}}}";

    /// <summary>Manifeste de la Porsche avec le bloc <paramref name="block"/> ; null garde le manifeste historique.</summary>
    private static JsonNode Manifest(string porscheManifest, string? block)
    {
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
        if (block is not null) manifest["physicsModel"] = JsonNode.Parse(block);
        return manifest;
    }

    private static VehiclePackageDefinition Load(JsonNode manifest)
    {
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()));
        return VehicleConfigLoader.LoadPackage(stream);
    }

    private static VehicleSpecs SpecsOf(string porscheManifest, bool newMode) =>
        Load(Manifest(porscheManifest, newMode ? ValidBlock : null)).Physics.ToVehicleSpecs();

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static VehicleSimulator Solver(VehicleSpecs specs, bool opponent) => AdversairesScenarios.Solver(specs, opponent);

    // ---- C1 : signature, rejeu, trajectoire --------------------------------------------------------------------------

    private static void H2()
    {
        Require(ReplayFile.CurrentFormatVersion == 5, $"H2 : format {ReplayFile.CurrentFormatVersion} au lieu de 5");
        string sha = ReplayHash.Sha256Hex("v"u8.ToArray()), stageSha = ReplayHash.Sha256Hex("s"u8.ToArray());
        ReplayHeader header = new()
        {
            VehicleId = "v", StageId = "s", PhysicsHz = 1000, VehicleConfigSha256 = sha, StageConfigSha256 = stageSha,
            Origin = ReplayOrigin.Player
        };
        Require(header.PhysicsModelSignature == "legacy", "H2 : la signature par défaut de l'en-tête n'est pas legacy");
        DriverInputs[] commands = [new() { Throttle = .5f }, new() { Throttle = .6f }];
        byte[] current = Bytes(new ReplayFile(header, default, commands));

        ReplayFile read4 = ReplayFile.Read(new MemoryStream(current));
        Require(read4.Header.FormatVersion == 5 && read4.Header.PhysicsModelSignature == "legacy", "H2 : un fichier écrit est de format 5 et legacy");
        string mixed = "m6|opp=550|a:1,b:0";
        ReplayFile signed = ReplayFile.Read(new MemoryStream(Bytes(new ReplayFile(header with { PhysicsModelSignature = mixed }, default, commands))));
        Require(signed.Header.PhysicsModelSignature == mixed, "H2 : la signature ne survit pas à l'aller-retour");

        // Un rejeu d'avant le bloc : format 3, sans signature, lu legacy et accepté sur une grille historique.
        byte[] old = ToVersion3(current, read4.StepCount);
        ReplayFile read3 = ReplayFile.Read(new MemoryStream(old));
        Require(read3.Header.FormatVersion == 3 && read3.Header.PhysicsModelSignature == "legacy", "H2 : le format 3 n'est pas lu legacy");
        Require(read3.Header.VehicleId == "v" && read3.Header.StageId == "s" && read3.Header.PhysicsHz == 1000 &&
                read3.Header.VehicleConfigSha256 == sha && read3.Header.StageConfigSha256 == stageSha &&
                read3.StepCount == 2 && read3.Commands[1].Throttle == .6f, "H2 : le contenu du format 3 a changé à la lecture");
        ReplayVerdict verdict = ReplayCompatibility.Check(read3.Header, ReplayEnvironment.Current("v", "s", sha, stageSha, 1000));
        Require(verdict.Kind == ReplayVerdictKind.Exact, $"H2 : le rejeu d'avant le bloc doit être Exact sur une grille historique ({verdict.Kind} : {verdict.Message})");

        foreach (ushort version in new ushort[] { 2, 6 })
        {
            byte[] wrong = (byte[])current.Clone();
            BitConverter.TryWriteBytes(wrong.AsSpan(4), version);
            Require(Throws<InvalidDataException>(() => ReplayFile.Read(new MemoryStream(wrong))), $"H2 : la version {version} doit être refusée");
        }
    }

    private static byte[] Bytes(ReplayFile file)
    {
        using MemoryStream stream = new();
        file.Write(stream);
        return stream.ToArray();
    }

    /// <summary>Réécrit un fichier de format 5 en format 3 : charge utile sans la chaîne de signature ni les plans du douzième mot (palette hybride, derniers octets ; une plage par pas ici), conteneur de version 3.</summary>
    private static byte[] ToVersion3(byte[] current, int runs)
    {
        const int container = 48;
        using BrotliStream brotli = new(new MemoryStream(current, container, current.Length - container), CompressionMode.Decompress);
        using MemoryStream decoded = new();
        brotli.CopyTo(decoded);
        byte[] payload = decoded.ToArray();
        using BinaryReader reader = new(new MemoryStream(payload), System.Text.Encoding.UTF8);
        for (int i = 0; i < 5; i++) reader.ReadString(); // véhicule, circuit, deux empreintes, révision du solveur
        int start = (int)reader.BaseStream.Position;
        reader.ReadString();
        int end = (int)reader.BaseStream.Position;
        byte[] old = [.. payload.AsSpan(0, start), .. payload.AsSpan(end, payload.Length - end - 4 * runs)];
        using MemoryStream packed = new();
        using (BrotliStream encoder = new(packed, CompressionLevel.Fastest, leaveOpen: true)) encoder.Write(old);
        byte[] compressed = packed.ToArray();
        byte[] file = new byte[container + compressed.Length];
        "RGRP"u8.CopyTo(file);
        BitConverter.TryWriteBytes(file.AsSpan(4), (ushort)3);
        BitConverter.TryWriteBytes(file.AsSpan(6), (ushort)1);
        BitConverter.TryWriteBytes(file.AsSpan(8), (uint)old.Length);
        BitConverter.TryWriteBytes(file.AsSpan(12), (uint)compressed.Length);
        SHA256.HashData(old).CopyTo(file.AsSpan(16));
        compressed.CopyTo(file.AsSpan(container));
        return file;
    }

    private static void H3()
    {
        string signature = ExpectedSignature(1, "2024_porsche_992_gt3_r", "mercedes_amg_gt3");
        if (signature != "m6|opp=550|2024_porsche_992_gt3_r:1,mercedes_amg_gt3:1" || ExpectedSignature(1) != "legacy")
            throw new InvalidOperationException($"H3 : forme de signature de référence incohérente avec C1 ({signature}).");
        Require(PhysicsModelSignature.Build([new("2024_porsche_992_gt3_r", 1), new("mercedes_amg_gt3", 1)]) == signature,
            "H3 : PhysicsModelSignature.Build s'écarte de la forme de C1");
        Require(PhysicsModelSignature.Build([]) == "legacy" && PhysicsModelSignature.Build([new("a", 0), new("b", 0)]) == "legacy",
            "H3 : une grille historique doit porter legacy");
        Require(PhysicsModelSignature.Build([new("a", 1), new("b", 0)]) == "m6|opp=550|a:1,b:0",
            "H3 : une grille mixte garde l'ordre de grille, joueur d'abord, et la révision 0 de l'historique");

        string sha = ReplayHash.Sha256Hex("v"u8.ToArray()), stageSha = ReplayHash.Sha256Hex("s"u8.ToArray());
        ReplayHeader Header(string signatureOf) => new()
        {
            VehicleId = "v", StageId = "s", PhysicsHz = 1000, VehicleConfigSha256 = sha, StageConfigSha256 = stageSha, PhysicsModelSignature = signatureOf
        };
        ReplayEnvironment Environment(string signatureOf) => ReplayEnvironment.Current("v", "s", sha, stageSha, 1000, signatureOf);
        foreach ((string recorded, string session) in new[] { (signature, "legacy"), ("legacy", signature), (signature, "m6|opp=550|2024_porsche_992_gt3_r:1") })
        {
            ReplayVerdict refusal = ReplayCompatibility.Check(Header(recorded), Environment(session));
            Require(refusal.Kind == ReplayVerdictKind.Refus && refusal.Message.Contains(recorded, StringComparison.Ordinal) &&
                    refusal.Message.Contains(session, StringComparison.Ordinal),
                $"H3 : « {recorded} » lu par « {session} » doit être refusé en nommant les deux signatures ({refusal.Kind} : {refusal.Message})");
        }
        Require(ReplayCompatibility.Check(Header(signature), Environment(signature)).Kind == ReplayVerdictKind.Exact &&
                ReplayCompatibility.Check(Header("legacy"), Environment("legacy")).Kind == ReplayVerdictKind.Exact,
            "H3 : deux signatures égales doivent être Exact");
        // Changer un paramètre du bloc (empreinte du véhicule) avertit ; changer de mode refuse même avec la même empreinte.
        ReplayVerdict warning = ReplayCompatibility.Check(Header(signature),
            Environment(signature) with { VehicleConfigSha256 = ReplayHash.Sha256Hex("w"u8.ToArray()) });
        Require(warning.Kind == ReplayVerdictKind.Avertissement, $"H3 : une empreinte de configuration différente doit avertir ({warning.Kind})");
    }

    /// <summary>Session d'une grille de voitures (joueur d'abord) espacées de 200 m, un pilote par voiture.</summary>
    private static PhysicsSession BuildGrid(VehicleSpecs[] cars, int hz, int workers, Func<int, IDriverCommandSource> driver)
    {
        PhysicsSession session = new(Solver(cars[0], opponent: false), driver(0), rate: new SimulationRate(hz));
        for (int car = 1; car < cars.Length; car++)
            session.AddOpponent(Solver(cars[car], opponent: true), driver(car), AdversairesScenarios.Pose(cars[car], 0f, 200f * car));
        session.ConfigureOpponentWorkers(workers);
        session.Reset(AdversairesScenarios.Pose(cars[0], 0f, 0f));
        return session;
    }

    private static void H6()
    {
        OptimalTrajectory Trajectory(string? signature) => new()
        {
            StageId = "sebring", VehicleId = Porsche, SourceHash = "0", LineOffsetsMeters = [0f], TargetSpeedMps = [10f],
            SteerFeedforwardRad = [0f], LongitudinalFeedforward = [0f], ReferenceCurvature = [0f],
            Capability = new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 50f), LocalOptimality = new OptimalLocalOptimality(1, 1f, 1f, 1f, 1f, 0d),
            ModelSignature = signature
        };
        string folder = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-h6-"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "old.optimal.json");
            OptimalTrajectoryFile.Save(path, Trajectory("legacy"));
            JsonNode written = JsonNode.Parse(File.ReadAllText(path))!;
            Require(written.AsObject().Remove("modelSignature"), "H6 : le fichier écrit ne porte pas modelSignature");
            File.WriteAllText(path, written.ToJsonString());
            OptimalTrajectory legacy = OptimalTrajectoryFile.Load(path);
            Require(OptimalTrajectoryFile.SignatureOf(legacy) == "legacy", "H6 : un fichier sans ModelSignature doit être lu legacy");

            string modern = PhysicsModelSignature.Build([new(Porsche, 1)]);
            Require(OptimalTrajectoryFile.IsUsable(legacy, "legacy", out string? none) && none is null, "H6 : le fichier legacy doit servir une voiture historique");
            Require(!OptimalTrajectoryFile.IsUsable(legacy, modern, out string? warning) && warning is not null &&
                    warning.Contains("legacy", StringComparison.Ordinal) && warning.Contains(modern, StringComparison.Ordinal) &&
                    warning.Contains("--ai-optimal-refine", StringComparison.Ordinal),
                $"H6 : un fichier sans ModelSignature doit être ignoré par une voiture du mode nouveau, avec l'avertissement nommant les deux modes ({warning})");
            // Le fichier régénéré pour la voiture basculée porte sa signature et ne sert plus l'historique.
            string regenerated = Path.Combine(folder, "new.optimal.json");
            OptimalTrajectoryFile.Save(regenerated, Trajectory(modern));
            OptimalTrajectory loaded = OptimalTrajectoryFile.Load(regenerated);
            Require(loaded.ModelSignature == modern && OptimalTrajectoryFile.IsUsable(loaded, modern, out _) && !OptimalTrajectoryFile.IsUsable(loaded, "legacy", out _),
                "H6 : la signature du fichier régénéré ne survit pas à l'écriture ou ne distingue pas les modes");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    internal static bool AllZero(Simulation.PhysicsModelState state) =>
        state.WheelTravelMeters.Concat(state.WheelTravelRateMps).Concat(state.CarcassDeflectionMeters).Concat(state.CarcassTwistRadians)
            .Concat(state.MountCompliance).All(value => value == 0f) && state.SubRateSeconds == 0d && state.SubRatePhase == 0;

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
    }

    private static void ExpectInvalid(Action action, string message) => Require(Throws<InvalidDataException>(action), message);

    // ---- C2 --------------------------------------------------------------------------------------------------------

    /// <summary>Solveur d'adversaire du mode nouveau qui note le pas de chaque appel à <see cref="Step"/>.</summary>
    private sealed class StepProbe(VehicleSimulator inner) : IVehicleSimulation, IPhysicsModelSource
    {
        public readonly List<float> Steps = [];
        public int PhysicsModelRevision => inner.PhysicsModelRevision;
        public VehicleFrame Reset(in VehicleSpawn spawn) { Steps.Clear(); return inner.Reset(in spawn); }
        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command) { Steps.Add(fixedDeltaSeconds); return inner.Step(fixedDeltaSeconds, in command); }
    }

    /// <summary>Mesure la planification réelle de la session : appels de pas par tick, pas par adversaire, pas en ticks entiers.</summary>
    private static (int[] PerTick, int[] StepsPerCar, int[] Histogram, int MaxDt) MeasureSchedule(VehicleSpecs specs, int hz, int opponents, int ticks)
    {
        SimulationRate rate = new(hz);
        StepProbe[] probes = [.. Enumerable.Range(0, opponents).Select(_ => new StepProbe(Solver(specs, opponent: true)))];
        IDriverCommandSource still = new AdversairesScenarios.ConstantDriver(new DriverInputs { Brake = 1f, RequestedGear = 1 });
        PhysicsSession session = new(Solver(specs, opponent: false), still, rate: rate);
        for (int i = 0; i < opponents; i++) session.AddOpponent(probes[i], still, AdversairesScenarios.Pose(specs, 0f, 200f * (i + 1)));
        session.ConfigureOpponentWorkers(0);
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        Require(session.Scheduler is { } scheduler && Enumerable.Range(0, opponents).All(scheduler.IsScheduled),
            "la session ne planifie pas les adversaires du mode nouveau");
        int[] perTick = new int[ticks], histogram = new int[8];
        int calls = 0, maxDt = 0;
        for (int tick = 0; tick < ticks; tick++)
        {
            session.Advance();
            int total = probes.Sum(probe => probe.Steps.Count);
            perTick[tick] = total - calls;
            calls = total;
        }
        foreach (StepProbe probe in probes)
            foreach (float dt in probe.Steps)
            {
                int dtTicks = (int)MathF.Round(dt / rate.StepDeltaSeconds);
                Require(dt == dtTicks * rate.StepDeltaSeconds, $"pas {dt:R} s qui n'est pas un nombre entier de ticks de {rate.StepDeltaSeconds:R} s");
                histogram[Math.Min(dtTicks, histogram.Length - 1)]++;
                maxDt = Math.Max(maxDt, dtTicks);
            }
        return (perTick, [.. probes.Select(probe => probe.Steps.Count)], histogram, maxDt);
    }

}
