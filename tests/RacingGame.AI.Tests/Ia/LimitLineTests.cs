using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Ligne version 2 du pilote à la limite : bloc, verdicts, empreintes (<c>contrat-fichiers.md</c>, § 1, 3, 5).</summary>
public sealed class LimitLineTests
{
    private static readonly LimitCorridor Search = new(.1f, .4f, float.PositiveInfinity, float.PositiveInfinity, true);
    private static readonly LimitCorridor Drive = new(0f, .4f, float.PositiveInfinity, float.PositiveInfinity, true);

    private static LimitLine Build(DrivableCorridor drive, in VehicleSpecs specs)
    {
        int count = drive.Count;
        float[] offsets = new float[count], scale = new float[count], brake = new float[count];
        for (int i = 0; i < count; i++) { offsets[i] = MathF.Sin(i * .37f) * .8f; scale[i] = 1f + (i % 5) * .01f; brake[i] = 1f - (i % 3) * .02f; }
        return new LimitLine
        {
            Revisions = LimitRevisions.Current, Kind = LimitKind.Optimized, PhysicsHash = "p", ModelSignature = "s",
            CourseHash = LimitFingerprint.Course(drive), EnvelopeHash = "e", Compound = specs.TireCompoundName, MassKg = specs.MassKg,
            SearchCorridor = Search, DriveCorridor = Drive, Use = new LimitUse(.95f, .9f, .85f, .8f), SlipTarget = .08f,
            OffsetsMeters = offsets, SpeedScale = scale, BrakeScale = brake, ValidationLapSeconds = [28.4, 28.41],
            HotLapSeconds = [28.2], WetValidated = false,
        };
    }

    private static LearnedLine Learned(LimitLine? limit, int count, in VehicleSpecs specs, string? verdict = null) => new()
    {
        StageId = "oval", VehicleId = "v", SourceHash = "h", ModelSignature = "s", Learned = true, NodeCount = count,
        LineOffsetsMeters = new float[count], SpeedScale = Enumerable.Repeat(1f, count).ToArray(), Pace = .8f, SearchPace = .8f, WarmupLaps = 1,
        Capability = new DriverCapability([1.1f, 2.2f, 3.3f], [4.4f, 5.5f, 6.6f], .91f, 1.2e-4f, 77.7f),
        SearchLapSeconds = 28.1, RegularLapSeconds = 30.5, Iterations = 3, Limit = limit, LimitVerdict = verdict,
    };

