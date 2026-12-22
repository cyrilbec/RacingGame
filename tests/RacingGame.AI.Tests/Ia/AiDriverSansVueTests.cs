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
}
