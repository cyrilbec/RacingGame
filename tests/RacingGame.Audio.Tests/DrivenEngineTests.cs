using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Moteur à tubes conduit par la physique : même régime, mêmes allumages, sans trou quand les deux threads se décalent.</summary>
public sealed class DrivenEngineTests
{
    private const int Rate = 48000, Steps = 1000, StepFrames = Rate / Steps;

    public static TheoryData<string> Cars() => ["porsche_992_gt3_cup", "2024_porsche_992_gt3_r", "mercedes_amg_gt3", "indycar_2026_road"];

    [Fact(DisplayName = "moteur piloté : le régime lu suit celui de la physique, un pas après l'autre, malgré une écriture irrégulière")]
    public void FollowsThroughJitter()
    {
        const int frames = 480;
        DrivelineQueue queue = new(Steps);
        DrivelineFeed feed = new(Rate);
        feed.Attach(queue);
        Random random = new(3);
        int written = 0;
        double last = 0, worstJump = 0, worstLate = 0;
        for (int block = 0; block < 600; block++)
        {
            // Le thread physique a de 0 à 3 pas de retard sur l'horloge.
            for (int due = (block + 2) * frames / StepFrames - random.Next(4); written < due; written++) queue.TryWrite(Steady(Ramp(written), 1, written));
            feed.BeginBlock(frames);
            for (int i = 0; i < frames; i++)
            {
                feed.Next();
                if (block < 100) { last = feed.Rpm; continue; }
                worstJump = Math.Max(worstJump, Math.Abs(feed.Rpm - last));
                last = feed.Rpm;
                worstLate = Math.Max(worstLate, Ramp((block * frames + i) / (double)StepFrames) - feed.Rpm);
            }
        }
        Assert.True(feed.Live);
        Assert.Equal(0, queue.DroppedCount);
        // La rampe monte de 1 tr/min par pas : 0,021 par échantillon, et le retard se lit en pas.
        Assert.True(worstJump < .03, $"saut de {worstJump:0.000} tr/min entre deux échantillons");
        Assert.True(worstLate < 25, $"retard de {worstLate:0.0} ms");

        static float Ramp(double step) => (float)(3000 + step);
    }

    [Fact(DisplayName = "moteur piloté : l'énergie tombe sur les allumages de la physique, et un cylindre plus faible s'entend au cycle")]
    public void OrdersOfPhysics()
    {
        double[] even = Outside(6000, _ => 1f), weak = Outside(6000, c => c == 2 ? .6f : 1f);
        // Six cylindres à 6000 tr/min : allumages à 300 Hz, cycle à 50 Hz.
        Assert.True(Magnitude(even, 300) > 8 * Magnitude(even, 325), "les allumages ne dominent pas");
        Assert.True(Magnitude(weak, 50) > 2 * Magnitude(even, 50), "le cylindre faible ne s'entend pas");
    }

    [Fact(DisplayName = "moteur piloté : un allumage coupé par la physique fait tomber le son en moins de 60 ms")]
    public void CutIsHeard()
    {
        (PipeEngineVoice voice, DrivelineQueue queue) = Voice("porsche_992_gt3_cup");
        double before = 0, after = 0;
        int step = 0;
        for (int block = 0; block < 100; block++)
        {
            bool cut = block >= 60;
            for (int i = 0; i < 20; i++, step++) queue.TryWrite(Steady(7000, 1, step, cut));
            double level = Rms(voice, 960);
            if (block is >= 40 and < 60) before = Math.Max(before, level);
            if (block is >= 63 and < 66) after = Math.Max(after, level);
        }
        Assert.True(after < .6 * before, $"niveau {after:0.000} après la coupure, {before:0.000} avant");
    }

    [Fact(DisplayName = "moteur piloté : file vide, le moteur se tait sans claquer, puis repart ; aucune allocation")]
    public void DryQueue()
    {
        (PipeEngineVoice voice, DrivelineQueue queue) = Voice("mercedes_amg_gt3");
        int step = 0;
        double playing = Play(voice, queue, 60, ref step);
        double silent = 0;
        for (int block = 0; block < 60; block++) silent = Rms(voice, 960);
        long before = GC.GetAllocatedBytesForCurrentThread();
        double again = Play(voice, queue, 60, ref step);
        voice.Reset();
        again = Math.Min(again, Play(voice, queue, 60, ref step));
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(silent < 1e-4 && again > .7 * playing && playing > .02, $"niveaux : {playing:0.0000}, puis {silent:0.0000} à vide, puis {again:0.0000}");

        static double Play(PipeEngineVoice voice, DrivelineQueue queue, int blocks, ref int step)
        {
            double level = 0;
            for (int block = 0; block < blocks; block++)
            {
                for (int i = 0; i < 20; i++, step++) queue.TryWrite(Steady(5000, 1, step));
                level = Rms(voice, 960);
            }
            return level;
        }
    }

