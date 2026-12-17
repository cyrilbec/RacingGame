using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

public sealed partial class FfbPhysicsScenarios
{
    // Signed virtual work at the steering wheel, before any processing. Both cars have no assist curve.
    private readonly record struct Sources(double Mz, double Fy, double Fz, double Fx, double Other)
    {
        public double Sum => Mz + Fy + Fz + Fx + Other;
        public static Sources From(in WheelTelemetry w)
        {
            double ratio = w.WheelToColumnRatio;
            return new(ratio * w.RollingAligningPivotMomentNm, ratio * w.LateralForcePivotMomentNm,
                ratio * w.NormalForcePivotMomentNm, ratio * w.LongitudinalForcePivotMomentNm,
                ratio * (w.StaticTwistPivotMomentNm + w.GyroscopicPivotMomentNm));
        }

        public override string ToString() => FormattableString.Invariant($"{Mz:F4},{Fy:F4},{Fz:F4},{Fx:F4},{Other:F4}");
    }

    private readonly record struct Split(Sources Inner, Sources Outer, float Column, float Force, float Speed, float Angle);

    public void ColumnReport(string id)
    {
        const float radius = 24f, start = 11.5f;
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "column", trace, Dt, Hz,
            tires: TireStartConditions.Optimal(in specs, 20f));
        trial.Accelerate(start, gear: 1, timeoutSeconds: 20f);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, radius);
        double maxError = 0;
        Split Read()
        {
            // Left turn throughout, even when the outside load begins to fall.
            WheelTelemetry inner = trial.Telemetry.FrontLeft, outer = trial.Telemetry.FrontRight;
            Sources a = Sources.From(inner), b = Sources.From(outer);
            double error = Math.Abs(a.Sum + b.Sum - trial.Torque);
            if (!(error <= .001)) throw new InvalidOperationException($"Column mismatch {error} Nm");
            maxError = Math.Max(maxError, error);
            return new(a, b, trial.Torque, Math.Abs(inner.LateralForceNewtons) + Math.Abs(outer.LateralForceNewtons),
                trial.Speed, trial.Command.SteeringWheelAngleRad);
        }

        List<Split> ramp = [];
        int limited = 0;
        for (int tick = -4 * Hz; tick < 36 * Hz; tick++)
        {
            CircleStep(trial, center, radius, start + Math.Max(0, tick) * Dt * .6f, 1f);
            if (tick < 0) continue;
            ramp.Add(Read());
            if (FrontAxleUtilization(trial.Telemetry) >= .985f && ++limited >= Hz / 2) break;
        }
        if (limited < Hz / 2) throw new InvalidOperationException("Front saturation not reached");

        void Print(string phase, Split s) => Console.WriteLine(FormattableString.Invariant(
            $"134 {id} {phase} speed_mps={s.Speed:F3} steer_rad={s.Angle:F3} Fy_N={s.Force:F1} column_Nm={s.Column:F4} [Mz,Fy,Fz,Fx,twist+gyro] inner={s.Inner} outer={s.Outer}"));
        float peakForce = ramp.Max(s => s.Force);
        Print("peakMz", ramp.MaxBy(s => Math.Abs(s.Inner.Mz + s.Outer.Mz)));
        Split peak = ramp.MaxBy(s => Math.Abs(s.Column));
        Print("peakColumn", peak);
        Split r98 = ramp.First(s => s.Force >= .98f * peakForce);
        Print("R98", r98);
        Print("release", ramp[^1]);
        DriverInputs command = trial.Command;
        for (int i = 1; i <= Hz; i++)
        {
            trial.Step(command with { SteeringWheelAngleRad = command.SteeringWheelAngleRad * (1f - (float)i / Hz) });
            Split sample = Read();
            if (i % (Hz / 4) == 0) Print($"release+{i}", sample);
        }
        Console.WriteLine(FormattableString.Invariant($"134 {id} R98={100 * Math.Abs(r98.Column / peak.Column):F3}% steps={ramp.Count + Hz} maxError_Nm={maxError:G5}"));
    }
}