    [Fact(DisplayName = "ligne v2 : aller-retour exact avec bloc limit ; un fichier de version 1 se lit avec Limit nul")]
    public void Limit_RoundTripsExactly_and_V1_ReadsWithoutBlock()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DrivableCorridor drive = new(stage, Drive.ToOptions(in specs));
        LimitLine limit = Build(drive, in specs);
        LearnedLine line = Learned(limit, drive.Count, in specs);
        string directory = Path.Combine(Path.GetTempPath(), "rg-limit-" + Environment.ProcessId.ToString());
        string path = Path.Combine(directory, "ai", "v.line.json");
        try
        {
            LearnedLineFile.Save(path, line);
            LearnedLine back = LearnedLineFile.Load(path);
            Assert.Equal(LearnedLineFile.Serialize(line), LearnedLineFile.Serialize(back));
            Assert.Equal(limit.OffsetsMeters.Select(BitConverter.SingleToInt32Bits), back.Limit!.OffsetsMeters.Select(BitConverter.SingleToInt32Bits));
            Assert.Equal(limit.Use, back.Limit!.Use);
            Assert.Equal(limit.Revisions, back.Limit!.Revisions);
            Assert.Equal(limit.DriveCorridor, back.Limit!.DriveCorridor);
            Assert.Equal(float.PositiveInfinity, back.Limit!.SearchCorridor.MaxStepMeters);
            Assert.Equal(limit.ValidationLapSeconds, back.Limit!.ValidationLapSeconds);

            // Fichier livré de version 1 : pas de bloc ni de verdict.
            JsonNode node = JsonNode.Parse(File.ReadAllText(path))!;
            node["schemaVersion"] = 1;
            node.AsObject().Remove("limit");
            node.AsObject().Remove("limitVerdict");
            File.WriteAllText(path, node.ToJsonString());
            LearnedLine old = LearnedLineFile.Load(path);
            Assert.Equal(1, old.SchemaVersion);
            Assert.Null(old.Limit);
            Assert.Equal(LineStatus.Usable, LearnedLineFile.Check(old, stage, in specs, "h", "s"));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact(DisplayName = "ligne v2 : l'énergie hybride fait l'aller-retour, vaut 0 si le fichier ne la dit pas et arrive aux gains du pilote")]
    public void HybridKilojoules_RoundTrips_and_ReachesGains()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DrivableCorridor drive = new(stage, Drive.ToOptions(in specs));
        LimitLine limit = Build(drive, in specs) with { HybridKilojoules = 245f };
        string json = LearnedLineFile.Serialize(Learned(limit, drive.Count, in specs));
        string file = Path.Combine(Path.GetTempPath(), "rg-hybrid-" + Environment.ProcessId.ToString() + ".line.json");
        try { File.WriteAllText(file, json); LimitLine back = LearnedLineFile.Load(file).Limit!;
        Assert.Equal(245f, back.HybridKilojoules);
        Assert.Equal(245f, back.ToGains().HybridKilojoules);
        Assert.Equal(limit.SlipTarget, back.ToGains().SlipTarget);

        JsonNode node = JsonNode.Parse(json)!;
        node["limit"]!.AsObject().Remove("hybridKilojoules");
        File.WriteAllText(file, node.ToJsonString());
        LimitLine without = LearnedLineFile.Load(file).Limit!;
        Assert.Equal(0f, without.HybridKilojoules);
        Assert.Equal(0f, without.ToGains().HybridKilojoules); }
        finally { File.Delete(file); }
    }

    [Fact(DisplayName = "ligne v2 : LimitLine.Check rend chaque statut, une altération à la fois, dans l'ordre du contrat")]
    public void Check_ReturnsEachStatus_InOrder()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DrivableCorridor drive = new(stage, Drive.ToOptions(in specs));
        LimitLine line = Build(drive, in specs);
        LimitStatus Verdict(LimitLine l, string physics = "p", string signature = "s", string envelope = "e") =>
            LimitLine.Check(l, drive, in specs, physics, signature, envelope);

        Assert.Equal(LimitStatus.Usable, Verdict(line));
        float[] shorter = line.OffsetsMeters[..^1];
        Assert.Equal(LimitStatus.BadSchema, Verdict(line with { OffsetsMeters = shorter }));
        float[] nan = [.. line.SpeedScale];
        nan[3] = float.NaN;
        Assert.Equal(LimitStatus.BadSchema, Verdict(line with { SpeedScale = nan }));
        Assert.Equal(LimitStatus.BadSchema, Verdict(line with { Use = line.Use with { Brake = 1.5f } }));
        Assert.Equal(LimitStatus.StaleRevision, Verdict(line with { Revisions = LimitRevisions.Current with { Pilot = LimitRevisions.Current.Pilot + 1 } }));
        Assert.Equal(LimitStatus.StalePhysics, Verdict(line, physics: "autre"));
        Assert.Equal(LimitStatus.StalePhysics, Verdict(line, signature: "autre"));
        Assert.Equal(LimitStatus.StaleCourse, Verdict(line with { CourseHash = "autre" }));
        Assert.Equal(LimitStatus.StaleEnvelope, Verdict(line, envelope: "autre"));
        Assert.Equal(LimitStatus.OtherConfiguration, Verdict(line with { Compound = "medium" }));
        Assert.Equal(LimitStatus.OtherConfiguration, Verdict(line with { MassKg = specs.MassKg / 1.02f }));
        Assert.Equal(LimitStatus.OtherConfiguration, Verdict(line with { MassKg = specs.MassKg / .95f }));
        Assert.Equal(LimitStatus.Usable, Verdict(line with { MassKg = specs.MassKg / 1.005f }));
    }

    [Fact(DisplayName = "ligne v2 : une révision différente donne StaleRevision, pour Probe, Optimizer et Pilot")]
    public void Revision_OfEachProducer_IsStale()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DrivableCorridor drive = new(stage, Drive.ToOptions(in specs));
        LimitLine line = Build(drive, in specs);
        LimitRevisions current = LimitRevisions.Current;
        foreach (LimitRevisions other in new[] { current with { Probe = current.Probe + 1 }, current with { Optimizer = current.Optimizer + 1 }, current with { Pilot = current.Pilot + 1 } })
            Assert.Equal(LimitStatus.StaleRevision, LimitLine.Check(line with { Revisions = other }, drive, in specs, "p", "s", "e"));
    }

    [Fact(DisplayName = "empreinte physique : insensible aux blancs et à dashboardDisplay, sensible à une valeur de physics")]
    public void Physics_IgnoresLayoutAndDisplay_ButNotPhysics()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rg-physics-" + Environment.ProcessId.ToString());
        Directory.CreateDirectory(directory);
        try
        {
            string Write(string name, string text)
            {
                string path = Path.Combine(directory, name);
                File.WriteAllText(path, text);
                return path;
            }
            string basis = Write("a.json", "{\"physicsModel\":{\"a\":1},\"physics\":{\"mass\":1200.5},\"dashboardDisplay\":{\"x\":1}}");
            string spaced = Write("b.json", "{\n  \"physicsModel\": { \"a\": 1 },\n  \"physics\": {\n    \"mass\": 1200.5\n  },\n  \"dashboardDisplay\": {\"x\": 2}\n}\n");
            string changed = Write("c.json", "{\"physicsModel\":{\"a\":1},\"physics\":{\"mass\":1200.6},\"dashboardDisplay\":{\"x\":1}}");
            string hash = LimitFingerprint.Physics(basis);
            Assert.Equal(hash, LimitFingerprint.Physics(spaced));
            Assert.NotEqual(hash, LimitFingerprint.Physics(changed));
            Assert.Matches("^[0-9a-f]{64}$", hash);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact(DisplayName = "empreinte du couloir : égale pour deux couloirs bâtis pareil, change quand une borne change")]
    public void Course_EqualForSameBuild_ChangesWithBounds()
    {
        StageSetup sebring = HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), "sebring");
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        CorridorOptions options = Drive.ToOptions(in specs);
        string hash = LimitFingerprint.Course(new DrivableCorridor(sebring, options));
        Assert.Equal(hash, LimitFingerprint.Course(new DrivableCorridor(sebring, options)));
        Assert.NotEqual(hash, LimitFingerprint.Course(new DrivableCorridor(sebring, options with { EdgeMarginMeters = options.EdgeMarginMeters + .05f })));
        Assert.NotEqual(hash, LimitFingerprint.Course(new DrivableCorridor(sebring, options with { MaxCurbHeightMeters = .01f })));
    }

    [Fact(DisplayName = "ligne v2 : un JSON tronqué lève seulement les exceptions que AiLineSource rattrape")]
    public void TruncatedJson_ThrowsOnlyCaughtExceptions()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rg-truncated-" + Environment.ProcessId.ToString());
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "v.line.json");
        try
        {
            StageSetup stage = SyntheticStage.Oval();
            VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
            DrivableCorridor drive = new(stage, Drive.ToOptions(in specs));
            string full = LearnedLineFile.Serialize(Learned(Build(drive, in specs), drive.Count, in specs));
            File.WriteAllText(path, full[..(full.Length / 2)]);
            Exception? thrown = Record.Exception(() => LearnedLineFile.Load(path));
            Assert.NotNull(thrown);
            Assert.True(thrown is IOException or InvalidDataException or JsonException or UnauthorizedAccessException, thrown!.GetType().FullName);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact(DisplayName = "ligne v2 : LimitLine.Check refuse une cible de glissement, une énergie hybride ou un tour validé que le pilote ne sait pas lire")]
    public void Check_RejectsGainsOutOfRange()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DrivableCorridor drive = new(stage, Drive.ToOptions(in specs));
        LimitLine line = Build(drive, in specs);
        LimitStatus Verdict(LimitLine l) => LimitLine.Check(l, drive, in specs, "p", "s", "e");

        Assert.Equal(LimitStatus.Usable, Verdict(line with { HybridKilojoules = 245f, SlipTarget = .06f }));
        foreach (float slip in new[] { float.NaN, 0f, -.08f, 1.5f, float.PositiveInfinity })
            Assert.Equal(LimitStatus.BadSchema, Verdict(line with { SlipTarget = slip }));
        foreach (float kilojoules in new[] { float.NaN, -1f, float.PositiveInfinity })
            Assert.Equal(LimitStatus.BadSchema, Verdict(line with { HybridKilojoules = kilojoules }));
        foreach (double seconds in new[] { double.NaN, 0d, -3d, double.PositiveInfinity })
            Assert.Equal(LimitStatus.BadSchema, Verdict(line with { ValidationLapSeconds = [28.4, seconds] }));
        Assert.Equal(LimitStatus.Usable, Verdict(line with { ValidationLapSeconds = [] }));
    }

    [Fact(DisplayName = "ligne v2 : l'écriture remplace le fichier d'un coup, un lecteur qui l'a ouvert garde l'ancien contenu et aucun fichier temporaire ne reste")]
    public void Save_ReplacesTheFileInOneMove()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DrivableCorridor drive = new(stage, Drive.ToOptions(in specs));
        LearnedLine first = Learned(Build(drive, in specs), drive.Count, in specs), second = first with { StageId = "autre" };
        string directory = Path.Combine(Path.GetTempPath(), "rg-atomic-" + Environment.ProcessId.ToString());
        string path = Path.Combine(directory, "ai", "v.line.json");
        try
        {
            LearnedLineFile.Save(path, first);
            using (FileStream reader = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                LearnedLineFile.Save(path, second);
                using StreamReader text = new(reader);
                Assert.Equal(LearnedLineFile.Serialize(first), text.ReadToEnd());
            }
            Assert.Equal("autre", LearnedLineFile.Load(path).StageId);
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp"));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact(DisplayName = "enveloppe : une écriture refusée (cible tenue par un lecteur) ne laisse aucun fichier temporaire dans le cache")]
    public void EnvelopeSave_Refused_LeavesNoTemporaryFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rg-env-refused-" + Environment.ProcessId.ToString());
        string path = Path.Combine(directory, "slick-1270.envelope.json");
        LimitEnvelopeRecord record = Envelope();
        try
        {
            LimitEnvelopeFile.Save(path, record);
            using (FileStream reader = new(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.ThrowsAny<Exception>(() => LimitEnvelopeFile.Save(path, record));
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact(DisplayName = "enveloppe : des écritures simultanées du même fichier laissent un fichier lisible, sans fichier temporaire")]
    public void EnvelopeSave_Concurrent_LeavesAReadableFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rg-env-concurrent-" + Environment.ProcessId.ToString());
        string path = Path.Combine(directory, "slick-1270.envelope.json");
        LimitEnvelopeRecord record = Envelope();
        try
        {
            Thread[] writers = new Thread[8];
            List<Exception> unexpected = [];
            for (int w = 0; w < writers.Length; w++)
            {
                writers[w] = new Thread(() =>
                {
                    for (int n = 0; n < 25; n++)
                    {
                        // Sous Windows le remplacement d'un fichier qu'un autre fil remplace peut être refusé : la source le rattrape. Le fichier temporaire, lui, ne doit
                        // pas être partagé : aucune écriture ne doit être refusée à l'ouverture.
                        try { LimitEnvelopeFile.Save(path, record); }
                        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                        {
                            if (exception.StackTrace?.Contains("CreateFile", StringComparison.Ordinal) == true) lock (unexpected) unexpected.Add(exception);
                        }
                    }
                });
                writers[w].Start();
            }
            foreach (Thread writer in writers) writer.Join();
            Assert.Empty(unexpected);
            Assert.Equal(record.VehicleId, LimitEnvelopeFile.Load(path).VehicleId);
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact(DisplayName = "empreinte physique : un vehicle.json avec marque d'ordre des octets, que le chargeur du véhicule accepte, a la même empreinte")]
    public void Physics_IgnoresTheByteOrderMark()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rg-bom-" + Environment.ProcessId.ToString());
        Directory.CreateDirectory(directory);
        try
        {
            string plain = Path.Combine(directory, "a.json"), marked = Path.Combine(directory, "b.json");
            const string Json = "{\"physicsModel\":{\"a\":1},\"physics\":{\"mass\":1200.5}}";
            File.WriteAllText(plain, Json, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.WriteAllText(marked, Json, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            Assert.Equal(LimitFingerprint.Physics(plain), LimitFingerprint.Physics(marked));
        }
        finally { Directory.Delete(directory, true); }
    }

    private static LimitEnvelopeRecord Envelope() => new()
    {
        ProbeRevision = LimitRevisions.Current.Probe, VehicleId = "v", PhysicsHash = "p", ModelSignature = "s", Data = LimitFixtures.Envelope().Data,
    };
}
