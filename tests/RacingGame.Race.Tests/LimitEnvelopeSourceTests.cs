using System.Text.Json.Nodes;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 143, prompt 02 : résolution des enveloppes du pilote à la limite (contenu, cache, mesure) ; la mesure est une fonction injectée.</summary>
public sealed class LimitEnvelopeSourceTests
{
    private const string VehicleId = "porsche_992_gt3_cup";

    private sealed class Rig : IDisposable
    {
        public readonly VehicleSpecs Specs;
        public readonly VehicleConfiguration Configuration;
        public readonly string Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ai-env-"));
        public readonly List<string> Warnings = [];
        public int Measures;
        public readonly string Content, Cache, VehicleJson;

        public Rig()
        {
            string vehicleJson = Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", VehicleId, "vehicle.json");
            Configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
            Specs = Configuration.ToVehicleSpecs();
            Content = Path.Combine(Root, "content");
            Cache = Path.Combine(Root, "cache");
            Directory.CreateDirectory(Path.Combine(Content, "vehicles", VehicleId));
            VehicleJson = Path.Combine(Content, "vehicles", VehicleId, "vehicle.json");
            File.Copy(vehicleJson, VehicleJson);
        }

        public string? Disk(string relative) { string path = Path.Combine(Content, relative); return File.Exists(path) ? path : null; }
        public LimitEnvelopeData? Measure(VehicleSpecs _) { Measures++; return Data(); }
        public LimitEnvelopeSource Source(Func<VehicleSpecs, LimitEnvelopeData?>? measure = null) => new(Disk, Cache, measure ?? Measure, Warnings.Add);
        public string ContentFile => LimitEnvelopeFile.PathFor(Path.Combine(Content, "vehicles"), VehicleId, Specs.TireCompoundName);
        public string CacheFile => Path.Combine(Cache, "envelopes", VehicleId, LimitEnvelopeSource.CacheFileName(Specs.TireCompoundName, Specs.MassKg));

        public LimitEnvelopeRecord Record(int? revision = null, string? compound = null, float? mass = null) => new()
        {
            ProbeRevision = revision ?? LimitRevisions.Current.Probe, VehicleId = VehicleId, Compound = compound ?? Specs.TireCompoundName, MassKg = mass ?? Specs.MassKg,
            PhysicsHash = LimitFingerprint.Physics(VehicleJson),
            ModelSignature = PhysicsModelSignature.Build([new PhysicsModelCar(VehicleId, PhysicsModelConfiguration.RevisionOf(Configuration))]),
            Data = Data(),
        };

        public void Dispose() { try { Directory.Delete(Root, true); } catch (IOException) { } }
    }

    /// <summary>Tables minimales mais valides : deux vitesses.</summary>
    private static LimitEnvelopeData Data()
    {
        int nv = 2, nl = LimitEnvelope.Levels.Length, na = LimitEnvelope.LateralStations;
        return new LimitEnvelopeData
        {
            SpeedsMps = [10f, 50f], BrakeMps2 = [12f, 11.5f], DriveMps2 = [5f, 2f], LateralMps2 = [.. Enumerable.Repeat(12f, nv * nl)],
            SteerRad = [.. Enumerable.Repeat(.01f, nv * nl * na)], SideslipRad = new float[nv * nl * na], Pedal = new float[nv * nl], MaxSpeedMps = 70f,
        };
    }

    [Fact(DisplayName = "IA : LimitEnvelopeSource : contenu valide sans mesure ; contenu absent mesuré, cache écrit puis relu")]
    public void LimitEnvelopeSourceTests_ContenuPuisCache()
    {
        using Rig rig = new();
        LimitEnvelopeFile.Save(rig.ContentFile, rig.Record());
        LimitEnvelopeRecord? fromContent = rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out LineOrigin origin);
        Assert.NotNull(fromContent);
        Assert.Equal(LineOrigin.Content, origin);
        Assert.Equal(0, rig.Measures);
        Assert.Empty(rig.Warnings);

        File.Delete(rig.ContentFile);
        LimitEnvelopeSource first = rig.Source();
        LimitEnvelopeRecord? measured = first.Resolve(VehicleId, in rig.Specs, rig.Configuration, out origin);
        Assert.NotNull(measured);
        Assert.Equal(LineOrigin.Computed, origin);
        Assert.Equal(1, rig.Measures);
        Assert.True(File.Exists(rig.CacheFile), "cache écrit");
        Assert.Same(measured, first.Resolve(VehicleId, in rig.Specs, rig.Configuration, out _));
        Assert.Equal(1, rig.Measures);

