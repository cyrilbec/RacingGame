using RacingGame.Harness;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 136, prompt 08 : rejeu hybride (contrat-replay.md). Sebring, 60 s, 8 IA, pluie et gomme, un joueur qui rattrape et pousse les IA. Le joueur est
/// re-simulé à partir de ses commandes, des contacts, des cellules de piste et du sillage enregistrés : son état est identique au bit près à chaque pas.
/// Les IA viennent des états enregistrés, interpolés : leur pose reste à moins de 1 cm de la pose publiée pendant la course.
/// </summary>
public sealed class ReplayHybrideTests(ITestOutputHelper output)
{
    private const float MaxOpponentPoseErrorMeters = .01f;
    private const int MinimumContacts = 3;

    private static readonly Lazy<ReplayHybrideScenarios.Result> Race = new(() =>
        ReplayHybrideScenarios.Run(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.ReferenceId,
            TestVehicles.Specs(TestVehicles.ReferenceId), SebringFixture.Stage.Value, seconds: 60));

    [Fact(DisplayName = "replay hybride : course de 60 s contre 8 IA, au moins 3 contacts, pluie et gomme, sans entrée perdue")]
    public void Replay_Course()
    {
        ReplayHybrideScenarios.Result result = Race.Value;
        output.WriteLine(result.ToString());
        Assert.True(result.RaceHasRain && result.RaceHasRubber, "la course doit avoir de la pluie et de la gomme");
        Assert.Equal(60_000, result.Steps);
        Assert.True(result.ContactsWithImpulse >= MinimumContacts, $"{result.ContactsWithImpulse} contacts du joueur enregistrés (au moins {MinimumContacts})");
        Assert.True(result.EffectApplications > 0, "aucun effet de piste des IA enregistré");
        Assert.Equal(0L, result.RecordedDropped);
    }

    [Fact(DisplayName = "replay hybride : l'état du joueur est identique au bit près à chaque pas")]
    public void Replay_JoueurIdentiqueAuBit()
    {
        ReplayHybrideScenarios.Result result = Race.Value;
        Assert.True(result.FirstPlayerMismatchStep < 0,
            $"l'état du joueur diffère au pas {result.FirstPlayerMismatchStep} sur {result.PlayerStatesCompared} (écart de position maximal {result.MaxPlayerPositionErrorMeters} m)");
    }

    [Fact(DisplayName = "replay hybride : la pose des IA, interpolée à chaque pas, reste à moins de 1 cm de l'originale")]
    public void Replay_PoseDesIa()
    {
        ReplayHybrideScenarios.Result result = Race.Value;
        output.WriteLine($"écart maximal de pose des IA : {result.MaxOpponentPoseErrorMeters * 100f:F3} cm (pas {result.MaxOpponentErrorStep}, IA {result.MaxOpponentErrorCar}) sur {result.FreshPoses} poses exactes ; " +
            $"{result.MaxStairErrorMeters * 100f:F3} cm à l'escalier de 550 Hz de la course enregistrée ; {result.OpponentPosesCompared} poses comparées");
        Assert.Equal(60_001 * 8, result.OpponentPosesCompared);
        Assert.True(result.FreshPoses > 60_000 * 8 / 3, $"{result.FreshPoses} poses exactes seulement");
        Assert.True(result.MaxOpponentPoseErrorMeters <= MaxOpponentPoseErrorMeters,
            $"écart de pose des IA {result.MaxOpponentPoseErrorMeters * 100f:F3} cm au pas {result.MaxOpponentErrorStep} (IA {result.MaxOpponentErrorCar}), au plus 1 cm");
    }
}
