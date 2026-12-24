using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>L'eau lue par le pilote à la limite : adhérence des 150 m qui suivent, plafond propagé vers l'arrière, piste sèche liée sans effet (<c>contrat-parts.md</c>, § 7).</summary>
public sealed class LimitWetTests
{
    private const string Car = "porsche_992_gt3_cup";

    [Fact(DisplayName = "Eau : μ_e d'un nœud est la plus petite adhérence des 150 m qui suivent, y compris au passage du nœud zéro")]
    public void Grip_looks_150_metres_ahead()
    {
        float[] grip = [.. Enumerable.Repeat(1f, 100)];
        grip[3] = .6f;
        float[] ahead = new float[100];
        LimitWet.MinimumAhead(grip, 5f, 150f, true, ahead);
        // 150 m à 5 m par nœud : le nœud et les 30 suivants.
        Assert.Equal(.6f, ahead[3]);
        Assert.Equal(.6f, ahead[73]);
        Assert.Equal(1f, ahead[72]);
        Assert.Equal(.6f, ahead[99]);
        Assert.Equal(.6f, ahead[0]);
        Assert.Equal(1f, ahead[4]);
        Assert.Equal(1f, ahead[50]);
        float[] open = new float[100];
        LimitWet.MinimumAhead(grip, 5f, 150f, false, open);
        Assert.Equal(1f, open[73]);
        Assert.Equal(.6f, open[0]);
        Assert.Equal(1f, open[40]);
        Assert.Equal(1f, open[99]);
        grip[0] = .4f;
        LimitWet.MinimumAhead(grip, 5f, 150f, true, ahead);
        Assert.Equal(.4f, ahead[70]);
        Assert.Equal(.4f, ahead[0]);
    }

    [Fact(DisplayName = "Eau : le plafond d'une flaque se propage vers l'arrière à 0,4 du freinage de la piste mouillée, cas écrit à la main")]
    public void Cap_is_propagated_backwards()
    {
        LimitEnvelope envelope = LimitFixtures.Envelope();
        float[] caps = [.. Enumerable.Repeat(float.PositiveInfinity, 6)];
        caps[3] = 20f;
        float[] grip = [.. Enumerable.Repeat(.5f, 6)], result = new float[6];
        LimitWet.PropagateCap(caps, grip, 5f, false, envelope, result);
        // a = 0,4 × 0,5 × 12 = 2,4 m/s² ; v² = v_suivant² + 2 × 2,4 × 5.
        float v2 = 400f;
        Assert.Equal(20f, result[3]);
        for (int i = 2; i >= 0; i--)
        {
            v2 += 24f;
            Assert.Equal(MathF.Sqrt(v2), result[i], 3);
        }
        Assert.True(float.IsPositiveInfinity(result[4]) && float.IsPositiveInfinity(result[5]));

        float[] ring = new float[6];
        LimitWet.PropagateCap(caps, grip, 5f, true, envelope, ring);
        Assert.Equal(result[..4], ring[..4]);
        v2 = 400f;
        foreach (int i in new[] { 2, 1, 0, 5, 4 })
        {
            v2 += 24f;
            Assert.Equal(MathF.Sqrt(v2), ring[i], 3);
        }
        // Moins d'adhérence à l'arrivée, freinage plus doux : le plafond monte moins vite vers l'arrière.
        float[] slippery = [.. Enumerable.Repeat(.25f, 6)], soft = new float[6];
        LimitWet.PropagateCap(caps, slippery, 5f, false, envelope, soft);
        Assert.True(soft[2] < result[2] && soft[0] < result[0]);
        float[] none = new float[6];
        LimitWet.PropagateCap([.. Enumerable.Repeat(float.PositiveInfinity, 6)], grip, 5f, true, envelope, none);
        Assert.All(none, c => Assert.True(float.IsPositiveInfinity(c)));
    }

    [Fact(DisplayName = "Eau : la prudence ne touche pas une piste sèche, monte avec la perte d'adhérence et s'arrête à 0,65")]
    public void Caution_grows_with_the_loss()
    {
        Assert.Equal(1f, LimitWet.Careful(1f));
        Assert.Equal(1.2f, LimitWet.Careful(1.2f));
        Assert.Equal(.5f * LimitWet.WetMargin, LimitWet.Careful(.5f), 5);
        Assert.Equal(.3f * LimitWet.WetMargin, LimitWet.Careful(.3f), 5);
        float previous = 1f;
        for (float g = .99f; g > .1f; g -= .05f)
        {
            float careful = LimitWet.Careful(g);
            Assert.True(careful < g && careful < previous, $"{g}");
            previous = careful;
        }
        Assert.True(LimitWet.Careful(.99f) > .98f);
    }

    private static (StageSetup Stage, TrackWaterState Water) Rain()
    {
        StageSetup wet = SyntheticStage.Oval().WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        return (wet, wet.CreateWater()!);
    }

