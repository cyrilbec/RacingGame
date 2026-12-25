using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Le pilote à la limite hors de sa ligne : consignes imposées, retour sur la ligne, pneus froids, états, demi-tour, calage (plan 143, prompt 05, <c>contrat-hors-ligne.md</c>).</summary>
public sealed class LimitRecoveryTests
{
    private const string Car = "porsche_992_gt3_cup";
    private const float Dt = .002f;
    private static readonly StageSetup Oval = SyntheticStage.Oval();
    private static readonly DrivableCorridor Corridor = new(Oval, new CorridorOptions { EdgeMarginMeters = 1f });

    private static LimitControl NewControl(in VehicleSpecs specs) =>
        LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets).CreateControl(in specs, Corridor, LimitFixtures.Envelope(), new LimitUse(.7f, .6f, .8f));

    private static int Straight(LimitControl control) => Enumerable.Range(0, control.Path.Count).MinBy(i => MathF.Abs(control.Path.Curvature[i]));

    /// <summary>La voiture sur la station, nez tourné de <paramref name="turn"/> par rapport à la ligne (positif : à gauche), déplacée de <paramref name="left"/> mètres à gauche, roulant à <paramref name="speed"/> dans la direction du nez.</summary>
    private static DriverKinematics At(LimitControl control, int station, float speed, float turn = 0f, float left = 0f)
    {
        Vector2 tangent = control.Path.Tangents[station], point = control.Path.Points[station] + left * new Vector2(-tangent.Y, tangent.X);
        float yaw = MathF.Atan2(tangent.Y, tangent.X) + turn;
        return new DriverKinematics(new Vector3(point, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw), new Vector3(MathF.Cos(yaw), MathF.Sin(yaw), 0f) * speed, 0f);
    }

    private static DriverObservation Engine(in VehicleSpecs specs, float forward, float? rpm = null) =>
        new()
        {
            ForwardSpeedMps = forward, EngineRpm = rpm ?? specs.EngineIdleRpm * 2f,
            WheelSpeedsRadPerSec = new Vector4(MathF.Abs(forward) / (specs.FrontWheelRadiusMeters * .97f), MathF.Abs(forward) / (specs.FrontWheelRadiusMeters * .97f), MathF.Abs(forward) / (specs.WheelRadiusMeters * .97f), MathF.Abs(forward) / (specs.WheelRadiusMeters * .97f)),
        };

    private static DriverInputs Run(LimitControl control, DriverKinematics body, DriverObservation observation, int steps = 250)
    {
        DriverInputs inputs = default;
        for (int i = 0; i < steps; i++) inputs = control.GetCommand(Dt, in body, in observation, 16f);
        return inputs;
    }

    [Fact(DisplayName = "Consignes : courbure et vitesse d'une ligne décalée (κ = 0,02)")]
    public void Shifted_line_numbers()
    {
        Assert.Equal(.020833f, LimitControl.ShiftedCurvature(.02f, 2f), 5);
        Assert.Equal(.9798f, LimitControl.ShiftedSpeedScale(.02f, 2f), 4);
        Assert.Equal(.019231f, LimitControl.ShiftedCurvature(.02f, -2f), 5);
        Assert.Equal(1f, LimitControl.ShiftedSpeedScale(.02f, -2f));
        // Le rayon suivi ne passe jamais sous la moitié de celui de la ligne.
        Assert.Equal(.2f, LimitControl.ShiftedCurvature(.1f, 20f), 5);
    }

    [Theory(DisplayName = "Retour sur la ligne : part du pilote selon l'écart")]
    [InlineData(0f, 1f)]
    [InlineData(1.5f, 1f)]
    [InlineData(3.5f, .82f)]
    [InlineData(6f, .595f)]
    [InlineData(8f, .5f)]
    [InlineData(-8f, .5f)]
    public void Return_share(float error, float share) => Assert.Equal(share, LimitControl.ReturnShare(error), 4);

    [Fact(DisplayName = "Pneus froids : 0,95 au départ, 0,975 à mi-distance, 1 passé D_f")]
    public void Cold_tyres_grip()
    {
        Assert.Equal(.975f, LimitControl.ColdGrip(.95f, 1000f, 2000f), 5);
        Assert.Equal(.95f, LimitControl.ColdGrip(.95f, 0f, 2000f), 5);
        Assert.Equal(1f, LimitControl.ColdGrip(.95f, 5000f, 2000f));
    }

    [Fact(DisplayName = "Pneus froids : la température de départ décide, la couverture avant l'air")]
    public void Cold_start_conditions()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        control.StartTires(null);
        float cold = control.TireGrip;
        Assert.True(cold < 1f && cold >= MathF.Min(specs.GetTireModel(true).ColdGripFloor, specs.GetTireModel(false).ColdGripFloor), $"{cold}");
        TireModelSettings front = specs.GetTireModel(true), rear = specs.GetTireModel(false);
        control.StartTires(new TireStartConditions { BlanketFrontC = front.OptimalMinC + 5f, BlanketRearC = rear.OptimalMinC + 5f });
        Assert.Equal(1f, control.TireGrip);
        control.StartTires(new TireStartConditions { BlanketFrontC = front.OptimalMinC + 5f, BlanketRearC = rear.OptimalMinC - 5f });
        Assert.True(control.TireGrip < 1f);
    }

    [Fact(DisplayName = "États : Drive, Slide, Turn, et le retour à Drive, avec des observations écrites à la main")]
    public void State_transitions()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        int station = Straight(control);
        Run(control, At(control, station, 30f, turn: .4f), Engine(in specs, 30f), 20);
        Assert.Equal(LimitState.Drive, control.State);
        // Cap à 1,5 rad à 20 m/s : la voiture glisse ; à 3 m/s : elle tourne ; sous 0,5 rad : elle roule de nouveau.
        Run(control, At(control, station, 20f, turn: 1.5f), Engine(in specs, 20f), 5);
        Assert.Equal(LimitState.Slide, control.State);
        Run(control, At(control, station, 3f, turn: 1.5f), Engine(in specs, 3f), 5);
        Assert.Equal(LimitState.Turn, control.State);
        Run(control, At(control, station, 3f, turn: .3f), Engine(in specs, 3f), 5);
        Assert.Equal(LimitState.Drive, control.State);
        // Glissade qui se rattrape sans s'arrêter.
        Run(control, At(control, station, 20f, turn: -1.5f), Engine(in specs, 20f), 5);
        Assert.Equal(LimitState.Slide, control.State);
        Run(control, At(control, station, 18f, turn: -.3f), Engine(in specs, 18f), 5);
        Assert.Equal(LimitState.Drive, control.State);
        // À l'arrêt, nez à l'envers : directement Turn, les deux côtés, et Reset revient à Drive.
        Run(control, At(control, station, 0f, turn: -2f), Engine(in specs, 0f), 5);
        Assert.Equal(LimitState.Turn, control.State);
        control.Reset();
        Assert.Equal(LimitState.Drive, control.State);
    }

    [Theory(DisplayName = "Turn : le volant tourne la voiture vers la ligne, des deux côtés")]
    [InlineData(2f, -1)]
    [InlineData(-2f, 1)]
    public void Turn_steers_toward_the_line(float turn, int sign)
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        DriverInputs inputs = Run(control, At(control, Straight(control), 0f, turn), Engine(in specs, 0f), 500);
        Assert.Equal(LimitState.Turn, control.State);
        Assert.True(sign * inputs.SteeringWheelAngleRad > .5f * specs.EffectiveMaximumRoadWheelAngleRadians * specs.SteeringRatio, $"volant {inputs.SteeringWheelAngleRad}");
        Assert.Equal(1, inputs.RequestedGear);
        Assert.True(inputs.Throttle > 0f && inputs.Brake == 0f);
    }

    [Theory(DisplayName = "Turn : cap à l'envers, la voiture tourne du côté du couloir où il y a le plus de place")]
    [InlineData(-2f, -1)]
    [InlineData(2f, 1)]
    public void Opposite_nose_turns_toward_the_room(float left, int sign)
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        DriverInputs inputs = Run(control, At(control, Straight(control), 0f, 3.1f, left), Engine(in specs, 0f), 500);
        // Voiture poussée à gauche : plus de place à droite, le nez balaie la droite et le volant va à gauche (positif) ; et inversement.
        Assert.True(sign * inputs.SteeringWheelAngleRad > .5f * specs.EffectiveMaximumRoadWheelAngleRadians * specs.SteeringRatio, $"volant {inputs.SteeringWheelAngleRad}");
    }

    [Fact(DisplayName = "Turn : arrêt au bord, marche arrière du braquage inverse, puis marche avant")]
    public void Turn_goes_back_and_forth()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        int station = Straight(control);
        // Le nez en travers, à l'extrême gauche du couloir : le nez ne peut plus avancer.
        DriverKinematics body = At(control, station, 0f, MathF.PI / 2f, left: 6f);
        DriverInputs forward = Run(control, body, Engine(in specs, 0f), 20);
        Assert.Equal(LimitState.Turn, control.State);
        Assert.Equal(1, forward.RequestedGear);
        float forwardWheel = forward.SteeringWheelAngleRad;
        // Rendu à l'arrêt, le nez contre le bord : neutre et freins, puis la marche arrière, volant inversé.
        DriverInputs stopping = Run(control, At(control, station, 3f, MathF.PI / 2f, left: 6f), Engine(in specs, 3f), 5);
        Assert.Equal(0, stopping.RequestedGear);
        Assert.Equal(1f, stopping.Brake);
        DriverInputs reverse = Run(control, At(control, station, 0f, MathF.PI / 2f, left: 6f), Engine(in specs, 0f), 500);
        Assert.Equal(-1, reverse.RequestedGear);
        Assert.True(forwardWheel * reverse.SteeringWheelAngleRad < 0f, $"{forwardWheel} puis {reverse.SteeringWheelAngleRad}");
        Assert.Equal(1, control.TurnReversals);
    }

    [Fact(DisplayName = "Repérage : saut de 40 m en arrière, la station est retrouvée")]
    public void Locate_after_a_jump_back()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        int count = control.Path.Count, back = (int)MathF.Round(40f / control.Path.StepMeters), station = count / 2;
        Run(control, At(control, station, 30f), Engine(in specs, 30f), 5);
        Assert.InRange(control.Station, station - 1, station + 1);
        Run(control, At(control, station - back, 30f), Engine(in specs, 30f), 3);
        Assert.InRange(control.Station, station - back - 1, station - back + 1);
        // Et à travers le départ.
        Run(control, At(control, count - 2, 30f), Engine(in specs, 30f), 3);
        Run(control, At(control, 5, 30f), Engine(in specs, 30f), 3);
        Assert.InRange(control.Station, 4, 6);
    }

    [Fact(DisplayName = "Consignes : Impose au neutre, commandes identiques au bit ; Reset remet le neutre")]
    public void Neutral_setpoints_change_nothing()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl plain = NewControl(in specs), neutral = NewControl(in specs);
        int station = Straight(plain);
        for (int i = 0; i < 400; i++)
        {
            DriverKinematics body = At(plain, station + i / 100, 35f + i * .01f, left: .5f + i * .001f);
            DriverObservation observation = Engine(in specs, 35f);
            neutral.Impose(0f, float.PositiveInfinity);
            DriverInputs a = plain.GetCommand(Dt, in body, in observation, 16f), b = neutral.GetCommand(Dt, in body, in observation, 16f);
            Assert.True(a.Throttle == b.Throttle && a.Brake == b.Brake && a.SteeringWheelAngleRad == b.SteeringWheelAngleRad && a.RequestedGear == b.RequestedGear, $"pas {i}");
        }
        neutral.Impose(2f, 30f, .8f);
        neutral.Reset();
        plain.Reset();
        DriverKinematics start = At(plain, station, 35f, left: .5f);
        DriverObservation rolling = Engine(in specs, 35f);
        DriverInputs c = plain.GetCommand(Dt, in start, in rolling, 16f), d = neutral.GetCommand(Dt, in start, in rolling, 16f);
        Assert.True(c.Throttle == d.Throttle && c.Brake == d.Brake && c.SteeringWheelAngleRad == d.SteeringWheelAngleRad);
    }

    [Fact(DisplayName = "Consignes : un plafond de vitesse fait freiner, un décalage fait braquer de son côté")]
    public void Setpoints_act()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        int station = Straight(control);
        DriverKinematics body = At(control, station, 40f);
        DriverObservation observation = Engine(in specs, 40f);
        control.Impose(0f, 20f);
        DriverInputs capped = Run(control, body, observation);
        Assert.True(capped.Brake > .5f && capped.Throttle == 0f, $"frein {capped.Brake}, gaz {capped.Throttle}");
        control.Reset();
        control.Impose(0f, float.PositiveInfinity, .8f);
        Run(control, body, observation);
        float reserved = control.TargetSpeedMps;
        control.Reset();
        Run(control, body, observation);
        Assert.True(reserved < control.TargetSpeedMps, $"visée {reserved} puis {control.TargetSpeedMps}");
        control.Reset();
        control.Impose(2f, float.PositiveInfinity);
        Assert.True(Run(control, body, observation).SteeringWheelAngleRad > .02f);
        control.Impose(-2f, float.PositiveInfinity);
        Assert.True(Run(control, body, observation).SteeringWheelAngleRad < -.02f);
    }

    [Theory(DisplayName = "Consignes : posée sur la ligne décalée, la voiture ne braque pas plus que sur sa ligne (elle tient tout le décalage)")]
    [InlineData(2.8f)]
    [InlineData(-2.8f)]
    public void The_whole_shift_is_held(float shift)
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl plain = NewControl(in specs), shifted = NewControl(in specs);
        int station = Straight(plain);
        DriverObservation observation = Engine(in specs, 40f);
        shifted.Impose(shift, float.PositiveInfinity);
        // Le temps que la vitesse du décalage (nulle ici après le premier pas) s'efface.
        float onLine = Run(plain, At(plain, station, 40f), observation, 600).SteeringWheelAngleRad;
        float onShift = Run(shifted, At(shifted, station, 40f, left: shift), observation, 600).SteeringWheelAngleRad;
        Assert.InRange(MathF.Abs(onShift - onLine), 0f, .03f);
    }

    [Theory(DisplayName = "Calage : moteur à 0 tr/min, la commande passe au point mort et relance, dans les trois états")]
    [InlineData(0.0f, 0)]
    [InlineData(20f, 20)]
    [InlineData(2f, 2)]
    public void Stalled_engine_restarts(float speed, float spare)
    {
        _ = spare;
        VehicleSpecs specs = TestVehicles.Specs(Car);
        int station;
        // Drive : sur la ligne ; Slide : en travers et vite ; Turn : en travers et presque arrêtée.
        foreach ((float turn, LimitState state) in new[] { (0f, LimitState.Drive), (1.6f, speed > 5f ? LimitState.Slide : LimitState.Turn) })
        {
            LimitControl control = NewControl(in specs);
            station = Straight(control);
            DriverKinematics body = At(control, station, speed, turn);
            DriverInputs stalled = Run(control, body, Engine(in specs, speed, 0f), 10);
            Assert.Equal(state, control.State);
            Assert.True(control.Stalled);
            Assert.True(stalled.RestartEngine && stalled.RequestedGear == 0 && stalled.Throttle == 0f, $"{state} : point mort {stalled.RequestedGear}, démarreur {stalled.RestartEngine}, gaz {stalled.Throttle}");
            // Le moteur tourne de nouveau : plus de démarreur, la première est reprise.
            DriverInputs running = Run(control, body, Engine(in specs, speed, specs.EngineIdleRpm), 10);
            Assert.False(control.Stalled);
            Assert.False(running.RestartEngine);
            Assert.True(running.RequestedGear >= 1, $"{state} : rapport {running.RequestedGear}");
        }
    }

    [Fact(DisplayName = "Calage : un moteur au ralenti ne compte pas pour calé, et l'hystérésis évite les allers-retours")]
    public void Idle_is_not_a_stall()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        DriverKinematics body = At(control, Straight(control), 10f);
        Run(control, body, Engine(in specs, 10f, specs.EngineIdleRpm * .6f), 5);
        Assert.False(control.Stalled);
        Run(control, body, Engine(in specs, 10f, specs.EngineIdleRpm * .3f), 5);
        Assert.True(control.Stalled);
        Run(control, body, Engine(in specs, 10f, specs.EngineIdleRpm * .6f), 5);
        Assert.True(control.Stalled);
        Run(control, body, Engine(in specs, 10f, specs.EngineIdleRpm * .9f), 5);
        Assert.False(control.Stalled);
    }

    [Fact(DisplayName = "Marche arrière : en Drive, une voiture qui recule freine au point mort avant de repartir")]
    public void Rolling_backwards_halts_first()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl control = NewControl(in specs);
        DriverKinematics body = At(control, Straight(control), 0f);
        DriverInputs rolling = Run(control, body, Engine(in specs, -3f), 5);
        Assert.True(rolling.RequestedGear == 0 && rolling.Brake == 1f && rolling.Throttle == 0f);
        DriverInputs stopped = Run(control, body, Engine(in specs, 0f), 5);
        Assert.True(stopped.RequestedGear >= 1);
    }
}

