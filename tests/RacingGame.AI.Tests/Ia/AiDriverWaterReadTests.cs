using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Le monde passe en grappes les pas où aucun pilote n'annonce de lecture de l'eau (<see cref="IDriverCommandSource.ReadsSharedTrackStateAt"/>) :
/// l'annonce doit suivre au pas près la lecture réelle.</summary>
public sealed class AiDriverWaterReadTests
{
    [Theory(DisplayName = "IA sous la pluie : elle annonce exactement les pas où elle relit l'eau, avec ou sans style, après un Reset ou non")]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Announces_every_step_that_reads_the_water(bool styled, bool reset)
    {
        const string id = "porsche_992_gt3_cup";
        VehicleSpecs specs = TestVehicles.Specs(id);
        StageSetup stage = SyntheticStage.Build([SyntheticStage.Segment.Straight(200f)], loop: false, SurfaceMaterialId.Grass, halfWidth: 8f);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        TrackWaterState water = new(stage.Course.Road, TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(stage.Course.Road.Length, 8f), .02f),
            new TrackWaterSettings(), WeatherTimeline.Dry);
        WetGripField field = new(line, water, in specs);
        AiDriver driver = new(in specs, line, AiDriverScenarios.CapabilityOf(id, in specs), .85f, wetGrip: field)
        {
            Style = styled ? new DriverStyle(DriverPersonality.Draw(1, 0), 80, 1, 0) : null,
        };
        if (reset) driver.Reset();

        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        float[] deltas = [.001f, .002f, 1f / 550, .0137f];
        int reads = 0;
        for (int i = 0; i < 6000; i++)
        {
            // Le champ repasse au sec par une lecture hors du pilote : seule une lecture du pilote le verra de nouveau mouillé.
            water.Reset(InitialTrackWater.Dry);
            field.Refresh();
            Assert.Equal(1f, field.MeanGrip);
            water.Reset(InitialTrackWater.Soaked);

            DriverStep step = new(i + 1, deltas[i % deltas.Length]);
            bool announced = driver.ReadsSharedTrackStateAt(in step);
            driver.GetCommand(in step, new DriverObservation(0f, 3000f, 0f, Kinematics: new DriverKinematics(spawn.PositionMeters, spawn.Orientation, Vector3.Zero, 0f)));
            bool read = field.MeanGrip < 1f;
            Assert.True(announced == read, $"pas {i + 1} : annoncé {announced}, lu {read}");
            if (read) reads++;
        }
        Assert.InRange(reads, 5, 8);
    }
}
