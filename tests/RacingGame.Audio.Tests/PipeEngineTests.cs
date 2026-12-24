using System.Text.Json;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Moteur à tubes : le même son que le simulateur dont il est la transposition, et des réglages sûrs.</summary>
public sealed class PipeEngineTests
{
    private const int BlocksPerLevel = 172;

    private static readonly JsonElement Reference = JsonDocument.Parse(typeof(PipeEngineTests).Assembly.GetManifestResourceStream("pipe-engine.json")!).RootElement;

    public static TheoryData<string> Cases()
    {
        TheoryData<string> names = [];
        foreach (JsonElement c in Reference.GetProperty("cases").EnumerateArray()) names.Add(c.GetProperty("name").GetString()!);
        return names;
    }

    [Theory(DisplayName = "moteur à tubes : même niveau que le simulateur d'origine, demi-seconde par demi-seconde")]
    [MemberData(nameof(Cases))]
    public void SameAsOriginal(string name)
    {
        JsonElement test = Reference.GetProperty("cases").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);
        PipeEngine engine = new(PipeEngineSpec.Parse(test.GetProperty("spec").GetRawText()), 44100);
        engine.SkipNoise(test.GetProperty("skip").GetInt32());
        double[][] events = test.GetProperty("events").Deserialize<double[][]>()!, levels = test.GetProperty("levels").Deserialize<double[][]>()!;
        float[] left = new float[PipeEngine.BlockSize], right = new float[PipeEngine.BlockSize];
        int next = 0, block = 0;
        for (int k = 0; k < levels.Length; k++)
        {
            double l = 0, r = 0;
            for (int b = 0; b < BlocksPerLevel; b++, block++)
            {
                for (; next < events.Length && events[next][0] <= block * PipeEngine.BlockSize; next++)
                {
                    double[] e = events[next];
                    engine.SetControls(new() { Throttle = e[1], Clutch = e[2], Brake = e[3], LaunchRpm = e[4], Gear = (int)e[5], Ignition = e[6] > 0, Starter = e[7] > 0 });
                }
                engine.Process(left, right);
                for (int i = 0; i < left.Length; i++) (l, r) = (l + (double)left[i] * left[i], r + (double)right[i] * right[i]);
            }
            Close(levels[k][0], Math.Sqrt(l / (BlocksPerLevel * left.Length)), k);
            Close(levels[k][1], Math.Sqrt(r / (BlocksPerLevel * left.Length)), k);
        }

        static void Close(double expected, double actual, int k) =>
            Assert.True(Math.Abs(actual - expected) <= 1e-5 + 1e-4 * expected, $"tranche {k} : {actual:0.000000} au lieu de {expected:0.000000}");
    }

    [Fact(DisplayName = "moteur à tubes : aucune allocation en marche")]
    public void NoAllocation()
    {
        PipeEngine engine = new(new PipeEngineSpec { Induction = PipeInduction.Turbo, GearWhine = 1, Tunnel = true }, 48000);
        float[] left = new float[PipeEngine.BlockSize], right = new float[PipeEngine.BlockSize];
        void Run(int blocks)
        {
            for (int i = 0; i < blocks; i++)
            {
                engine.SetControls(new() { Throttle = i % 200 < 120 ? 1 : 0, Clutch = 1, Gear = i > 400 ? 1 : 0, Ignition = true, Starter = i < 400 });
                engine.Process(left, right);
                engine.TakeState();
            }
        }
        Run(600);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(600);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(left.All(float.IsFinite));
    }

    [Fact(DisplayName = "moteur à tubes : réglages relus à l'identique, valeurs et clés invalides refusées")]
    public void Settings()
    {
        PipeEngineSpec spec = new() { Name = "essai", Induction = PipeInduction.Supercharger, InputTeeth = [13, 17, 20, 24, 24, 28], Scene = PipeScene.Oval };
        Assert.Equal(spec.ToJson(), PipeEngineSpec.Parse(spec.ToJson()).ToJson());
        foreach (string wrong in new[] { """{ "unknown": 1 }""", """{ "firing": [] }""", """{ "firing": [{ "angle": 0, "bank": 2 }] }""", """{ "massKg": 0 }""",
            """{ "inputTeeth": [13] }""", """{ "redlineRpm": 500 }""", """{ "scene": "moon" }""", """{ "cycleDeg": 360 }""" })
            Assert.Throws<InvalidDataException>(() => PipeEngineSpec.Parse(wrong));
    }
}
