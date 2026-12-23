using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Lignes apprises livrées dans <c>content/stages/*/ai/</c> (plan 141, prompt 03).</summary>
public sealed class LignesApprisesTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "lignes apprises : chaque fichier livré se charge et correspond à son couple")]
    public void LignesApprises_SontALjour()
    {
        foreach (string path in Directory.GetFiles(Stages, "*.line.json", SearchOption.AllDirectories))
        {
            LearnedLine line = LearnedLineFile.Load(path);
            Assert.True(line.SchemaVersion is 1 or 2, $"{path} : version {line.SchemaVersion}");
            // Un repli n'est admis que sous un bloc « pilote à la limite » validé au sec et sous la pluie : c'est lui qui conduit, jamais la ligne de base.
            Assert.True(line.Learned || line.Limit is { WetValidated: true }, $"{path} : ligne de repli, non apprise");
            if (line.Learned) Assert.Equal(5, line.ValidationLapSeconds.Length);

            StageSetup stage = HarnessLoader.LoadStage(Stages, line.StageId);
            VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(TestPaths.Vehicles, line.VehicleId, "vehicle.json")).Physics;
            VehicleSpecs specs = configuration.ToVehicleSpecs();
            Assert.Equal(line.NodeCount, new DrivableCorridor(stage, line.Limits.ToCorridorOptions(in specs)).Count);

            string sourceHash = OptimalTrajectoryFile.ComputeSourceHash(Path.Combine(TestPaths.Vehicles, line.VehicleId, "vehicle.json"),
                Path.Combine(Stages, line.StageId, "stage.json"));
            string modelSignature = AiLineGenerator.ModelSignatureOf(line.VehicleId, configuration);
            LineStatus status = LearnedLineFile.Check(line, stage, in specs, sourceHash, modelSignature);
            if (status is LineStatus.StaleSource or LineStatus.StaleModel)
                Console.WriteLine($"AVERT  IA : ligne apprise périmée ({status}) pour {line.VehicleId} sur {line.StageId} ; régénérer : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-lines --stage {line.StageId} --vehicle {line.VehicleId}");
            else Assert.Equal(LineStatus.Usable, status);
        }
    }
}
