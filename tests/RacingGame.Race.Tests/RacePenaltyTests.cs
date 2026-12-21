using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Contrat-directeur.md, « Pénalités » : départ anticipé et limites de piste.</summary>
public sealed class RacePenaltyTests
{
    private const int Hz = 1000;

    private static long ToStart(RaceRig rig, params (int Car, double Progress)[] grid)
    {
        long start = rig.Director.StartStep;
        for (long s = 1; s <= start; s++) rig.Step(s, grid);
        return start;
    }

    [Fact(DisplayName = "pénalités : départ anticipé au-delà de 0,5 m, une seule fois, +5 000 ms")]
    public void FalseStart_FiresOnceBeyondHalfAMeter()
    {
        RaceRig rig = new(3, Hz);
        for (long s = 1; s <= 100; s++) rig.Step(s, (0, -10), (1, -20));
        rig.Step(101, (0, -10 + 0.4), (1, -20));
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.FalseStart);
        rig.Step(102, (0, -10 + 0.7), (1, -20));
        rig.Step(103, (0, -10 + 3), (1, -20));
        for (long s = 104; s <= 200; s++) rig.Step(s, (0, -10 + 6), (1, -20));
        Assert.Single(rig.Events, e => e.Kind == RaceEventKind.FalseStart);
        Assert.Contains(rig.Events, e => e.Kind == RaceEventKind.FalseStart && e.Subject == 0 && e.Value == 5000 && e.Step == 102);
        Assert.Equal(5000, rig.Standings[^1].Entries.Single(x => x.Participant == 0).PenaltyMs);
    }

    [Fact(DisplayName = "pénalités : pas de départ anticipé une fois les feux éteints")]
    public void FalseStart_NotAfterTheStart()
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (0, -10));
        rig.Step(start + 1, (0, 30));
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.FalseStart);
    }

    // Sorties de piste de n pas à partir du pas donné ; rend le pas du retour sur la piste.
    private static long Excursion(RaceRig rig, long from, int steps, double progress)
    {
        long s = from;
        for (int k = 0; k < steps; k++) rig.StepFull(s++, (1, progress, 30f, 1f));
        rig.StepFull(s, (1, progress, 30f, 0f));
        return s;
    }

    [Fact(DisplayName = "pénalités : 150 pas hors piste sans effet, 200 pas avertissement, troisième avertissement avec pénalité de 5 000 ms")]
    public void TrackLimits_WarningsAndPenalty()
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (1, -20));
        long s = start + 1;
        long back = Excursion(rig, s, 150, 10);
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.Warning);
        back = Excursion(rig, back + 1, 200, 10);
        Assert.Single(rig.Events, e => e.Kind == RaceEventKind.Warning && e.Subject == 1 && e.Value == 1 && e.Step == back);
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.TrackLimitsPenalty);
        back = Excursion(rig, back + 1, 200, 10);
        Assert.Contains(rig.Events, e => e.Kind == RaceEventKind.Warning && e.Value == 2 && e.Step == back);
        back = Excursion(rig, back + 1, 200, 10);
        Assert.Contains(rig.Events, e => e.Kind == RaceEventKind.Warning && e.Value == 3 && e.Step == back);
        Assert.Single(rig.Events, e => e.Kind == RaceEventKind.TrackLimitsPenalty && e.Subject == 1 && e.Value == 5000 && e.Step == back);
    }

    [Fact(DisplayName = "pénalités : sous 0,999 de part hors piste la voiture est sur la piste")]
    public void TrackLimits_ThresholdIsNinetyNineNine()
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (1, -20));
        long s = start + 1;
        for (int k = 0; k < 300; k++) rig.StepFull(s++, (1, 10, 30f, 0.998f));
        rig.StepFull(s, (1, 10, 30f, 0f));
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.Warning);
    }

    [Fact(DisplayName = "pénalités : une voiture arrivée ne compte plus d'avertissement")]
    public void TrackLimits_FinishedCarIsIgnored()
    {
        RaceRig rig = new(1, Hz);
        long start = ToStart(rig, (1, -20));
        long s = start + 1;
        for (double p = -20; p < rig.Length + 5; p += 100) rig.Step(s++, (1, p));
        rig.Step(s++, (1, rig.Length + 5));
        Assert.Contains(rig.Events, e => e.Kind == RaceEventKind.Finished && e.Subject == 1);
        long back = Excursion(rig, s, 300, rig.Length + 5);
        Assert.DoesNotContain(rig.Events, e => e.Kind == RaceEventKind.Warning);
        _ = back;
    }

    [Fact(DisplayName = "pénalités : les pénalités entrent dans le classement final, pas dans le classement en direct")]
    public void Penalties_CountInTheFinalOrderOnly()
    {
        RaceRig rig = new(1, Hz);
        long start = ToStart(rig, (1, -20), (2, -20));
        long s = start + 1;
        // La voiture 2 est pénalisée de 5 s ; elle franchit la ligne 2 s après la voiture 1 : arrivée 2e en direct, 2e au final aussi ;
        // on inverse en donnant la pénalité à la voiture 1 (arrivée 3 s avant la 2) : 1 reste 1re en direct, perd au final.
        rig.Director.AddPenaltyMs(1, 5000);
        for (double p = -20; p < rig.Length + 5; p += 100) rig.Step(s++, (1, p), (2, p - 50));
        rig.Step(s++, (1, rig.Length + 5), (2, rig.Length - 45));
        Assert.Equal(1, rig.Standings[^1].Entries[0].Participant);
        for (int k = 0; k < 3000; k++) rig.Step(s++, (1, rig.Length + 5), (2, rig.Length + 5));
        Assert.Equal(RacePhase.Finished, rig.Standings[^1].Phase);
        Assert.Equal(2, rig.Standings[^1].Entries[0].Participant);
        Assert.Equal(5000, rig.Standings[^1].Entries.Single(x => x.Participant == 1).PenaltyMs);
    }
}