    [Fact(DisplayName = "moteur piloté : une nouvelle tentative ne raccorde pas les deux régimes")]
    public void NewAttempt()
    {
        DrivelineQueue queue = new(Steps);
        DrivelineFeed feed = new(Rate);
        feed.Attach(queue);
        for (int i = 0; i < 40; i++)
        {
            DrivelineSample sample = Steady(i < 20 ? 8000 : 1500, 0, i);
            sample.Attempt = i < 20 ? 1 : 2;
            queue.TryWrite(in sample);
        }
        feed.BeginBlock(960);
        for (int i = 0; i < 960 * 3 / 2; i++)
        {
            feed.Next();
            Assert.True(Math.Abs(feed.Rpm - 8000) < 1 || Math.Abs(feed.Rpm - 1500) < 1, $"régime {feed.Rpm:0} entre deux tentatives");
        }
    }

    [Theory(DisplayName = "moteur piloté : chaque voiture déclare autant d'allumages que la physique a de cylindres, et sonne aussi fort dans les deux vues")]
    [MemberData(nameof(Cars))]
    public void ShippedCars(string id)
    {
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id));
        Assert.Equal(package.Physics.ToVehicleSpecs().EngineCylinders!.Count, AudioProfile.FromVehicle(package.Audio).PipeEngine!.Firing.Length);
        foreach (float view in new[] { 0f, 1f })
        {
            (PipeEngineVoice voice, DrivelineQueue queue) = Voice(id);
            voice.SetInteriorView(view);
            float rpm = package.Physics.Engine.RedlineRpm * .85f;
            double level = 0;
            for (int block = 0, step = 0; block < 60; block++)
            {
                for (int i = 0; i < 20; i++, step++) queue.TryWrite(Steady(rpm, 1, step, count: package.Physics.ToVehicleSpecs().EngineCylinders!.Count));
                double now = Rms(voice, 960);
                if (block >= 40) level = Math.Max(level, now);
            }
            Assert.InRange(level, view > 0 ? .1 : .04, .5);
        }
    }

    private static DrivelineSample Steady(float rpm, float load, int step, bool cut = false, int count = 6, Func<int, float>? strength = null)
    {
        DrivelineSample sample = new()
        {
            EngineRpm = rpm, InputRpm = rpm, Combustion01 = load, Throttle01 = load, BoostAbsoluteBar = 1, Gear = 3, SpeedMps = 40, Running = true, Cut = cut,
            CylinderCount = count, CrankDeg = (float)(step * (double)rpm * 6 / Steps % 720)
        };
        for (int c = 0; c < count; c++) sample.Strengths[c] = cut ? 0f : strength?.Invoke(c) ?? 1f;
        return sample;
    }

    private static (PipeEngineVoice Voice, DrivelineQueue Queue) Voice(string id)
    {
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id));
        AudioProfile profile = AudioProfile.FromVehicle(package.Audio) with { IdleRpm = package.Physics.Engine.IdleRpm, RedlineRpm = package.Physics.Engine.RedlineRpm };
        PipeEngineVoice voice = new(profile.PipeEngine!, profile, Rate);
        DrivelineQueue queue = new(Steps);
        voice.Attach(queue);
        return (voice, queue);
    }

    /// <summary>Une seconde d'échappement à l'air libre, à régime tenu.</summary>
    private static double[] Outside(float rpm, Func<int, float> strength)
    {
        PipeEngineSpec spec = new() { Pops = 0, GearWhine = 0, Wind = 0 };
        PipeEngine pipes = new(spec, Rate);
        DrivelineFeed feed = new(Rate);
        DrivelineQueue queue = new(Steps);
        feed.Attach(queue);
        pipes.Follow(feed);
        float[] l = new float[PipeEngine.BlockSize], r = new float[l.Length], exhaust = new float[l.Length], side = new float[l.Length], bay = new float[l.Length];
        double[] heard = new double[Rate];
        int step = 0;
        for (int at = -Rate; at < Rate; at += l.Length)
        {
            for (; step * StepFrames < at + Rate + 20 * StepFrames; step++) queue.TryWrite(Steady(rpm, 1, step, strength: strength));
            feed.BeginBlock(l.Length);
            pipes.Process(l, r, exhaust, side, bay);
            for (int i = 0; i < l.Length; i++) if (at + i is >= 0 and < Rate) heard[at + i] = exhaust[i];
        }
        return heard;
    }

    private static double Rms(PipeEngineVoice voice, int frames)
    {
        voice.BeginBlock(frames);
        double sum = 0;
        for (int i = 0; i < frames; i++)
        {
            voice.NextSample(out float left, out float right);
            sum += (double)left * left + (double)right * right;
        }
        return Math.Sqrt(sum / (2 * frames));
    }

    private static double Magnitude(double[] x, double hz)
    {
        double re = 0, im = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double window = .5 - .5 * Math.Cos(2 * Math.PI * i / x.Length), phase = 2 * Math.PI * hz * i / Rate;
            (re, im) = (re + x[i] * window * Math.Cos(phase), im + x[i] * window * Math.Sin(phase));
        }
        return Math.Sqrt(re * re + im * im) * 4 / x.Length;
    }
}
