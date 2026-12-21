using RacingGame.Session;
using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 141, prompt 06, S10 : résolution des lignes d'IA (contenu, cache, repli) sur l'ovale synthétique.</summary>
public sealed class AiLineSourceTests
{
    private const string StageId = "oval", VehicleId = "porsche_992_gt3_cup";

    private static (StageSetup Stage, VehicleSpecs Specs, VehicleConfiguration Configuration, string VehicleJson) Load()
    {
        string vehicleJson = Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", VehicleId, "vehicle.json");
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        return (SyntheticStage.Oval(), configuration.ToVehicleSpecs(), configuration, vehicleJson);
    }

    [Fact(DisplayName = "IA : AiLineSource : repli calculé puis relu du cache, cache périmé recalculé, fichier de contenu valide préféré")]
    public void AiLineSourceTests_Resolution()
    {
        var (stage, specs, configuration, vehicleJson) = Load();
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ai-lines-"));
        string content = Path.Combine(root, "content"), cache = Path.Combine(root, "cache");
        List<string> warnings = [];
        try
        {
            // Contenu absent : aucune empreinte possible, repli sans cache.
            AiLineSource bare = new(_ => null, cache, warnings.Add);
            LearnedLine none = bare.Resolve(stage, StageId, VehicleId, in specs, configuration, out LineOrigin bareOrigin);
            Assert.Equal(LineOrigin.Computed, bareOrigin);
            Assert.False(none.Learned);
            Assert.Equal(AiLineSource.FallbackPace, none.Pace);
            Assert.Same(none, bare.Resolve(stage, StageId, VehicleId, in specs, configuration, out _));

            // Contenu présent (vehicle.json, stage.json) mais sans ligne : repli, écrit dans le cache.
            string stageDirectory = Path.Combine(content, "stages", StageId);
            SyntheticStage.WriteOval(stageDirectory);
            Directory.CreateDirectory(Path.Combine(content, "vehicles", VehicleId));
            File.Copy(vehicleJson, Path.Combine(content, "vehicles", VehicleId, "vehicle.json"));
            string? Disk(string relative) { string path = Path.Combine(content, relative); return File.Exists(path) ? path : null; }
            warnings.Clear();
            AiLineSource first = new(Disk, cache, warnings.Add);
            LearnedLine computed = first.Resolve(stage, StageId, VehicleId, in specs, configuration, out LineOrigin origin);
            string cacheFile = Path.Combine(cache, StageId, VehicleId + ".line.json");
            Assert.Equal(LineOrigin.Computed, origin);
            Assert.True(File.Exists(cacheFile), "fichier de cache écrit");
            Assert.Single(warnings);
            Assert.Contains("--ai-lines --stage oval --vehicle porsche_992_gt3_cup", warnings[0]);

            // Seconde source, même cache : relu.
            warnings.Clear();
            LearnedLine cached = new AiLineSource(Disk, cache, warnings.Add).Resolve(stage, StageId, VehicleId, in specs, configuration, out origin);
            Assert.Equal(LineOrigin.Cache, origin);
            Assert.Empty(warnings);
            Assert.Equal(LearnedLineFile.Serialize(computed), LearnedLineFile.Serialize(cached));

            // Empreinte altérée : recalcul et avertissement.
            LearnedLineFile.Save(cacheFile, cached with { SourceHash = "altérée" });
            new AiLineSource(Disk, cache, warnings.Add).Resolve(stage, StageId, VehicleId, in specs, configuration, out origin);
            Assert.Equal(LineOrigin.Computed, origin);
            Assert.Single(warnings);

            // Fichier de contenu valide : préféré.
            warnings.Clear();
            string contentLine = LearnedLineFile.PathFor(Path.Combine(content, "stages"), StageId, VehicleId);
            LearnedLineFile.Save(contentLine, computed with { Learned = true, Pace = .5f });
            LearnedLine fromContent = new AiLineSource(Disk, cache, warnings.Add).Resolve(stage, StageId, VehicleId, in specs, configuration, out origin);
            Assert.Equal(LineOrigin.Content, origin);
            Assert.Equal(.5f, fromContent.Pace);
            Assert.Empty(warnings);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
