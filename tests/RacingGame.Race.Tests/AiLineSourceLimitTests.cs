using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 143, prompt 06, L7 et L7b : les trois crans du pilote à la limite (bloc du contenu, ligne calculée sur place, pilote historique) sur l'ovale synthétique.</summary>
public sealed class AiLineSourceLimitTests
{
    private const string StageId = "oval", VehicleId = "porsche_992_gt3_cup";
    private const string Command = "--ai-limit --stage oval --vehicle porsche_992_gt3_cup";

    private sealed class Workspace : IDisposable
    {
        public readonly StageSetup Stage = SyntheticStage.Oval();
        public readonly VehicleSpecs Specs;
        public readonly VehicleConfiguration Configuration;
        public readonly string Root, Content, Cache, VehicleJson;
        public readonly List<string> Warnings = [];

        public Workspace()
        {
            string client = Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", VehicleId);
            Configuration = VehicleConfigLoader.LoadPackage(Path.Combine(client, "vehicle.json")).Physics;
            Specs = Configuration.ToVehicleSpecs();
            Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ai-limit-"));
            Content = Path.Combine(Root, "content");
            Cache = Path.Combine(Root, "cache");
            SyntheticStage.WriteOval(Path.Combine(Content, "stages", StageId));
            string vehicle = Path.Combine(Content, "vehicles", VehicleId);
            Directory.CreateDirectory(Path.Combine(vehicle, "ai"));
            VehicleJson = Path.Combine(vehicle, "vehicle.json");
            File.Copy(Path.Combine(client, "vehicle.json"), VehicleJson);
            // Tables livrées de la Cup, au cachet de la physique du jour : ces tests portent sur la résolution, pas sur la fraîcheur du contenu livré,
            // que LignesApprisesTests et --ai-recompute --status signalent.
            LimitEnvelopeRecord delivered = LimitEnvelopeFile.Load(Path.Combine(client, "ai", "slick.envelope.json"));
            LimitEnvelopeFile.Save(Path.Combine(vehicle, "ai", "slick.envelope.json"), delivered with
            {
                ProbeRevision = LimitRevisions.Current.Probe, MassKg = Specs.MassKg,
                PhysicsHash = LimitFingerprint.Physics(VehicleJson), ModelSignature = AiLineGenerator.ModelSignatureOf(VehicleId, Configuration)
            });
        }

        public string? Disk(string relative) { string path = Path.Combine(Content, relative); return File.Exists(path) ? path : null; }
        public string LinePath => LearnedLineFile.PathFor(Path.Combine(Content, "stages"), StageId, VehicleId);

        public AiLineSource Source() => new(Disk, Cache, Warnings.Add, new LimitEnvelopeSource(Disk, Cache, _ => throw new InvalidOperationException("mesure interdite"), Warnings.Add));
        public LimitPlan? Resolve(AiLineSource source) => source.ResolveLimit(Stage, StageId, VehicleId, in Specs, Configuration);
        public LearnedLine Carrier(AiLineSource source) => LearnedLineFile.Load(source.LimitCachePath(StageId, VehicleId));

        /// <summary>Un bloc valide : celui que la source calcule sur place, avec le cran voulu ; le cache de ce calcul est effacé.</summary>
        public LimitLine ComputedBlock(LimitKind kind = LimitKind.Optimized)
        {
            AiLineSource source = Source();
            Assert.NotNull(Resolve(source));
            LimitLine block = Carrier(source).Limit! with { Kind = kind };
            File.Delete(source.LimitCachePath(StageId, VehicleId));
            Warnings.Clear();
            return block;
        }

        /// <summary>Pose un bloc dans le fichier de cache.</summary>
        public void WriteCache(LimitLine block)
        {
            AiLineSource source = Source();
            Assert.NotNull(Resolve(source));
            string path = source.LimitCachePath(StageId, VehicleId);
            LearnedLineFile.Save(path, LearnedLineFile.Load(path) with { Limit = block });
            Warnings.Clear();
        }

