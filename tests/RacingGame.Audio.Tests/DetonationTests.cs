using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Détonations du moteur à tubes : elles viennent de l'essence imbrûlée, claquent, et laissent entendre le moteur.</summary>
public sealed class DetonationTests
{
    private const int Rate = 48000;

    [Fact(DisplayName = "détonations : au lâcher des gaz elles claquent, sans pomper dans le grave")]
    public void Lift()
    {
        double[] with = Exhaust(1, new Drive { LiftAt = 1 }), without = Exhaust(0, new Drive { LiftAt = 1 });
        int from = Rate, length = Rate / 2;
        Assert.True(Band(with, from, length, 700, 4000) > 1.5 * Band(without, from, length, 700, 4000), "aucun claquement au lâcher");
        Assert.True(Band(with, from, length, 20, 60) < .25 * Band(with, from, length, 100, 700), "les détonations pompent dans le grave");
        // Le film d'essence s'épuise : une seconde et demie plus tard, le moteur est seul.
        Assert.InRange(Band(with, (int)(2.6 * Rate), length, 700, 4000) / Band(without, (int)(2.6 * Rate), length, 700, 4000), .8, 1.25);
    }

    [Fact(DisplayName = "détonations : une coupure d'allumage gaz ouverts en laisse une, une coupure d'injection non")]
    public void Cut()
    {
        double Peak(bool ignition)
        {
            double[] x = Exhaust(.5, new Drive { CutAt = 1, IgnitionOnly = ignition });
            return x.AsSpan(Rate, Rate / 5).ToArray().Max(Math.Abs) / x.AsSpan(Rate / 2, Rate / 2).ToArray().Max(Math.Abs);
        }
        double shift = Peak(true), limiter = Peak(false);
        Assert.True(shift > 1.3 * limiter, $"crête au passage {shift:0.00}, au rupteur {limiter:0.00}");
    }

    private static double[] Exhaust(double pops, Drive drive)
    {
        PipeEngine engine = new(new PipeEngineSpec { Pops = pops, GearWhine = 0, Wind = 0 }, Rate);
        engine.Follow(drive);
        engine.Rephase();
        float[] l = new float[PipeEngine.BlockSize], r = new float[l.Length], exhaust = new float[l.Length], side = new float[l.Length], bay = new float[l.Length];
        double[] x = new double[Rate * 7 / 2 / l.Length * l.Length];
        for (int at = 0; at < x.Length; at += l.Length)
        {
            engine.Process(l, r, exhaust, side, bay);
            for (int i = 0; i < l.Length; i++) x[at + i] = exhaust[i];
        }
        return x;
    }

    /// <summary>Niveau efficace entre deux fréquences, par sommes de Fourier espacées de 20 Hz.</summary>
    private static double Band(double[] x, int from, int length, double low, double high)
    {
        double power = 0;
        for (double hz = low; hz < high; hz += 20)
        {
            double re = 0, im = 0, turn = 2 * Math.PI * hz / Rate;
            for (int i = 0; i < length; i++)
            {
                double w = .5 - .5 * Math.Cos(2 * Math.PI * i / length);
                (re, im) = (re + w * x[from + i] * Math.Cos(turn * i), im + w * x[from + i] * Math.Sin(turn * i));
            }
            power += re * re + im * im;
        }
        return Math.Sqrt(power) / length;
    }

    /// <summary>Régime tenu à pleine charge, puis gaz fermés ou coupure de 60 ms.</summary>
    private sealed class Drive : PipeDrive
    {
        private int _sample;
        public double LiftAt { get; init; } = 100;
        public double CutAt { get; init; } = 100;
        public bool IgnitionOnly { get; init; }

        public override void Next()
        {
            double t = _sample++ / (double)Rate, open = t < LiftAt ? 1 : 0;
            bool cut = t >= CutAt && t < CutAt + .06;
            (Rpm, Combustion01, Throttle01, Running, SpeedMps, CrankDeg) = (6500, open, open, true, 40, t * 6500 * 6 % 720);
            IgnitionCut = cut && IgnitionOnly;
            Array.Fill(Strength, cut ? 0 : 1);
        }
    }
}