/// <summary>Mesure d'allocations : hors parallèle.</summary>
[Collection("Allocations")]
public sealed class LimitRecoveryAllocationTests
{
    [Fact(DisplayName = "Pilote hors de sa ligne : aucune allocation dans le pas (Slide, Turn, calage, consignes)")]
    public void No_allocation_off_the_line()
    {
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        DrivableCorridor corridor = new(SyntheticStage.Oval(), new CorridorOptions { EdgeMarginMeters = 1f });
        LimitControl control = LimitTuning.Of(RacingLine.Constant(corridor, 0f).Offsets).CreateControl(in specs, corridor, LimitFixtures.Envelope(), LimitUse.Full);
        Vector2 point = control.Path.Points[10], tangent = control.Path.Tangents[10];
        float yaw = MathF.Atan2(tangent.Y, tangent.X);
        DriverKinematics Pose(float speed, float turn) => new(new Vector3(point, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw + turn), new Vector3(MathF.Cos(yaw + turn), MathF.Sin(yaw + turn), 0f) * speed, 0f);
        DriverObservation Obs(float speed, float rpm) => new() { ForwardSpeedMps = speed, EngineRpm = rpm, WheelSpeedsRadPerSec = new Vector4(120f) };
        (DriverKinematics, DriverObservation)[] cases =
        [
            (Pose(40f, 0f), Obs(40f, 6000f)), (Pose(20f, 2f), Obs(20f, 6000f)), (Pose(2f, 3f), Obs(2f, 3000f)), (Pose(0f, 3f), Obs(0f, 0f)),
            (Pose(0f, 3f), Obs(-3f, 3000f)), (Pose(30f, 0f), Obs(30f, 6000f)),
        ];
        for (int i = 0; i < 200; i++)
            foreach ((DriverKinematics body, DriverObservation observation) in cases) { control.Impose(1f, 30f); control.GetCommand(.002f, in body, in observation, 16f); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
            foreach ((DriverKinematics body, DriverObservation observation) in cases) { control.Impose(i % 2 == 0 ? 1f : -1f, 30f); control.GetCommand(.002f, in body, in observation, 16f); }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
