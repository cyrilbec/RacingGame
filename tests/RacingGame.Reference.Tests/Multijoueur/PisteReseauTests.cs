using RacingGame.Harness;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>Plan 139, prompt 02 (contrat-piste.md, sections 3 à 6) : la piste du serveur, les journaux des clients et les cellules qui font foi, sous pluie et gomme.</summary>
public sealed class PisteReseauTests(ITestOutputHelper output)
{
    private static readonly Lazy<PisteReseauScenarios.Result> Run = new(PisteReseauScenarios.Run);

    [Fact(DisplayName = "piste réseau : chaque client voit la gomme que seule la voiture de l'autre a posée")]
    public void GommeDeLAutre()
    {
        PisteReseauScenarios.Result r = Run.Value;
        output.WriteLine($"cellules seules {string.Join("/", r.OnlyCells)}, gomme vue {string.Join("/", r.OtherRubber.Select(v => v.ToString("G6")))}");
        Assert.All(r.OnlyCells, n => Assert.True(n > 0, $"{n} cellules où seule l'autre voiture est passée"));
        Assert.All(r.OtherRubber, sum => Assert.True(sum > 0, $"gomme vue : {sum}"));
    }

    [Fact(DisplayName = "piste réseau : gomme envoyée à 2 ε 0,1 s après livraison ; eau finale à 0,05 mm (99,9e centile)")]
    public void CellulesQuiFontFoi()
    {
        PisteReseauScenarios.Result r = Run.Value;
        output.WriteLine($"écart gomme {string.Join("/", r.RubberGap.Select(v => v.ToString("G4")))} sur {string.Join("/", r.RubberChecked)} cellules ; "
            + $"eau finale : 99,9e centile {string.Join("/", r.WaterP999Meters.Select(v => (v * 1000).ToString("G4") + " mm"))}, au-delà de 0,2 mm {string.Join("/", r.WaterOver02)} sur {string.Join("/", r.WaterChecked)} cellules ; "
            + $"octets par client et par seconde {string.Join("/", r.PayloadBytesPerSecond.Select(v => v.ToString("F0")))} (journaux {string.Join("/", r.JournalBytesPerSecond.Select(v => v.ToString("F0")))}, cellules {string.Join("/", r.CellBytesPerSecond.Select(v => v.ToString("F0")))}) ; "
            + $"{r.CellsSent} cellules envoyées en {r.ServerCellMessages} messages, {r.CellBacklogSteps} pas retenus, grilles {r.RubberCells}/{r.WaterCells}");
        Assert.All(r.RubberChecked, n => Assert.True(n > 0, $"{n} cellules de gomme comparées"));
        Assert.All(r.WaterChecked, n => Assert.True(n > 0, $"{n} cellules d'eau comparées"));
        Assert.All(r.RubberGap, gap => Assert.True(gap <= 2 * PisteReseauScenarios.RubberEpsilon, $"écart de gomme {gap}"));
        Assert.All(r.WaterP999Meters, gap => Assert.True(gap <= 5e-5f, $"écart d'eau, 99,9e centile : {gap * 1000} mm"));
        for (int h = 0; h < r.WaterOver02.Length; h++)
            Assert.True(r.WaterOver02[h] <= r.WaterChecked[h] * 1e-4, $"{r.WaterOver02[h]} cellules d'eau au-delà de 0,2 mm sur {r.WaterChecked[h]}");
    }

    [Fact(DisplayName = "piste réseau : aucun message ignoré, aucun effet ni message perdu, 60 s de pas faits")]
    public void RienDePerdu()
    {
        PisteReseauScenarios.Result r = Run.Value;
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Assert.Equal(0, r.Rejected);
        Assert.Equal(0, r.Overflow);
        Assert.Equal(PisteReseauScenarios.Seconds * PisteReseauScenarios.Hz, r.ServerSteps);
        // Les clients règlent leur cadence sur l'horloge du serveur (conditions de référence, gigue) : à quelques dizaines de pas près.
        Assert.All(r.Steps, n => Assert.InRange(n, 0.998 * PisteReseauScenarios.Seconds * PisteReseauScenarios.Hz, 1.002 * PisteReseauScenarios.Seconds * PisteReseauScenarios.Hz));
    }

    [Fact(DisplayName = "piste réseau : 0 octet alloué par pas, serveur et clients, après 5 s")]
    public void ZeroAllocation() => Assert.All(Run.Value.AllocatedBytes, n => Assert.Equal(0, n));

    [Fact(DisplayName = "piste réseau : octets de charge utile reçus par client et par seconde (relevé)")]
    public void OctetsParSeconde()
    {
        PisteReseauScenarios.Result r = Run.Value;
        output.WriteLine($"octets par client et par seconde : {string.Join("/", r.PayloadBytesPerSecond.Select(v => v.ToString("F0")))} "
            + $"dont journaux {string.Join("/", r.JournalBytesPerSecond.Select(v => v.ToString("F0")))} et cellules {string.Join("/", r.CellBytesPerSecond.Select(v => v.ToString("F0")))} ; "
            + $"serveur : journaux {r.ServerJournalBytes}, cellules {r.ServerCellBytes}");
        Assert.All(r.PayloadBytesPerSecond, bytes => Assert.True(bytes > 0));
    }
}
