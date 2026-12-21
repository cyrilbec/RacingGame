using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Contrat-directeur.md, « Drapeaux » : vert, jaune, bleu et damier du joueur.</summary>
public sealed class RaceFlagTests
{
    private const int Hz = 400;

    private static long ToStart(RaceRig rig, params (int Car, double Progress)[] grid)
    {
        long start = rig.Director.StartStep;
        for (long s = 1; s <= start; s++) rig.Step(s, grid);
        return start;
    }

    private static byte LastFlags(RaceRig rig) => rig.Standings[^1].Flags;

    [Fact(DisplayName = "drapeaux : vert de S à S + 3 s - 1, aucun avant le départ")]
    public void Green_ForThreeSecondsAfterTheStart()
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (0, -10));
        Assert.All(rig.Standings.Where(t => t.Step < start), t => Assert.Equal(0, t.Flags));
        Assert.Contains(rig.Standings, t => t.Step == start && (t.Flags & (byte)RaceFlags.Green) != 0);
        rig.Standings.Clear();
        for (long s = start + 1; s < start + 3 * Hz + 400; s++) rig.StepFull(s, (0, -10 + (s - start) * 0.01, 30f, 0f));
        Assert.Contains(rig.Standings, t => t.Step == start + 40 && (t.Flags & (byte)RaceFlags.Green) != 0);
        Assert.Contains(rig.Standings, t => t.Step == start + 3 * Hz - 40 && (t.Flags & (byte)RaceFlags.Green) != 0);
        Assert.Contains(rig.Standings, t => t.Step == start + 3 * Hz + 40 && (t.Flags & (byte)RaceFlags.Green) == 0);
    }

    private static void YellowAt(double aheadMeters, bool expected)
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (0, -10), (1, 100));
        rig.Standings.Clear();
        long s = start + 1;
        // Le joueur roule ; la voiture 1 est arrêtée plus de 2 s juste devant (distance de station donnée).
        double player = 0;
        for (int k = 0; k < 3 * Hz; k++) rig.StepFull(s++, (0, player, 30f, 0f), (1, player + aheadMeters, 0f, 0f));
        rig.Standings.Clear();
        for (int k = 0; k < Hz / 2; k++) rig.StepFull(s++, (0, player, 30f, 0f), (1, player + aheadMeters, 0f, 0f));
        bool yellow = (LastFlags(rig) & (byte)RaceFlags.Yellow) != 0;
        Assert.Equal(expected, yellow);
    }

    [Fact(DisplayName = "drapeaux : jaune à 299 m d'une voiture arrêtée, pas à 301 m")]
    public void Yellow_At299NotAt301()
    {
        YellowAt(299, true);
        YellowAt(301, false);
    }

    [Fact(DisplayName = "drapeaux : un participant retiré est ignoré par le jaune et le bleu, repris il compte de nouveau")]
    public void RemovedParticipantIsIgnoredByFlags()
    {
        RaceRig rig = new(10, Hz);
        double length = rig.Length;
        long start = ToStart(rig, (0, 0), (1, 0), (2, 0));
        long s = start + 1;
        // La voiture 1 est arrêtée 100 m devant le joueur depuis plus de 2 s ; la voiture 2 arrive derrière avec un demi-tour d'avance.
        for (int k = 0; k < 3 * Hz; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 100, 0f, 0f), (2, 0, 40f, 0f));
        for (double p = 100; p < length - 20; p += 100) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 100, 0f, 0f), (2, p, 40f, 0f));
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 100, 0f, 0f), (2, length - 20, 40f, 0f));
        Assert.Contains(rig.Standings, t => (t.Flags & (byte)RaceFlags.Yellow) != 0);
        Assert.Contains(rig.Standings, t => (t.Flags & (byte)RaceFlags.Blue) != 0);
        rig.Director.Remove(1);
        rig.Director.Remove(2);
        Assert.True(rig.Director.IsRemoved(1));
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 100, 0f, 0f), (2, length - 20, 40f, 0f));
        Assert.All(rig.Standings, t => Assert.Equal(0, t.Flags & (byte)(RaceFlags.Yellow | RaceFlags.Blue)));
        rig.Director.Restore(1);
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 100, 0f, 0f), (2, length - 20, 40f, 0f));
        Assert.All(rig.Standings, t => Assert.NotEqual(0, t.Flags & (byte)RaceFlags.Yellow));
    }

    [Fact(DisplayName = "drapeaux : jaune seulement après 2 s lentes, remis à zéro dès 8 m/s")]
    public void Yellow_NeedsTwoSlowSeconds()
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (0, -10), (1, 100));
        long s = start + 1;
        for (int k = 0; k < 2 * Hz - 2; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 50, 0f, 0f));
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 50, 0f, 0f));
        Assert.Contains(rig.Standings, t => (t.Flags & (byte)RaceFlags.Yellow) != 0);
        rig.StepFull(s++, (0, 0, 30f, 0f), (1, 50, 8f, 0f));
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 50, 0f, 0f));
        Assert.All(rig.Standings, t => Assert.Equal(0, t.Flags & (byte)RaceFlags.Yellow));
    }

    [Fact(DisplayName = "drapeaux : jaune ignore une voiture arrière ou arrivée")]
    public void Yellow_NotForCarsBehind()
    {
        RaceRig rig = new(3, Hz);
        long start = ToStart(rig, (0, 100), (1, 50));
        long s = start + 1;
        for (int k = 0; k < 3 * Hz; k++) rig.StepFull(s++, (0, 100, 30f, 0f), (1, 50, 0f, 0f));
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 100, 30f, 0f), (1, 50, 0f, 0f));
        Assert.All(rig.Standings, t => Assert.Equal(0, t.Flags & (byte)RaceFlags.Yellow));
    }

    [Fact(DisplayName = "drapeaux : bleu pour une voiture à plus d'un demi-tour d'avance qui arrive derrière")]
    public void Blue_LappingCarBehind()
    {
        RaceRig rig = new(10, Hz);
        double length = rig.Length;
        long start = ToStart(rig, (0, 0), (1, 0));
        long s = start + 1;
        // La voiture 1 fait presque un tour pendant que le joueur reste à 0 : elle arrive à 20 m derrière lui avec 980 m d'avance.
        for (double p = 100; p < length - 20; p += 100) rig.StepFull(s++, (0, 0, 30f, 0f), (1, p, 40f, 0f));
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, length - 20, 40f, 0f));
        Assert.Contains(rig.Standings, t => (t.Flags & (byte)RaceFlags.Blue) != 0);
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, length - 60, 20f, 0f));
        Assert.All(rig.Standings, t => Assert.Equal(0, t.Flags & (byte)RaceFlags.Blue));
    }

    [Fact(DisplayName = "drapeaux : pas de bleu sous un demi-tour d'avance")]
    public void Blue_NotUnderHalfALap()
    {
        RaceRig rig = new(10, Hz);
        long start = ToStart(rig, (0, 0), (1, 0));
        long s = start + 1;
        for (int k = 0; k < 30; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 0, 40f, 0f));
        rig.Standings.Clear();
        for (int k = 0; k < 60; k++) rig.StepFull(s++, (0, 0, 30f, 0f), (1, 0, 40f, 0f));
        Assert.All(rig.Standings, t => Assert.Equal(0, t.Flags & (byte)RaceFlags.Blue));
    }

    [Fact(DisplayName = "drapeaux : damier du pas du damier jusqu'à l'arrivée du joueur")]
    public void Chequered_UntilThePlayerFinishes()
    {
        RaceRig rig = new(1, Hz);
        long start = ToStart(rig, (0, -20), (1, -20));
        long s = start + 1;
        for (double p = -20; p < rig.Length - 100; p += 100) rig.StepFull(s++, (0, p - 50, 30f, 0f), (1, p, 30f, 0f));
        rig.StepFull(s++, (0, rig.Length - 100, 30f, 0f), (1, rig.Length + 5, 30f, 0f));
        Assert.Equal(RacePhase.Finishing, rig.Standings[^1].Phase);
        Assert.NotEqual(0, LastFlags(rig) & (byte)RaceFlags.Chequered);
        for (int k = 0; k < 40; k++) rig.StepFull(s++, (0, rig.Length - 100, 30f, 0f), (1, rig.Length + 5, 30f, 0f));
        Assert.NotEqual(0, LastFlags(rig) & (byte)RaceFlags.Chequered);
        rig.StepFull(s++, (0, rig.Length + 5, 30f, 0f), (1, rig.Length + 5, 30f, 0f));
        for (int k = 0; k < 40; k++) rig.StepFull(s++, (0, rig.Length + 5, 30f, 0f), (1, rig.Length + 5, 30f, 0f));
        Assert.Equal(0, LastFlags(rig) & (byte)RaceFlags.Chequered);
    }
}
