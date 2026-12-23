using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Race;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Plans 142 et 144, branchement dans <see cref="AiDriver"/> : sans vue liée, les planificateurs ne changent rien.</summary>
public sealed class AiDriverSansVueTests
{
    private static (AiDriver Driver, RacingLine Line) Build(bool planners, bool bindNull = false)
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(SyntheticStage.Oval()), 0);
        AiDriver driver = planners
            ? new AiDriver(in specs, line, capability, .9f) { Tactics = new TacticalPlanner(.5f) }
            : new AiDriver(in specs, line, capability, .9f);
        if (bindNull) driver.BindRaceView(null, 7);
        return (driver, line);
    }

    private static DriverInputs Command(AiDriver driver, RacingLine line, int step)
    {
        int count = line.Corridor.Count, node = step / 20 % count;
        Vector2 point = line.Points[node], next = line.Points[(node + 1) % count], tangent = Vector2.Normalize(next - point);
        const float speed = 35f;
        DriverKinematics body = new(new Vector3(point + new Vector2(-tangent.Y, tangent.X) * .4f, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(tangent.Y, tangent.X)), new Vector3(tangent * speed, 0f), 0f);
        return driver.GetCommand(new DriverStep(step, .001f), new DriverObservation(speed, 5000f, speed, Kinematics: body));
    }

    [Theory(DisplayName = "AiDriver : avec ses planificateurs mais sans vue liée (ou vue retirée), les commandes sont celles du pilote sans planificateur, au bit près, et rien n'est appliqué")]
    [InlineData(false)]
    [InlineData(true)]
    public void Sans_vue_le_pilote_est_inchange(bool bindNull)
    {
        (AiDriver plain, RacingLine line) = Build(false);
        (AiDriver planned, _) = Build(true, bindNull);
        Assert.True(planned.UsesRaceView);
        Assert.False(plain.UsesRaceView);
        plain.Reset();
        planned.Reset();
        for (int step = 0; step < 2000; step++)
        {
            DriverInputs a = Command(plain, line, step), b = Command(planned, line, step);
            Assert.Equal((a.SteeringWheelAngleRad, a.Throttle, a.Brake, a.RequestedGear), (b.SteeringWheelAngleRad, b.Throttle, b.Brake, b.RequestedGear));
            Assert.Equal(plain.OffLineMeters, planned.OffLineMeters);
        }
        Assert.Equal(0f, planned.LateralShiftMeters);
        Assert.Equal(float.PositiveInfinity, planned.SpeedCapMps);
        Assert.Equal(RacecraftMode.Free, planned.RaceMode);
        Assert.Equal(0f, planned.OffShiftedLineMeters - planned.OffLineMeters);
    }

    [Fact(DisplayName = "AiDriver : la minuterie du plan est décalée par voiture sans changer le pilote, et Reset remet le plan à zéro")]
    public void Reset_remet_le_plan_a_zero()
    {
        (AiDriver driver, RacingLine line) = Build(true);
        driver.BindRaceView(new RaceView(line.Corridor.LengthMeters, true), 5);
        driver.Reset();
        Assert.Equal(0f, driver.LateralShiftMeters);
        Assert.Equal(float.PositiveInfinity, driver.SpeedCapMps);
        Assert.Equal(RacecraftMode.Free, driver.RaceMode);
        Assert.Equal(1f, driver.AirGripShare);
    }

    [Fact(DisplayName = "AiDriver : le décalage part, s'arrête et repart en sens inverse sans saut de sa vitesse")]
    public void Le_decalage_n_a_pas_de_saut_de_vitesse()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        StageSetup stage = SyntheticStage.Oval();
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        AiDriver driver = new(in specs, line, AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs), .9f) { Tactics = new TacticalPlanner(stage.Course.Road, line, .5f) };
        RaceView view = new(line.Corridor.LengthMeters, true);
        driver.BindRaceView(view, 5);
        driver.Reset();
        const float Dt = .001f;
        float last = 0f, rate = 0f, reached = 0f;
        for (int step = 0; step < 4000; step++)
        {
            // Une voiture à côté, à droite puis à gauche : elle pousse le décalage d'un bord vers l'autre.
            float station = step / 20 % line.Corridor.Count * line.Corridor.SpacingMeters, side = step < 2000 ? -1f : 1f;
            view.Clear();
            view.Set(5, new RaceViewCar(true, false, station, .4f, 35f, 0f, 2.2f, .95f, 0f, 0f));
            view.Set(6, new RaceViewCar(true, false, station, .4f + side * 1.6f, 35f, 0f, 2.2f, .95f, 0f, 0f));
            view.Seal();
            Command(driver, line, step);
            float now = (driver.LateralShiftMeters - last) / Dt;
            // 0,1 m/s : le dernier pas finit sur la consigne, à moins de 0,1 mm ; un départ ou un demi-tour sans borne sauterait de 2,5 à 5 m/s.
            Assert.True(MathF.Abs(now - rate) <= AiDriver.ShiftAccelerationMps2 * Dt + .1f, $"pas {step} : {rate} puis {now} m/s");
            Assert.InRange(MathF.Abs(now), 0f, AiDriver.ShiftRateMps + .01f);
            (last, rate) = (driver.LateralShiftMeters, now);
            reached = MathF.Max(reached, MathF.Abs(last));
        }
        Assert.True(reached > .5f, $"décalage au plus {reached} m");
    }
}
