using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Format de ligne apprise (plan 141, prompt 02).</summary>
public sealed class LearnedLineTests
{
    private static LearnedLine Build(StageSetup stage, in VehicleSpecs specs, string hash = "h", string signature = "s")
    {
        int count = new DrivableCorridor(stage, TrackLimits.Curbs.ToCorridorOptions(in specs)).Count;
        float[] offsets = new float[count], scale = new float[count];
        for (int i = 0; i < count; i++) { offsets[i] = MathF.Sin(i * .37f) * 1.1f / 3f; scale[i] = 1f + (i % 7) * .0123f; }
        return new LearnedLine
        {
            StageId = "oval", VehicleId = "v", SourceHash = hash, ModelSignature = signature, Learned = true, NodeCount = count,
            LineOffsetsMeters = offsets, SpeedScale = scale, Pace = .8123f, SearchPace = .8205f, WarmupLaps = 1,
            Capability = new DriverCapability([1.1f, 2.2f, 3.3f], [4.4f, 5.5f, 6.6f], .91f, 1.2e-4f, 77.7f),
            SearchLapSeconds = 28.123456789012345, RegularLapSeconds = 30.5, Iterations = 3, ValidationLapSeconds = [28.4, 28.41, 28.39, 28.4, 28.42],
        };
    }

    [Fact(DisplayName = "ligne apprise : Save puis Load identique au bit près")]
    public void SaveLoad_RoundTripsExactly()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        LearnedLine line = Build(stage, in specs);
        string path = Path.Combine(Path.GetTempPath(), "rg-line-" + Environment.ProcessId.ToString(), "ai", "v.line.json");
        try
        {
            LearnedLineFile.Save(path, line);
            LearnedLine back = LearnedLineFile.Load(path);
            Assert.Equal(line.LineOffsetsMeters.Select(BitConverter.SingleToInt32Bits), back.LineOffsetsMeters.Select(BitConverter.SingleToInt32Bits));
            Assert.Equal(line.SpeedScale.Select(BitConverter.SingleToInt32Bits), back.SpeedScale.Select(BitConverter.SingleToInt32Bits));
            Assert.Equal(line.Capability.AccelerationMps2, back.Capability.AccelerationMps2);
            Assert.Equal(line.Capability.DecelerationMps2, back.Capability.DecelerationMps2);
            Assert.Equal(line.Capability.LateralPerSpeedSqG, back.Capability.LateralPerSpeedSqG);
            Assert.Equal(line.SearchLapSeconds, back.SearchLapSeconds);
            Assert.Equal(line.ValidationLapSeconds, back.ValidationLapSeconds);
            Assert.Equal(line.Pace, back.Pace);
            Assert.Equal(line.Limits, back.Limits);
            Assert.Equal(LearnedLineFile.Serialize(line), LearnedLineFile.Serialize(back));
        }
        finally { Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(path))!, true); }
    }

    [Fact(DisplayName = "ligne apprise : Check rend chacun des cinq statuts")]
    public void Check_ReturnsEachStatus()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        LearnedLine line = Build(stage, in specs);
        Assert.Equal(LineStatus.Usable, LearnedLineFile.Check(line, stage, in specs, "h", "s"));
        Assert.Equal(LineStatus.StaleSource, LearnedLineFile.Check(line, stage, in specs, "autre", "s"));
        Assert.Equal(LineStatus.StaleModel, LearnedLineFile.Check(line, stage, in specs, "h", "autre"));
        Assert.Equal(LineStatus.NodeMismatch, LearnedLineFile.Check(line with { NodeCount = line.NodeCount + 1, LineOffsetsMeters = [.. line.LineOffsetsMeters, 0f], SpeedScale = [.. line.SpeedScale, 1f] }, stage, in specs, "h", "s"));
        Assert.Equal(LineStatus.BadSchema, LearnedLineFile.Check(line with { SchemaVersion = LearnedLine.CurrentSchemaVersion + 1 }, stage, in specs, "h", "s"));
    }

    [Fact(DisplayName = "ligne apprise : LineOn rend NodeCount nœuds")]
    public void LineOn_HasNodeCountNodes()
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        LearnedLine line = Build(stage, in specs);
        Assert.Equal(line.NodeCount, line.LineOn(stage, in specs).Offsets.Count);
        Assert.Equal(SpeedProfile.RobustBrakeFraction, line.CreateDriver(stage, in specs).BrakeFraction);
    }
}
