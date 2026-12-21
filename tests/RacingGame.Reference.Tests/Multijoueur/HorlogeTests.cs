using RacingGame.Harness;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>Plan 138, prompt 03 (contrat-transport.md, section 5) : deux horloges à +200 et −200 ppm sur le réseau de référence, 30 minutes, sans physique.</summary>
public sealed class HorlogeTests
{
    private static readonly Lazy<HorlogeScenarios.Result> Run = new(HorlogeScenarios.Derive);

    [Fact(DisplayName = "horloge : après 10 s, l'écart entre le pas serveur vrai et pas local + StepOffset reste à 8 pas ou moins")]
    public void EcartDePas() => Assert.All(Run.Value.MaxStepError, e => Assert.True(e <= 8, $"écart maximal {e} pas"));

    [Fact(DisplayName = "horloge : la cadence reste dans ±0,005")]
    public void CadenceBornee() => Assert.True(Run.Value.MaxAbsRate <= 8.005, $"|Rate| maximal {Run.Value.MaxAbsRate}");

    [Fact(DisplayName = "horloge : synchronisation initiale en moins de 3 s, aucun saut de pas ensuite")]
    public void PasDeSaut()
    {
        Assert.All(Run.Value.SyncSeconds, s => Assert.InRange(s, 0.1, 3));
        Assert.All(Run.Value.OffsetChanges, n => Assert.Equal(0, n));
    }

    [Fact(DisplayName = "horloge : deux exécutions donnent le même résultat au bit près")]
    public void Deterministe()
    {
        HorlogeScenarios.Result again = HorlogeScenarios.Derive();
        Assert.Equal(Run.Value.Checksum, again.Checksum);
        Assert.Equal(Run.Value.Steps, again.Steps);
        Assert.Equal(Run.Value.MaxStepError, again.MaxStepError);
    }
}
