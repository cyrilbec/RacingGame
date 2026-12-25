using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Race;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Recul du pilote, de base comme à la limite : une voiture retenue par un mur sous gaz fait patiner ses roues motrices, que la boîte doit voir s'arrêter avant de prendre la marche arrière.</summary>
public sealed class AiDriverRecoveryTests
{
    [Theory(DisplayName = "IA de base et à la limite : nez contre un mur, elle passe la marche arrière malgré les roues qui patinent et repart")]
    [InlineData(false)]
    [InlineData(true)]
    public void Backs_out_of_a_wall_it_is_nose_against(bool atTheLimit)
    {
        const string id = "porsche_992_gt3_cup";
        VehicleSpecs specs = TestVehicles.Specs(id);
        // Le pilote à la limite ne roule que sur une boucle : la même ligne droite et son mur, refermées.
        SyntheticStage.Segment straight = SyntheticStage.Segment.Straight(400f), turn = SyntheticStage.Segment.Left(90f, MathF.PI);
        StageSetup stage = SyntheticStage.Build(atTheLimit ? [straight, turn, straight, turn] : [straight], loop: atTheLimit, SurfaceMaterialId.Grass, halfWidth: 30f,
            wall: new SyntheticStage.Wall(0f, 400f, 7f));
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        AiDriver driver = new(in specs, line, AiDriverScenarios.CapabilityOf(id, in specs), .85f)
        {
            Limit = atTheLimit ? LimitTuning.Of(line.Offsets).CreateControl(in specs, line.Corridor, LimitFixtures.Envelope(), new LimitUse(.7f, .6f, .8f)) : null,
        };
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain, rate: new SimulationRate(1000));
        // Sur l'herbe, où les roues motrices s'emballent : en travers, le nez presque au mur de droite (face à 7 m de l'axe).
        VehicleSpawn start = stage.GetSpawn(in specs, out _);
        VehicleSpawn nosed = start with
        {
            PositionMeters = new Vector3(60f, -4.3f, start.PositionMeters.Z),
            Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2f),
        };
        session.Reset(in nosed);

        // Repartie : après le recul, de nouveau en marche avant, loin du mur.
        bool reversed = false, restarted = false;
        float farthest = 0f;
        // Le pilote à la limite finit par un demi-tour en plusieurs manœuvres, au pas : 40 s, le seuil de H4.
        for (int step = 0; step < (atTheLimit ? 40_000 : 20_000) && !restarted; step++)
        {
            VehicleFrame car = session.Advance().Vehicle;
            reversed |= car.GearChange is { EngagedGear: -1 };
            farthest = MathF.Max(farthest, Vector3.Distance(car.State.PositionMeters, nosed.PositionMeters));
            restarted = reversed && !driver.IsRecovering && car.State.Gear > 0 && farthest > 8f && car.State.LinearVelocityMps.Length() > 2f;
        }

        Assert.True(driver.RecoveryCount >= 1, "la voiture devait être retenue par le mur et reculer");
        Assert.True(restarted, $"la voiture reste arrêtée : marche arrière {(reversed ? "passée" : "jamais passée")}, {farthest:F1} m du départ, {driver.RecoveryCount} recul(s)");
    }

    [Theory(DisplayName = "IA de base et à la limite : derrière une voiture arrêtée, le plafond nul du plan la tient arrêtée, sans avancer au pas ni reculer")]
    [InlineData(false)]
    [InlineData(true)]
    public void A_null_cap_holds_the_car_at_a_standstill(bool atTheLimit)
    {
        const string id = "porsche_992_gt3_cup";
        VehicleSpecs specs = TestVehicles.Specs(id);
        StageSetup stage = SyntheticStage.Oval();
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        RoadAlignment road = stage.Course.Road;
        AiDriver driver = new(in specs, line, AiDriverScenarios.CapabilityOf(id, in specs), .85f)
        {
            Limit = atTheLimit ? LimitTuning.Of(line.Offsets).CreateControl(in specs, line.Corridor, LimitFixtures.Envelope(), new LimitUse(.7f, .6f, .8f)) : null,
            Tactics = new TacticalPlanner(road, line, .5f),
        };
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain, rate: new SimulationRate(1000));
        RaceView view = new(road.Length, road.IsLoop);
        driver.BindRaceView(view, 1);
        VehicleSpawn start = stage.GetSpawn(in specs, out _);
        session.Reset(in start);

        // Une voiture arrêtée, 2,5 m entre les pare-chocs : sous la distance d'arrêt, le plan plafonne à zéro. La vue reste figée : ce qui compte est que la voiture ne bouge pas.
        Vector3 origin = start.PositionMeters;
        RoadProjection me = road.Project(new Vector2(origin.X, origin.Y));
        view.Set(1, new RaceViewCar(true, false, me.Station, me.Offset, 0f, 0f, 2.2f, .95f, 0f, 0f));
        view.Set(2, new RaceViewCar(true, false, me.Station + 6.9f, me.Offset, 0f, 0f, 2.2f, .95f, 0f, 0f));
        view.Seal();

        VehicleFrame car = default;
        for (int step = 0; step < 15_000; step++) car = session.Advance().Vehicle;

        Assert.Equal(0f, driver.SpeedCapMps);
        float moved = Vector3.Distance(car.State.PositionMeters, origin);
        Assert.True(moved < .5f, $"la voiture a avancé de {moved:F2} m, frein {driver.BrakeCommand}, gaz {driver.ThrottleCommand}");
        Assert.Equal(0, driver.RecoveryCount);

        // La voie libre, elle repart : la retenue n'a pas calé le moteur.
        view.Clear();
        view.Set(1, new RaceViewCar(true, false, me.Station, me.Offset, 0f, 0f, 2.2f, .95f, 0f, 0f));
        view.Seal();
        for (int step = 0; step < 5_000; step++) car = session.Advance().Vehicle;
        Assert.True(car.State.LinearVelocityMps.Length() > 3f, $"elle ne repart pas : {car.State.LinearVelocityMps.Length():F2} m/s, {driver.RecoveryCount} recul(s)");
        Assert.Equal(0, driver.RecoveryCount);
    }

    [Fact(DisplayName = "IA de base : la marche avant refusée par des roues qui tournent encore en arrière, elle lève le pied et freine")]
    public void Lifts_and_brakes_while_the_forward_gear_is_refused()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(SyntheticStage.Oval()), 0);
        AiDriver driver = new(in specs, line, AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs), .85f);
        DriverKinematics body = new(new Vector3(line.Points[0], .5f), Quaternion.Identity, Vector3.Zero, 0f);
        GearChangeTelemetry refused = new(1, -1, GearShiftPhase.Idle, GearEngagementRefusal.Overrev, -60f, 8000f);

        DriverInputs command = driver.GetCommand(new DriverStep(0, .001f), new DriverObservation(0f, 8000f, 0f, GearChange: refused, Kinematics: body));

        Assert.Equal(0f, command.Throttle);
        Assert.True(command.Brake > 0f);
        Assert.Equal(1, command.RequestedGear);
    }
}