    private static AiDriver Driver(StageSetup stage, in VehicleSpecs specs, TrackWaterState? water)
    {
        DrivableCorridor corridor = new(stage, new CorridorOptions { EdgeMarginMeters = 1f });
        LimitControl control = LimitTuning.Of(RacingLine.Constant(corridor, 0f).Offsets).CreateControl(in specs, corridor, LimitFixtures.Envelope(), new LimitUse(.7f, .6f, .8f));
        AiDriver driver = new(in specs, new RacingLine(corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f, BindsWetGrip = true };
        driver.BindTrackState(water);
        return driver;
    }

    private static List<Vector3> Positions(StageSetup stage, in VehicleSpecs specs, AiDriver driver, TrackWaterState? water, float seconds)
    {
        List<Vector3> positions = [];
        LapSimulation.Drive(stage, in specs, driver, new LapRunOptions { OpponentModel = true, MaxSimulatedSeconds = seconds, StepObserver = step => positions.Add(step.Vehicle.State.PositionMeters) }, _ => false, water: water);
        return positions;
    }

    [Fact(DisplayName = "Eau : une piste sèche liée donne les mêmes positions, au bit, que sans eau ; sous 50 mm/h la voiture va moins loin")]
    public void Dry_water_changes_nothing_and_rain_slows()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        StageSetup dry = SyntheticStage.Oval();
        TrackWaterState dryWater = new(dry.Course.Road, dry.Drainage, new TrackWaterSettings(), WeatherTimeline.Dry);
        dryWater.Reset(InitialTrackWater.Dry);
        List<Vector3> free = Positions(dry, in specs, Driver(dry, in specs, null), null, 25f), bound = Positions(dry, in specs, Driver(dry, in specs, dryWater), dryWater, 25f);
        Assert.Equal(free.Count, bound.Count);
        Assert.True(free.SequenceEqual(bound), "la piste sèche liée change les commandes");

        (StageSetup wet, TrackWaterState water) = Rain();
        List<Vector3> rain = Positions(wet, in specs, Driver(wet, in specs, water), water, 25f);
        float Travelled(List<Vector3> p) { float d = 0; for (int i = 1; i < p.Count; i++) d += Vector3.Distance(p[i], p[i - 1]); return d; }
        Assert.True(Travelled(rain) < .97f * Travelled(free), $"{Travelled(rain):F0} m sous la pluie contre {Travelled(free):F0} m");
    }

    [Fact(DisplayName = "Eau : la vitesse de ligne donnée au pilote de course (drapeaux, retour en piste, écarts) suit l'eau, comme celle du pilote historique ; inchangée sur le sec")]
    public void Line_speed_of_the_race_driver_follows_the_water()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        StageSetup dry = SyntheticStage.Oval();
        TrackWaterState dryWater = new(dry.Course.Road, dry.Drainage, new TrackWaterSettings(), WeatherTimeline.Dry);
        dryWater.Reset(InitialTrackWater.Dry);
        (StageSetup wet, TrackWaterState water) = Rain();

        float LineSpeed(StageSetup stage, TrackWaterState? state, in VehicleSpecs car)
        {
            // Comme dans le jeu (LimitPlan) : un cours à toutes les rangées d'adhérence.
            DrivableCorridor corridor = new(stage, new CorridorOptions { EdgeMarginMeters = 1f });
            LimitPath path = new(RacingLine.Constant(corridor, 0f));
            LimitControl control = new(in car, new LimitCourse(path, LimitFixtures.Envelope(), new LimitUse(.7f, .6f, .8f), default, default));
            AiDriver driver = new(in car, new RacingLine(corridor, path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f, BindsWetGrip = true };
            driver.BindTrackState(state);
            Vector2 point = path.Points[20], tangent = path.Tangents[20];
            DriverKinematics body = new(new Vector3(point, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(tangent.Y, tangent.X)), new Vector3(tangent * 20f, 0f), 0f);
            driver.GetCommand(new DriverStep(0, .001f), new DriverObservation(20f, 5000f, 20f, Kinematics: body));
            return driver.LineSpeedAt(driver.NodeIndex);
        }

        float free = LineSpeed(dry, null, in specs);
        Assert.Equal(free, LineSpeed(dry, dryWater, in specs));
        float rain = LineSpeed(wet, water, in specs);
        Assert.True(rain < .9f * free, $"{rain} m/s sous la pluie contre {free} m/s sur le sec");
    }

    [Fact(DisplayName = "Eau : le pilote lit la plus petite adhérence des 150 m qui suivent chaque nœud ; la pluie la baisse")]
    public void Rain_lowers_the_grip_ahead()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        (StageSetup wet, TrackWaterState water) = Rain();
        DrivableCorridor corridor = new(wet, new CorridorOptions { EdgeMarginMeters = 1f });
        WetGripField field = new(RacingLine.Constant(corridor, 0f), water, in specs);
        LimitWet limit = new(field, corridor, LimitFixtures.Envelope());
        Assert.Equal(1f, limit.GripAt(0));
        limit.Refresh();
        Assert.True(field.MeanGrip < .97f, $"{field.MeanGrip}");
        for (int i = 0; i < corridor.Count; i++)
        {
            Assert.True(limit.GripAt(i) <= field.Grip[i] + 1e-6f);
            float low = float.MaxValue;
            for (int k = 0; k <= 30; k++) low = MathF.Min(low, field.Grip[corridor.Index(i + k)]);
            Assert.Equal(LimitWet.Careful(low), limit.GripAt(i), 5);
        }
    }
}

/// <summary>Mesure d'allocations : hors parallèle.</summary>
[Collection("Allocations")]
public sealed class LimitWetAllocationTests
{
    [Fact(DisplayName = "Eau : cinq relectures de l'eau par le pilote à la limite n'allouent rien")]
    public void Refresh_allocates_nothing()
    {
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        StageSetup wet = SyntheticStage.Oval().WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        TrackWaterState water = wet.CreateWater()!;
        DrivableCorridor corridor = new(wet, new CorridorOptions { EdgeMarginMeters = 1f });
        LimitWet limit = new(new WetGripField(RacingLine.Constant(corridor, 0f), water, in specs), corridor, LimitFixtures.Envelope());
        limit.Refresh();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 5; i++) limit.Refresh();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