        LimitEnvelopeRecord? cached = rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out origin);
        Assert.NotNull(cached);
        Assert.Equal(LineOrigin.Cache, origin);
        Assert.Equal(1, rig.Measures);
        Assert.Equal(LimitFingerprint.Envelope(measured.Data), LimitFingerprint.Envelope(cached.Data));
    }

    [Fact(DisplayName = "IA : LimitEnvelopeSource : révision de la sonde différente dans le contenu puis dans le cache, mesure refaite et cache réécrit")]
    public void LimitEnvelopeSourceTests_Revision()
    {
        using Rig rig = new();
        int stale = LimitRevisions.Current.Probe + 1;
        LimitEnvelopeFile.Save(rig.ContentFile, rig.Record(revision: stale));
        Assert.NotNull(rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out LineOrigin origin));
        Assert.Equal(LineOrigin.Computed, origin);
        Assert.Equal(1, rig.Measures);
        Assert.Single(rig.Warnings);
        Assert.Contains($"révision de la sonde {stale}", rig.Warnings[0]);
        Assert.Equal(LimitRevisions.Current.Probe, LimitEnvelopeFile.Load(rig.CacheFile).ProbeRevision);

        // Cache périmé, contenu absent.
        File.Delete(rig.ContentFile);
        LimitEnvelopeFile.Save(rig.CacheFile, rig.Record(revision: stale));
        rig.Warnings.Clear();
        Assert.NotNull(rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out origin));
        Assert.Equal(LineOrigin.Computed, origin);
        Assert.Equal(2, rig.Measures);
        Assert.Single(rig.Warnings);
        Assert.Contains($"révision de la sonde {stale}", rig.Warnings[0]);
        Assert.Equal(LimitRevisions.Current.Probe, LimitEnvelopeFile.Load(rig.CacheFile).ProbeRevision);
    }

    [Fact(DisplayName = "IA : LimitEnvelopeSource : gomme, masse hors de la plage, fichier tronqué et mesure impossible : même repli, aucune exception")]
    public void LimitEnvelopeSourceTests_Replis()
    {
        using Rig rig = new();
        LimitEnvelopeFile.Save(rig.ContentFile, rig.Record(compound: "autre"));
        Assert.NotNull(rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out _));
        Assert.Equal(1, rig.Measures);

        File.Delete(rig.CacheFile);
        LimitEnvelopeFile.Save(rig.ContentFile, rig.Record(mass: rig.Specs.MassKg * 1.1f));
        Assert.NotNull(rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out _));
        Assert.Equal(2, rig.Measures);

        File.Delete(rig.CacheFile);
        File.WriteAllText(rig.ContentFile, File.ReadAllText(rig.ContentFile)[..120]);
        Assert.NotNull(rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out _));
        Assert.Equal(3, rig.Measures);
        Assert.All(rig.Warnings, w => Assert.Contains("IA : enveloppe", w));

        File.Delete(rig.CacheFile);
        File.Delete(rig.ContentFile);
        Assert.Null(rig.Source(_ => null).Resolve(VehicleId, in rig.Specs, rig.Configuration, out _));
        Assert.False(File.Exists(rig.CacheFile));
    }

    [Theory(DisplayName = "IA : LimitEnvelopeSource : une table écrite null dans le fichier est un fichier illisible, mesure refaite, aucune exception")]
    [InlineData("speedsMps")]
    [InlineData("brakeMps2")]
    [InlineData("driveMps2")]
    [InlineData("lateralMps2")]
    [InlineData("steerRad")]
    [InlineData("sideslipRad")]
    [InlineData("pedal")]
    public void LimitEnvelopeSourceTests_TableNulle(string table)
    {
        using Rig rig = new();
        LimitEnvelopeFile.Save(rig.ContentFile, rig.Record());
        JsonNode record = JsonNode.Parse(File.ReadAllText(rig.ContentFile))!;
        record["data"]![table] = null;
        File.WriteAllText(rig.ContentFile, record.ToJsonString());

        Assert.NotNull(rig.Source().Resolve(VehicleId, in rig.Specs, rig.Configuration, out LineOrigin origin));
        Assert.Equal(LineOrigin.Computed, origin);
        Assert.Contains("illisible", Assert.Single(rig.Warnings));
    }
}
