using RacingGame.Harness;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>Plan 138, prompt 04 (contrat-prediction.md, section 4) : une IA de Sebring pendant 150 s sur le réseau de référence, M0, M1 et M2.</summary>
public sealed class PredictionTests(ITestOutputHelper output)
{
    private static readonly Lazy<PredictionScenarios.Result> Run = new(PredictionScenarios.Derive);

    private void Report()
    {
        foreach (PredictionScenarios.ModelResult r in new[] { Run.Value.M0, Run.Value.M1, Run.Value.M2 })
            output.WriteLine($"{r.Model} : max {r.MaxMeters:F3} m, p99 {r.P99Meters:F3} m, lacet max {r.MaxYawDegrees:F2} deg, sauts {r.Snaps}");
        output.WriteLine($"livres {Run.Value.Delivered}, perdus {Run.Value.Lost}, vitesse max {Run.Value.MaxSpeedMps:F1} m/s");
    }

    [Fact(DisplayName = "prédiction : le modèle retenu reste à moins de 0,5 m de la vraie position de 5 s à 150 s")]
    public void ModeleRetenuSousLeSeuil()
    {
        Report();
        PredictionScenarios.ModelResult chosen = Run.Value.Of(RemoteCarPredictor.Model);
        Assert.True(chosen.MaxMeters < .5, $"prédiction {Run.Value.M1.MaxMeters:F3} m pour M1, {Run.Value.M2.MaxMeters:F3} m pour M2 (M0 {Run.Value.M0.MaxMeters:F3} m)");
        Assert.Equal(0, chosen.Snaps);
    }

    [Fact(DisplayName = "prédiction : le modèle retenu est M1 sauf si M2 fait mieux de plus de 2 cm")]
    public void ChoixDuModele()
    {
        PredictionScenarios.ModelResult best = Run.Value.M2.MaxMeters < Run.Value.M1.MaxMeters - .02 ? Run.Value.M2 : Run.Value.M1;
        Assert.Equal(RemoteCarPredictor.Model, best.Model);
    }

    [Fact(DisplayName = "prédiction : deux exécutions donnent les mêmes écarts au bit près")]
    public void Deterministe()
    {
        PredictionScenarios.Result again = PredictionScenarios.Derive();
        Assert.Equal(Run.Value.M0.Checksum, again.M0.Checksum);
        Assert.Equal(Run.Value.M1.Checksum, again.M1.Checksum);
        Assert.Equal(Run.Value.M2.Checksum, again.M2.Checksum);
    }
}
