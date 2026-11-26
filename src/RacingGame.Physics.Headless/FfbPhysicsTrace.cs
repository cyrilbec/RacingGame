using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

internal sealed class FfbPhysicsTrace
{
    private readonly TextWriter _writer;
    private long _attempt;

    /// <summary>Writes one row every <c>decimation</c> ticks (tick 0 is always written). Use 10 at 4 000 Hz.</summary>
    public int Decimation { get; }

    public FfbPhysicsTrace(TextWriter writer, int decimation = 1)
    {
        if (decimation < 1) throw new ArgumentOutOfRangeException(nameof(decimation));
        Decimation = decimation;
        _writer = writer;
        _writer.Write("scenario,attempt,tick,time_seconds,valid,raw_torque_nm,left_pivot_nm,right_pivot_nm");
        _writer.Write(",steering_rad,throttle,brake,clutch,handbrake,requested_gear,speed_mps,longitudinal_speed_mps,yaw_rate_rad_s,lateral_accel_mps2,yaw_radius_m,actual_fl_steering_rad,actual_fr_steering_rad,x_m,y_m,z_m");
        _writer.Write(",alignment_nm,road_nm,front_saturation_nm,rear_slip_nm,longitudinal_slip_nm,front_saturation_01,rear_slip_01,longitudinal_slip_01,abs_nm");
        foreach (string wheel in new[] { "fl", "fr", "rl", "rr" })
            _writer.Write($",{wheel}_contact,{wheel}_surface,{wheel}_dominant_weight,{wheel}_fz_n,{wheel}_fx_n,{wheel}_fy_n,{wheel}_slip_ratio,{wheel}_slip_angle_rad,{wheel}_effective_slip_angle_rad,{wheel}_grip_utilization,{wheel}_mz_nm,{wheel}_pivot_nm,{wheel}_trail_m,{wheel}_static_twist_nm,{wheel}_pivot_fz_nm,{wheel}_pivot_fx_nm,{wheel}_pivot_fy_nm,{wheel}_pivot_rolling_mz_nm,{wheel}_pivot_static_twist_nm,{wheel}_wheel_to_column,{wheel}_steering_rad");
        _writer.WriteLine();
    }

    public FfbPhysicsTraceContext Begin(string scenario, in VehicleFrame frame)
    {
        FfbPhysicsTraceContext context = new(++_attempt, scenario);
        Write(in context, 0, 0, in frame, default, default);
        return context;
    }

    public void Write(in FfbPhysicsTraceContext context, long tick, double timeSeconds, in VehicleFrame frame,
        in DriverInputs inputs, in PhysicsTelemetry telemetry)
    {
        if (tick % Decimation != 0) return;
        ForceFeedbackOutput output = frame.ForceFeedback.GetValueOrDefault();
        VehicleState state = frame.State;
        float longitudinalSpeed = Vector3.Dot(state.LinearVelocityMps, Vector3.Transform(Vector3.UnitX, state.Orientation));
        float speed = state.LinearVelocityMps.Length();
        float yawRate = state.AngularVelocityRadPerSec.Z;
        float yawRadius = MathF.Abs(yawRate) > 1e-4f ? speed / yawRate : 0f;
        int valid = tick != 0 && output.IsValid ? 1 : 0;
        float reconstructed = telemetry.FrontLeft.SteeringPivotMomentNm * telemetry.FrontLeft.WheelToColumnRatio
            + telemetry.FrontRight.SteeringPivotMomentNm * telemetry.FrontRight.WheelToColumnRatio;
        if (valid != 0 && (MathF.Abs(reconstructed - output.SteeringWheelTorqueNm) > 2e-4f
            || MathF.Abs(output.AlignmentNm + output.RoadNm - output.SteeringWheelTorqueNm) > 2e-4f))
            throw new InvalidOperationException($"La décomposition du couple FFB ne se referme pas ({reconstructed:R}/{output.SteeringWheelTorqueNm:R} N·m).");
        _writer.Write(FormattableString.Invariant(
            $"{context.Scenario},{context.Attempt},{tick},{timeSeconds:R},{valid},{output.SteeringWheelTorqueNm:R},{output.FrontLeftPivotMomentNm:R},{output.FrontRightPivotMomentNm:R},{inputs.SteeringWheelAngleRad:R},{inputs.Throttle:R},{inputs.Brake:R},{inputs.Clutch:R},{inputs.Handbrake:R},{inputs.RequestedGear},{speed:R},{longitudinalSpeed:R},{yawRate:R},{speed * yawRate:R},{yawRadius:R},{telemetry.FrontLeft.SteeringAngleRadians:R},{telemetry.FrontRight.SteeringAngleRadians:R},{state.PositionMeters.X:R},{state.PositionMeters.Y:R},{state.PositionMeters.Z:R},{output.AlignmentNm:R},{output.RoadNm:R},{output.FrontSaturationNm:R},{output.RearSlipNm:R},{output.LongitudinalSlipNm:R},{output.FrontSaturation01:R},{output.RearSlipActivation01:R},{output.LongitudinalSlip01:R},{output.AbsNm:R}"));
        WriteWheel(telemetry.FrontLeft);
        WriteWheel(telemetry.FrontRight);
        WriteWheel(telemetry.RearLeft);
        WriteWheel(telemetry.RearRight);
        _writer.WriteLine();
    }

    private void WriteWheel(in WheelTelemetry wheel) => _writer.Write(FormattableString.Invariant(
        $",{(wheel.HasContact ? 1 : 0)},{wheel.Surface},{wheel.DominantSurfaceWeight:R},{wheel.NormalLoadNewtons:R},{wheel.LongitudinalForceNewtons:R},{wheel.LateralForceNewtons:R},{wheel.LongitudinalSlipRatio:R},{wheel.SlipAngleRadians:R},{wheel.EffectiveSlipAngleRadians:R},{wheel.GripUtilization:R},{wheel.AligningMomentNm:R},{wheel.SteeringPivotMomentNm:R},{wheel.PneumaticTrailMeters:R},{wheel.StaticTwistMomentNm:R},{wheel.NormalForcePivotMomentNm:R},{wheel.LongitudinalForcePivotMomentNm:R},{wheel.LateralForcePivotMomentNm:R},{wheel.RollingAligningPivotMomentNm:R},{wheel.StaticTwistPivotMomentNm:R},{wheel.WheelToColumnRatio:R},{wheel.SteeringAngleRadians:R}"));
}

internal readonly record struct FfbPhysicsTraceContext(long Attempt, string Scenario);