        public void WriteContent(LimitLine? block, string? verdict = null)
        {
            LearnedLine line = new AiLineSource(Disk, Cache + "-historique").Resolve(Stage, StageId, VehicleId, in Specs, Configuration, out _);
            LearnedLineFile.Save(LinePath, line with { Limit = block, LimitVerdict = verdict });
        }

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    [Fact(DisplayName = "IA : pilote à la limite : sans bloc, ligne optimisée calculée avec un avertissement, écrite dans le cache et relue sans avertissement")]
    public void AiLineSourceLimit_CalculeSurPlaceEtCache()
    {
        using Workspace w = new();
        AiLineSource first = w.Source();
        LimitPlan plan = Assert.IsType<LimitPlan>(w.Resolve(first));
        Assert.Equal(LimitKind.Optimized, plan.Kind);
        Assert.Equal(LineOrigin.Computed, plan.Origin);
        string warning = Assert.Single(w.Warnings);
        Assert.Contains(Command, warning);
        Assert.Equal(LimitRevisions.Current, w.Carrier(first).Limit!.Revisions);
        Assert.Same(plan, w.Resolve(first));

        w.Warnings.Clear();
        LimitPlan cached = Assert.IsType<LimitPlan>(w.Resolve(w.Source()));
        Assert.Equal(LineOrigin.Cache, cached.Origin);
        Assert.Empty(w.Warnings);
    }

    [Fact(DisplayName = "IA : pilote à la limite : un bloc valide du contenu donne le cran 1 ou 2 de son type, sans avertissement")]
    public void AiLineSourceLimit_BlocValide()
    {
        using Workspace w = new();
        LimitLine computed = w.ComputedBlock();
        foreach (LimitKind kind in new[] { LimitKind.Refined, LimitKind.Optimized })
        {
            w.WriteContent(computed with { Kind = kind });
            LimitPlan plan = Assert.IsType<LimitPlan>(w.Resolve(w.Source()));
            Assert.Equal(kind, plan.Kind);
            Assert.Equal(LineOrigin.Content, plan.Origin);
            Assert.Empty(w.Warnings);
        }
    }

    [Fact(DisplayName = "IA : pilote à la limite : une empreinte altérée donne la ligne calculée et un avertissement")]
    public void AiLineSourceLimit_EmpreinteAlteree()
    {
        using Workspace w = new();
        w.WriteContent(w.ComputedBlock() with { PhysicsHash = "altérée" });
        LimitPlan plan = Assert.IsType<LimitPlan>(w.Resolve(w.Source()));
        Assert.Equal(LimitKind.Optimized, plan.Kind);
        Assert.Equal(LineOrigin.Computed, plan.Origin);
        string warning = Assert.Single(w.Warnings);
        Assert.Contains(nameof(LimitStatus.StalePhysics), warning);
        Assert.Contains(Command, warning);
    }

    [Fact(DisplayName = "IA : pilote à la limite : spéciale ouverte, verdict à jour ou fichier illisible donnent le pilote historique, sans exception")]
    public void AiLineSourceLimit_PiloteHistorique()
    {
        using Workspace w = new();
        // Spéciale ouverte : aucun avertissement, aucun calcul.
        LimitPlan? open = w.Source().ResolveLimit(SyntheticStage.Chicane(), "chicane", VehicleId, in w.Specs, w.Configuration);
        Assert.Null(open);
        Assert.Empty(w.Warnings);

        // Verdict aux révisions et empreintes courantes : pilote historique sans avertissement.
        LimitEnvelopeRecord envelope = LimitEnvelopeFile.Load(Path.Combine(w.Content, "vehicles", VehicleId, "ai", "slick.envelope.json"));
        string course = LimitFingerprint.Course(new DrivableCorridor(w.Stage, new CorridorOptions { KeepPinches = true }));
        string stamp = LimitFingerprint.Stamp(LimitFingerprint.Physics(w.VehicleJson), LimitFingerprint.Envelope(envelope.Data), course);
        w.WriteContent(null, "relais invalide au tour 3 " + stamp);
        Assert.Null(w.Resolve(w.Source()));
        Assert.Empty(w.Warnings);

        // Verdict d'une autre révision : la ligne est calculée, avec un avertissement.
        w.WriteContent(null, "relais invalide au tour 3 " + stamp.Replace("[révisions ", "[révisions 9"));
        Assert.NotNull(w.Resolve(w.Source()));
        Assert.Single(w.Warnings);

        // Fichier illisible : pilote historique et un avertissement.
        w.Warnings.Clear();
        File.WriteAllText(w.LinePath, "{ pas du json");
        Assert.Null(w.Resolve(w.Source()));
        Assert.Contains(w.Warnings, message => message.Contains("illisible") && message.Contains(Command));
    }

