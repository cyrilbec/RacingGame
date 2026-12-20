using RacingGame.Harness;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>Plan 138, prompt 02 (contrat-transport.md, section 4) : deux humains et quatre IA contre un serveur autonome, sans défaut du réseau.</summary>
public sealed class DeuxClientsTests
{
    private static readonly Lazy<DeuxClientsScenarios.Result> Run = new(DeuxClientsScenarios.SansDefaut);

    [Fact(DisplayName = "deux clients : chaque client voit 5 voitures distantes")]
    public void ChaqueClientVoitCinqVoitures() => Assert.All(Run.Value.RemoteCars, count => Assert.Equal(5, count));

    [Fact(DisplayName = "deux clients : l'état reçu de l'autre humain est identique au bit près à l'état publié par son client")]
    public void EtatsIdentiquesAuBit()
    {
        Assert.All(Run.Value.Compared, n => Assert.True(n > 20_000, $"{n} états comparés"));
        Assert.All(Run.Value.Mismatches, n => Assert.Equal(0, n));
        Assert.All(Run.Value.Unmatched, n => Assert.Equal(0, n));
    }

    [Fact(DisplayName = "deux clients : aucun message ignoré, 30 s de pas faits")]
    public void RienDIgnore()
    {
        Assert.All(Run.Value.Dropped, n => Assert.Equal(0, n));
        Assert.Equal(DeuxClientsScenarios.Seconds * DeuxClientsScenarios.Hz, Run.Value.ServerSteps);
        Assert.All(Run.Value.Steps, n => Assert.Equal(DeuxClientsScenarios.Seconds * DeuxClientsScenarios.Hz, n));
    }

    [Fact(DisplayName = "deux clients : 0 octet alloué par pas, serveur et clients, après 5 s")]
    public void ZeroAllocation() => Assert.All(Run.Value.AllocatedBytes, n => Assert.Equal(0, n));
}
