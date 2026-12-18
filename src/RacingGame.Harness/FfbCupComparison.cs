using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

public sealed partial class FfbPhysicsScenarios
{
    // One change per run. Match wheel stiffness at rest without moving suspension hardpoints.
    public void CupComparison()
    {
        float Ratio2(bool front) => AxleKinematics.RestLeverRatioSquared(
            vehicle.GetSuspension(front).Kinematics!, vehicle.WheelRadius(front));
        float f = Ratio2(true), r = Ratio2(false);
        var front = vehicle.GetSuspension(true);
        var rear = vehicle.GetSuspension(false);
        Console.WriteLine(FormattableString.Invariant($"Cup levers={MathF.Sqrt(f):F5}/{MathF.Sqrt(r):F5}"));
        Run("stock", vehicle);
        Run("front85", vehicle with { FrontSuspension = front with { SpringRateNPerMeter = 85200 / f } });
        Run("rear106", vehicle with { RearSuspension = rear with { SpringRateNPerMeter = 106600 / r } });

        void Run(string label, VehicleSpecs specs)
        {
            var scenario = new FfbPhysicsScenarios(specs, null, Hz);
            scenario.CupCircle(label, f, r);
            scenario.ColumnReport(label);
        }
    }

    private void CupCircle(string label, float f, float r)
    {
        const float radius = 80f;
        float speed = MathF.Sqrt(9.81f * radius);
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        Trial Start()
        {
            Trial t = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), label, trace, Dt, Hz,
                tires: TireStartConditions.Optimal(in specs, 20f));
            t.Accelerate(speed, gear: 2, timeoutSeconds: 20f);
            return t;
        }
        Trial circle = Start();
        Vector2 center = XY(circle.Frame.State.PositionMeters) + new Vector2(0f, radius);
        float angle = 0, slip = 0, yaw = 0, ratio = 0, v = 0, radiusSum = 0;
        for (int i = 0; i < 9 * Hz; i++)
        {
            CircleStep(circle, center, radius, speed, 1f, 2);
            if (i < 8 * Hz) continue;
            var l = circle.Telemetry.FrontLeft;
            var o = circle.Telemetry.FrontRight;
            angle += circle.Command.SteeringWheelAngleRad;
            slip += Math.Abs(o.SlipAngleRadians);
            yaw += circle.Frame.State.AngularVelocityRadPerSec.Z;
            ratio += 2f / (l.WheelToColumnRatio + o.WheelToColumnRatio);
            v += circle.Speed;
            radiusSum += Vector2.Distance(XY(circle.Frame.State.PositionMeters), center);
        }
        Trial brake = Start();
        float Load() => brake.Telemetry.FrontLeft.NormalLoadNewtons + brake.Telemetry.FrontRight.NormalLoadNewtons;
        for (int i = 0; i < Hz * 2; i++)
            brake.Step(new DriverInputs { RequestedGear = 2, Throttle = Math.Clamp(.18f + .21f * (speed - brake.Speed), 0f, .92f) });
        float load0 = Load(), speed0 = brake.Speed;
        for (int i = 0; i < Hz / 2; i++)
            brake.Step(new DriverInputs { RequestedGear = 2, Brake = .5f });
        float deg = 180f / MathF.PI / Hz;
        if (!float.IsFinite(angle + slip + yaw + ratio + v + radiusSum + load0 + Load() + brake.Speed))
            throw new InvalidOperationException("Non-finite Cup comparison");
        Console.WriteLine(FormattableString.Invariant($"Cup {label} rates={f * vehicle.GetSuspension(true).SpringRateNPerMeter:F1}/{r * vehicle.GetSuspension(false).SpringRateNPerMeter:F1} radius={radiusSum / Hz:F2} speed={v / Hz:F3} steer={angle * deg:F3} ratio={ratio / Hz:F3} slip={slip * deg:F3} yaw={yaw * deg:F3} brake={speed0:F3}/{brake.Speed:F3} load={load0:F1}/{Load():F1}"));
    }
}
