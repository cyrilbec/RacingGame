using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Outil <c>--ai-lines</c> et capacité commune (plan 141, prompt 02).</summary>
public sealed class AiLinesTests
{
    [Fact(DisplayName = "AiLines : deux générations sur l'ovale donnent les mêmes octets")]
    public void AiLines_IsDeterministic()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        string[] texts = new string[2];
        for (int run = 0; run < 2; run++)
        {
            AiLineGenerator.Outcome outcome = AiLineGenerator.Generate(stage, "oval", TestVehicles.ReferenceId, in specs, "h", "s", 3, 0, 2);
            Assert.True(outcome.Line is not null, outcome.Reason);
            Assert.Equal(2, outcome.Line!.ValidationLapSeconds.Length);
            texts[run] = LearnedLineFile.Serialize(outcome.Line);
        }
        Assert.Equal(texts[0], texts[1]);
    }

    [Fact(DisplayName = "DriverCapabilityProbe : même capacité que AiCapabilities sur la Porsche 992 GT3 Cup")]
    public void DriverCapabilityProbe_MatchesHarness()
    {
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        DriverCapability probe = DriverCapabilityProbe.Measure(in specs), harness = AiCapabilities.CapabilityOf("porsche_992_gt3_cup", in specs);
        // Même mesure, deux copies du code : égalité attendue ; la tolérance relative de 1e-4 n'absorbe qu'un écart d'arrondi éventuel.
        static void Close(IReadOnlyList<float> a, IReadOnlyList<float> b)
        {
            Assert.Equal(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.True(MathF.Abs(a[i] - b[i]) <= 1e-4f * MathF.Abs(b[i]), $"[{i}] {a[i]} / {b[i]}");
        }
        Close(probe.AccelerationMps2, harness.AccelerationMps2);
        Close(probe.DecelerationMps2, harness.DecelerationMps2);
        Close([probe.LateralBaseG, probe.LateralPerSpeedSqG, probe.MaxSpeedMps], [harness.LateralBaseG, harness.LateralPerSpeedSqG, harness.MaxSpeedMps]);
    }
}