    [Theory(DisplayName = "IA : pilote à la limite : un fichier de ligne aux valeurs impossibles (table nulle, capacité refusée) est illisible : pilote historique et ligne de repli, sans exception")]
    [InlineData("""{ "lineOffsetsMeters": null }""")]
    [InlineData("""{ "speedScale": null }""")]
    [InlineData("""{ "capability": null }""")]
    [InlineData("""{ "capability": { "accelerationMps2": null, "decelerationMps2": [1, 1], "lateralBaseG": 1, "lateralPerSpeedSqG": 0, "maxSpeedMps": 90 } }""")]
    [InlineData("""{ "capability": { "accelerationMps2": [1], "decelerationMps2": [1, 1], "lateralBaseG": 1, "lateralPerSpeedSqG": 0, "maxSpeedMps": 90 } }""")]
    public void AiLineSourceLimit_FichierAuxValeursImpossibles(string patch)
    {
        using Workspace w = new();
        w.WriteContent(w.ComputedBlock());
        JsonNode line = JsonNode.Parse(File.ReadAllText(w.LinePath))!;
        foreach ((string name, JsonNode? value) in JsonNode.Parse(patch)!.AsObject()) line[name] = value?.DeepClone();
        File.WriteAllText(w.LinePath, line.ToJsonString());
        w.Warnings.Clear();

        AiLineSource source = w.Source();
        Assert.Null(w.Resolve(source));
        Assert.Contains(w.Warnings, message => message.Contains("illisible") && message.Contains(Command));
        LearnedLine fallback = source.Resolve(w.Stage, StageId, VehicleId, in w.Specs, w.Configuration, out LineOrigin origin);
        Assert.NotEqual(LineOrigin.Content, origin);
        Assert.False(fallback.Learned);
    }

    [Fact(DisplayName = "IA : pilote à la limite : sans enveloppe mesurable, pilote historique et un avertissement")]
    public void AiLineSourceLimit_EnveloppeImpossible()
    {
        using Workspace w = new();
        File.Delete(Path.Combine(w.Content, "vehicles", VehicleId, "ai", "slick.envelope.json"));
        AiLineSource source = new(w.Disk, w.Cache, w.Warnings.Add, new LimitEnvelopeSource(w.Disk, w.Cache, _ => null, w.Warnings.Add));
        Assert.Null(w.Resolve(source));
        Assert.Contains(w.Warnings, message => message.Contains("pilote historique") && message.Contains(Command));
    }

    [Theory(DisplayName = "IA : pilote à la limite : une révision périmée du contenu ou du cache donne la ligne calculée, un avertissement qui la nomme, le cache réécrit")]
    [InlineData("Probe", false)]
    [InlineData("Optimizer", false)]
    [InlineData("Pilot", false)]
    [InlineData("Probe", true)]
    [InlineData("Optimizer", true)]
    [InlineData("Pilot", true)]
    public void AiLineSourceLimit_RevisionPerimee(string revision, bool inCache)
    {
        using Workspace w = new();
        LimitRevisions now = LimitRevisions.Current;
        LimitRevisions old = revision switch { "Probe" => now with { Probe = now.Probe + 1 }, "Optimizer" => now with { Optimizer = now.Optimizer + 1 }, _ => now with { Pilot = now.Pilot + 1 } };
        LimitLine stale = w.ComputedBlock() with { Revisions = old };
        if (inCache) w.WriteCache(stale);
        else w.WriteContent(stale);
        w.Warnings.Clear();

        AiLineSource source = w.Source();
        LimitPlan plan = Assert.IsType<LimitPlan>(w.Resolve(source));
        Assert.Equal(LimitKind.Optimized, plan.Kind);
        Assert.Equal(LineOrigin.Computed, plan.Origin);
        string warning = Assert.Single(w.Warnings);
        Assert.Contains(nameof(LimitStatus.StaleRevision), warning);
        Assert.Contains(revision, warning);
        Assert.Contains(Command, warning);
        Assert.Equal(now, w.Carrier(source).Limit!.Revisions);
    }
}
