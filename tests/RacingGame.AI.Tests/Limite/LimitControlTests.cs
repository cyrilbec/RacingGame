using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Le pilote à la limite, d'abord seul devant un état donné, puis sur un anneau dans la vraie simulation.</summary>
public sealed class LimitControlTests
{
    private const string Car = "porsche_992_gt3_cup";
    private const float Dt = .002f;
    private static readonly StageSetup Oval = SyntheticStage.Oval();
    private static readonly DrivableCorridor Corridor = new(Oval, new CorridorOptions { EdgeMarginMeters = 1f });

    private static LimitControl NewControl(in VehicleSpecs specs, LimitUse? use = null) =>
        LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets).CreateControl(in specs, Corridor, LimitFixtures.Envelope(), use ?? new LimitUse(.7f, .6f, .8f));

    private static DriverKinematics On(LimitControl control, int station, float speed, float left = 0f)
    {
        Vector2 tangent = control.Path.Tangents[station], point = control.Path.Points[station] + left * new Vector2(-tangent.Y, tangent.X);
        return new DriverKinematics(new Vector3(point, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(tangent.Y, tangent.X)), new Vector3(tangent * speed, 0f), speed * control.Path.Curvature[station]);
    }

    private static DriverObservation Rolling(in VehicleSpecs specs, float speed, float slip = 0f)
    {
        float front = speed * (1f + slip) / (specs.FrontWheelRadiusMeters * .97f), rear = speed * (1f + slip) / (specs.WheelRadiusMeters * .97f);
        return new DriverObservation { ForwardSpeedMps = speed, EngineRpm = 5000f, WheelSpeedsRadPerSec = new Vector4(front, front, rear, rear) };
    }

    /// <summary>Commande après un quart de seconde devant le même état : les pédales ont fini leur course.</summary>
    private static DriverInputs Hold(LimitControl control, DriverKinematics body, DriverObservation observation)
    {
        DriverInputs inputs = default;
        for (int i = 0; i < 125; i++) inputs = control.GetCommand(Dt, in body, in observation, 16f);
        return inputs;
    }

    [Fact(DisplayName = "Pilote : gaz sous la vitesse visée, frein au-dessus, jamais les deux")]
    public void Pedals_follow_the_profile()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        int straight = Enumerable.Range(0, control.Path.Count).MinBy(i => MathF.Abs(control.Path.Curvature[i]) - control.SpeedProfile[i] * 1e-6f);
        float target = control.SpeedProfile[straight];
        DriverInputs slow = Hold(control, On(control, straight, target - 12f), Rolling(in specs, target - 12f));
        Assert.True(slow.Throttle > .5f && slow.Brake == 0f, $"gaz {slow.Throttle}, frein {slow.Brake}");
        control.Reset();
        DriverInputs fast = Hold(control, On(control, straight, target + 12f), Rolling(in specs, target + 12f));
        Assert.True(fast.Brake > .3f && fast.Throttle == 0f, $"gaz {fast.Throttle}, frein {fast.Brake}");
    }

    [Theory(DisplayName = "Pilote : pied au plancher dans une courbe qui laisse toute la poussée, gaz mesurés dans celle qui en prend")]
    [InlineData(.8f, true)]
    [InlineData(.4f, false)]
    public void Flat_out_where_the_engine_is_the_limit(float lateralAtFullDrive, bool flat)
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitEnvelopeData data = LimitFixtures.Data();
        for (int row = 1; row <= data.SpeedsMps.Length; row++)
        {
            int full = row * LimitEnvelope.Levels.Length - 1;
            // La pédale mesurée au bout de la table reste sous le plancher, comme sur les vraies enveloppes.
            (data.LateralMps2[full], data.Pedal[full]) = (lateralAtFullDrive * LimitFixtures.Lateral, .9f);
        }
        LimitControl control = LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets).CreateControl(in specs, Corridor, new LimitEnvelope(data), new LimitUse(.95f, .6f, 1f));
        int bend = Enumerable.Range(0, control.Path.Count).MaxBy(i => MathF.Abs(control.Path.Curvature[i]));
        float speed = MathF.Sqrt(.6f * LimitFixtures.Lateral / MathF.Abs(control.Path.Curvature[bend]));
        float throttle = Hold(control, On(control, bend, speed), Rolling(in specs, speed)).Throttle;
        Assert.True(flat ? throttle > .99f : throttle < .95f, $"gaz {throttle}");
    }

    [Fact(DisplayName = "Pilote : une roue qui bloque ou qui patine fait lâcher la pédale")]
    public void Slip_releases_the_pedal()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        int straight = Enumerable.Range(0, control.Path.Count).MinBy(i => MathF.Abs(control.Path.Curvature[i]));
        float fast = control.SpeedProfile[straight] + 12f, slow = control.SpeedProfile[straight] - 12f;
        float brake = Hold(control, On(control, straight, fast), Rolling(in specs, fast)).Brake;
        control.Reset();
        Assert.True(Hold(control, On(control, straight, fast), Rolling(in specs, fast, -.4f)).Brake < .6f * brake);
        control.Reset();
        float throttle = Hold(control, On(control, straight, slow), Rolling(in specs, slow)).Throttle;
        control.Reset();
        Assert.True(Hold(control, On(control, straight, slow), Rolling(in specs, slow, .4f)).Throttle < .6f * throttle);
    }

    [Fact(DisplayName = "Pilote : des freins qui ne répondent plus avancent le point de freinage")]
    public void Weak_brakes_move_the_braking_point_back()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs, new LimitUse(.7f, .9f, .8f));
        int braking = Enumerable.Range(0, control.Path.Count).MaxBy(i => control.SpeedProfile[i] - control.SpeedProfile[(i + 5) % control.Path.Count]);
        float speed = control.SpeedProfile[braking] + 8f;
        DriverKinematics body = On(control, braking, speed);
        DriverObservation observation = Rolling(in specs, speed);
        control.GetCommand(Dt, in body, in observation, 16f);
        float fresh = control.TargetSpeedMps;
        // La vitesse ne baisse pas malgré la pédale : le pilote en demande plus, puis freine plus tôt.
        for (int i = 0; i < 1500; i++) control.GetCommand(Dt, in body, in observation, 16f);
        Assert.True(control.BrakeGain > 1.5f, $"pédale x{control.BrakeGain}");
        Assert.True(control.TargetSpeedMps < fresh - 1f, $"{control.TargetSpeedMps} contre {fresh} m/s");
    }

    [Fact(DisplayName = "Pilote : volant vers la ligne, et vers l'intérieur du virage au-delà de l'angle cinématique")]
    public void Steering_points_to_the_line()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        int straight = Enumerable.Range(0, control.Path.Count).MinBy(i => MathF.Abs(control.Path.Curvature[i]));
        Assert.True(Hold(control, On(control, straight, 40f, left: 1f), Rolling(in specs, 40f)).SteeringWheelAngleRad < -.05f);
        control.Reset();
        Assert.True(Hold(control, On(control, straight, 40f, left: -1f), Rolling(in specs, 40f)).SteeringWheelAngleRad > .05f);
        control.Reset();
        int corner = Enumerable.Range(0, control.Path.Count).First(i => Enumerable.Range(-20, 41).All(k => control.Path.Curvature[(i + k + control.Path.Count) % control.Path.Count] > 1 / 95f));
        float speed = control.SpeedProfile[corner];
        Assert.True(Hold(control, On(control, corner, speed), Rolling(in specs, speed)).SteeringWheelAngleRad > specs.WheelbaseMeters / 90f * specs.SteeringRatio);
    }

    [Fact(DisplayName = "Pilote : tours bouclés dans la vraie simulation, près du profil, au bit près d'une fois sur l'autre, sans roue hors piste")]
    public void Laps_the_oval()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        (StintRun run, LimitLapWatch watch, float profile) Drive()
        {
            LimitControl control = NewControl(in specs);
            AiDriver driver = NewDriver(in specs, control);
            LimitLapWatch watch = new(specs, Oval, control, driver, 12);
            StintRun run = LapSimulation.RunStint(Oval, in specs, driver, 1, 1, new LapRunOptions { OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f), StepObserver = watch.See });
            return (run, watch, control.ProfileSeconds);
        }
        (StintRun first, LimitLapWatch seen, float planned) = Drive();
        Assert.False(first.Lost, first.LossReason);
        Assert.Equal(planned, first.LapSeconds[0], planned * .06);
        Assert.InRange(first.MaxOffLineMeters, 0f, 1f);
        Assert.Equal((0, 0), (seen.Contacts, seen.Offences));
        // Le relevé coupe les tours au premier nœud, le chrono à la ligne : la voiture accélère encore d'un tour à l'autre.
        Assert.Equal(first.LapSeconds[0], seen.Times[1].Sum(), 1.0);
        Assert.Equal(first.LapSeconds, Drive().run.LapSeconds);
    }

    [Fact(DisplayName = "Affinage : même résultat pour un ou plusieurs fils, jamais plus lent que le départ")]
    public void Refiner_is_deterministic_and_never_slower()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitTuning start = LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets);
        List<LimitRefineProgress> Refine(int threads)
        {
            List<LimitRefineProgress> reports = [];
            new LimitRefiner(Oval, in specs, Corridor, LimitFixtures.Envelope(), new LimitUse(.7f, .6f, .8f), null,
                new LimitRefineOptions { Generations = 2, Population = 4, Elites = 2, Laps = 2, Threads = threads, Run = new LapRunOptions { OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f) } },
                c => NewDriver(in specs, c)).Run(start, reports.Add);
            return reports;
        }
        List<LimitRefineProgress> one = Refine(1), many = Refine(4);
        Assert.Equal(one.Select(r => r.BestSeconds), many.Select(r => r.BestSeconds));
        Assert.Equal(one[^1].Best.OffsetsMeters, many[^1].Best.OffsetsMeters);
        Assert.True(one[^1].BestSeconds <= one[0].MeanSeconds);
    }

    internal static AiDriver NewDriver(in VehicleSpecs specs, LimitControl control) =>
        new(in specs, new RacingLine(Corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f };
}

/// <summary>Mesure d'allocations : hors parallèle.</summary>
[Collection("Allocations")]
public sealed class LimitControlAllocationTests
{
    [Fact(DisplayName = "Pilote : aucune allocation dans le pas")]
    public void No_allocation_in_a_step()
    {
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        DrivableCorridor corridor = new(SyntheticStage.Oval(), new CorridorOptions { EdgeMarginMeters = 1f });
        LimitControl control = LimitTuning.Of(RacingLine.Constant(corridor, 0f).Offsets).CreateControl(in specs, corridor, LimitFixtures.Envelope(), LimitUse.Full);
        Vector2 point = control.Path.Points[10], tangent = control.Path.Tangents[10];
        DriverKinematics body = new(new Vector3(point, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(tangent.Y, tangent.X)), new Vector3(tangent * 40f, 0f), 0f);
        DriverObservation observation = new() { ForwardSpeedMps = 40f, EngineRpm = 6000f, WheelSpeedsRadPerSec = new Vector4(120f) };
        control.GetCommand(.002f, in body, in observation, 16f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) control.GetCommand(.002f, in body, in observation, 16f);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
