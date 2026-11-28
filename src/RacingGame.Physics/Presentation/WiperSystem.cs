using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Position of the wiper stalk. Each step goes one notch: <c>Off</c> → <c>Intermittent</c> → <c>Low</c> → <c>High</c>.</summary>
public enum WiperMode : byte { Off, Intermittent, Low, High }

/// <summary>State of the wiper motor. <c>Stopped</c> includes the pause between two intermittent cycles.</summary>
public enum WiperMotorState : byte { Stopped, Running, Braking }

/// <summary>Mechanical events of one physics step (the clack of the parking stop, the slack of the linkage at each reversal).</summary>
[Flags]
public enum WiperEvents : byte { None = 0, Start = 1, Park = 2, Reversal = 4 }

/// <summary>DC motor and gearbox. Cycle rates are the nominal ones: dry glass, vehicle at rest, no lift (see <see cref="WiperSystem"/>).</summary>
public sealed record WiperMotorSpecs
{
    /// <summary>Wiping cycles (one out-and-back stroke, one crank turn) per minute at the low speed, nominal load. Default 45.</summary>
    public float CyclesPerMinuteLow { get; init; } = 45f;
    /// <summary>Wiping cycles per minute at the high speed, nominal load. Default 65.</summary>
    public float CyclesPerMinuteHigh { get; init; } = 65f;
    /// <summary>Rest between two intermittent cycles (s). Default 4.</summary>
    public float IntermittentPauseSeconds { get; init; } = 4f;
    /// <summary>Rotor speed without load at the high speed (rpm): sets the gear ratio. Default 3000.</summary>
    public float NoLoadRotorRpmHigh { get; init; } = 3000f;
    /// <summary>Stall torque over the largest torque of the nominal load: how much the motor can still slow down (&gt; 1). Default 2.5.</summary>
    public float StallTorqueRatio { get; init; } = 2.5f;
    /// <summary>Current drawn at the stall torque (A); the current is proportional to the load torque. Default 18.</summary>
    public float StallCurrentAmps { get; init; } = 18f;
    /// <summary>Current drawn without load (A). Default 1.</summary>
    public float NoLoadCurrentAmps { get; init; } = 1f;
    /// <summary>Time of the short-circuit braking that stops the crank on the parking contact (s). Default 0.05.</summary>
    public float BrakeSeconds { get; init; } = .05f;
    /// <summary>Time to go from rest to the no-load speed (s). Default 0.08.</summary>
    public float SpinUpSeconds { get; init; } = .08f;
}

/// <summary>Rubber on dry glass.</summary>
public sealed record WiperFrictionSpecs
{
    /// <summary>Static friction coefficient (&gt; dynamic). Default 1.0.</summary>
    public float StaticCoefficient { get; init; } = 1f;
    /// <summary>Dynamic friction coefficient. Default 0.7.</summary>
    public float DynamicCoefficient { get; init; } = .7f;
    /// <summary>Sliding speed under which the blade sticks and slips (m/s). Default 0.12.</summary>
    public float StickSlipSpeedMps { get; init; } = .12f;
    /// <summary>Static friction coefficient on wet glass. Default 0.25.</summary>
    public float WetStaticFriction { get; init; } = .25f;
    /// <summary>Dynamic friction coefficient on wet glass. Default 0.15.</summary>
    public float WetDynamicFriction { get; init; } = .15f;
}

/// <summary>One blade of the linkage.</summary>
public sealed record WiperBladeSpecs
{
    /// <summary>Signed sweep (rad): the blade goes from its rest angle 0 to this angle.</summary>
    public float SweepAngleRad { get; init; } = 1.2f;
    /// <summary>Phase of the blade on the crank (rad): 0 = in tandem with the crank, π = in opposition.</summary>
    public float PhaseRad { get; init; }
    /// <summary>Effective radius of the contact of the blade with the glass, from the pivot (m).</summary>
    public float RadiusMeters { get; init; } = .55f;
    /// <summary>Spring preload of the blade on the glass (N).</summary>
    public float PreloadNewtons { get; init; } = 9f;
    /// <summary>Rotation that maps body-frame vectors (ISO: X forward, Y left, Z up) to this blade's glass frame (see <see cref="WiperDynamics"/>). Filled from the model's marker.</summary>
    public Quaternion GlassFromBody { get; init; } = Quaternion.Identity;
    /// <summary>Pivot in the body frame (m), for the sound. Filled from the model's marker.</summary>
    public Vector3 PivotBodyMeters { get; init; }
}

/// <summary>Everything the physics needs to move and make the wipers sound (the resolved <c>visual.wipers</c> section).</summary>
public sealed record WiperSpecs
{
    public const int MaxBlades = 4;
    public WiperMotorSpecs Motor { get; init; } = new();
    public WiperFrictionSpecs Friction { get; init; } = new();
    /// <summary>1 to <see cref="MaxBlades"/> blades.</summary>
    public IReadOnlyList<WiperBladeSpecs> Blades { get; init; } = [new()];
    /// <summary>Fraction of the passive yaw that remains while the motor drives the blades (0 to 1). Default 0.2.</summary>
    public float DrivenYawFactor { get; init; } = .2f;
    /// <summary>Motor in the body frame (m), for the sound. Filled from the model's marker.</summary>
    public Vector3 MotorBodyMeters { get; init; }
    /// <summary>Passive dynamics of each blade (lift, yaw, buffeting).</summary>
    public WiperSettings Dynamics { get; init; } = new();
}

/// <summary>Per-blade state of the last step. Angles in rad, force in N, speed in m/s.</summary>
public struct WiperBladeState
{
    /// <summary>Angle driven by the linkage, 0 at rest.</summary>
    public float DriveAngleRad;
    /// <summary>Yaw about the glass normal as displayed: the driven angle is added to it by the viewer.</summary>
    public float YawRad;
    public float LiftRad;
    /// <summary>Sliding speed of the contact on the glass (m/s).</summary>
    public float SlipSpeedMps;
    /// <summary>Spring preload minus aerodynamic lift, never negative (N); zero when the blade has left the glass.</summary>
    public float NormalForceNewtons;
    /// <summary>Stick-slip intensity, 0 to 1: peaks when the blade reverses (sliding speed under the threshold) while the motor turns.</summary>
    public float StickSlip01;
    /// <summary>Friction torque of this blade brought back to the crank (N·m).</summary>
    public float CrankTorqueNm;
    /// <summary>Wetness of the glass under the blade, 0 dry to 1 wet (as given to <see cref="WiperSystem.Step"/>).</summary>
    public float Wetness01;
}

/// <summary>What the viewer needs per frame: angles of up to four blades, in the order of the blades.</summary>
public readonly record struct WiperPresentation(int BladeCount, Vector4 DriveAnglesRad, Vector4 YawRad, Vector4 LiftRad,
    WiperMotorState MotorState)
{
    public static WiperPresentation Lerp(in WiperPresentation a, in WiperPresentation b, float t) => new(b.BladeCount,
        Vector4.Lerp(a.DriveAnglesRad, b.DriveAnglesRad, t), Vector4.Lerp(a.YawRad, b.YawRad, t),
        Vector4.Lerp(a.LiftRad, b.LiftRad, t), b.MotorState);
}

/// <summary>
/// Windscreen wiper system: stalk mode → DC motor with load-dependent speed → sinusoidal linkage → blades that rub on the
/// glass. Pure logic, no Godot, no allocation per step; durations do not depend on the step (the crank advances by
/// ω·dt). All quantities are SI.
/// </summary>
/// <remarks>
/// <para>Calibration: the motor line is ω = ω0·(1 − τ/τs). From the nominal cycle rates, the stall torque τs
/// (<see cref="WiperMotorSpecs.StallTorqueRatio"/> × the largest nominal load torque) and ω0 of each speed are chosen
/// so that a cycle takes exactly 60/cpm seconds under the nominal load (dynamic friction at the spring preload, no lift).
/// A heavier load then slows the cycle, a blade that lifts off speeds it up.</para>
/// <para>Linkage: θ_blade(φ) = A/2·(1 − cos(φ + p)); φ = 0 is the parking position of the crank. The friction torque of a
/// blade reaches the crank multiplied by |dθ/dφ|.</para>
/// <para>The lift of each blade comes from its own <see cref="WiperDynamics"/>, whose
/// <see cref="WiperDynamics.ContactLoadFraction"/> sets the normal force: the one and only contact-pressure law.</para>
/// </remarks>
public sealed class WiperSystem
{
    private const float TwoPi = MathF.Tau;
    private const float MinSpeedFraction = .05f;
    private const int CalibrationSamples = 720;

    private readonly WiperSpecs _specs;
    private readonly WiperDynamics[] _dynamics;
    private readonly WiperBladeState[] _blades;
    private readonly float[] _previousHalfTurn;
    private readonly float _omegaLow, _omegaHigh, _stallTorque, _gearRatio;
    private float _crankAngle, _omega, _pause, _brakeDecel, _drivenBlend;
    private WiperMotorState _state;
    private WiperEvents _events;
    private float _loadTorque;

    /// <param name="specs">Specs of the wipers.</param>
    /// <param name="calibration">Specs from which the motor is calibrated; defaults to <paramref name="specs"/>. Diagnostics: run a heavier load on a motor calibrated for the nominal one.</param>
    public WiperSystem(WiperSpecs specs, WiperSpecs? calibration = null)
    {
        ArgumentNullException.ThrowIfNull(specs);
        if (specs.Blades.Count is < 1 or > WiperSpecs.MaxBlades)
            throw new ArgumentException($"A wiper system has 1 to {WiperSpecs.MaxBlades} blades.", nameof(specs));
        _specs = specs;
        int count = specs.Blades.Count;
        _dynamics = new WiperDynamics[count];
        _blades = new WiperBladeState[count];
        _previousHalfTurn = new float[count];
        for (int i = 0; i < count; i++) _dynamics[i] = new WiperDynamics(specs.Dynamics);

        WiperSpecs basis = calibration ?? specs;
        float[] load = new float[CalibrationSamples];
        float peak = 0f;
        for (int k = 0; k < CalibrationSamples; k++)
        {
            float phi = TwoPi * k / CalibrationSamples, sum = 0f;
            foreach (WiperBladeSpecs blade in basis.Blades)
                sum += basis.Friction.DynamicCoefficient * blade.PreloadNewtons * blade.RadiusMeters * MathF.Abs(DriveSlope(blade, phi));
            load[k] = sum;
            peak = MathF.Max(peak, sum);
        }
        _stallTorque = MathF.Max(peak, 1e-6f) * specs.Motor.StallTorqueRatio;
        double inverseMean = 0d;
        foreach (float torque in load) inverseMean += 1d / (1d - torque / _stallTorque);
        inverseMean /= CalibrationSamples;
        _omegaLow = (float)(inverseMean * TwoPi * specs.Motor.CyclesPerMinuteLow / 60d);
        _omegaHigh = (float)(inverseMean * TwoPi * specs.Motor.CyclesPerMinuteHigh / 60d);
        _gearRatio = specs.Motor.NoLoadRotorRpmHigh / (_omegaHigh * 60f / TwoPi);
        Reset();
    }

    public int BladeCount => _blades.Length;
    public WiperSpecs Specs => _specs;
    /// <summary>State of one blade after the last step.</summary>
    public ref readonly WiperBladeState Blade(int index) => ref _blades[index];
    public WiperDynamics Dynamics(int index) => _dynamics[index];
    public WiperMotorState MotorState => _state;
    /// <summary>Crank angle in [0, 2π); 0 is the parking position.</summary>
    public float CrankAngleRad => _crankAngle;
    public float CrankSpeedRadPerSec => _omega;
    /// <summary>Rotor speed (rpm): the crank speed times the gear ratio.</summary>
    public float RotorRpm => _omega * _gearRatio * 60f / TwoPi;
    /// <summary>Motor current (A), proportional to the load torque.</summary>
    public float CurrentAmps { get; private set; }
    /// <summary>Total resisting torque at the crank (N·m).</summary>
    public float LoadTorqueNm => _loadTorque;
    /// <summary>Stall torque of the motor at the crank (N·m).</summary>
    public float StallTorqueNm => _stallTorque;
    /// <summary>No-load crank speed at the given speed (rad/s).</summary>
    public float NoLoadCrankSpeed(bool high) => high ? _omegaHigh : _omegaLow;
    /// <summary>Events of the last step.</summary>
    public WiperEvents Events => _events;
    public bool IsParked => _state == WiperMotorState.Stopped && _crankAngle == 0f;

    public void Reset()
    {
        _crankAngle = _omega = _pause = _brakeDecel = _drivenBlend = _loadTorque = 0f;
        _state = WiperMotorState.Stopped;
        _events = WiperEvents.None;
        CurrentAmps = 0f;
        for (int i = 0; i < _blades.Length; i++)
        {
            _dynamics[i].Reset();
            _blades[i] = default;
            _blades[i].DriveAngleRad = DriveAngle(_specs.Blades[i], 0f);
            _blades[i].NormalForceNewtons = _specs.Blades[i].PreloadNewtons;
            _previousHalfTurn[i] = MathF.Floor((_specs.Blades[i].PhaseRad) / MathF.PI);
        }
    }

    /// <summary>The viewer's state, from the last step.</summary>
    public WiperPresentation Presentation()
    {
        Vector4 angle = default, yaw = default, lift = default;
        for (int i = 0; i < _blades.Length; i++)
        {
            angle[i] = _blades[i].DriveAngleRad;
            yaw[i] = _blades[i].YawRad;
            lift[i] = _blades[i].LiftRad;
        }
        return new WiperPresentation(_blades.Length, angle, yaw, lift, _state);
    }

    /// <param name="deltaSeconds">Step (s).</param>
    /// <param name="mode">Stalk position.</param>
    /// <param name="sweepRequested">One-shot pulse: a single cycle from rest, whatever the mode.</param>
    /// <param name="airVelocityBodyMps">Air velocity relative to the vehicle, body frame.</param>
    /// <param name="specificForceBodyMps2">Body acceleration minus gravity (accelerometer reading), body frame.</param>
    /// <param name="wetnessUnderBlade">Wetness of the glass under each blade (0 dry to 1 wet); empty or missing blades = dry, the dry-glass behavior to the bit.</param>
    public void Step(float deltaSeconds, WiperMode mode, bool sweepRequested, Vector3 airVelocityBodyMps, Vector3 specificForceBodyMps2,
        ReadOnlySpan<float> wetnessUnderBlade = default)
    {
        if (!(deltaSeconds > 0f) || !float.IsFinite(deltaSeconds)) return;
        _events = WiperEvents.None;
        WiperMotorSpecs motor = _specs.Motor;
        WiperFrictionSpecs friction = _specs.Friction;

        // Passive dynamics and contact pressure of every blade.
        for (int i = 0; i < _blades.Length; i++)
        {
            WiperBladeSpecs blade = _specs.Blades[i];
            float wet = i < wetnessUnderBlade.Length ? wetnessUnderBlade[i] : 0f;
            _blades[i].Wetness01 = float.IsFinite(wet) ? Math.Clamp(wet, 0f, 1f) : 0f;
            Vector3 air = Vector3.Transform(airVelocityBodyMps, blade.GlassFromBody);
            Vector3 force = Vector3.Transform(specificForceBodyMps2, blade.GlassFromBody);
            _dynamics[i].Step(deltaSeconds, air, force);
            _blades[i].LiftRad = _dynamics[i].LiftRad;
            _blades[i].NormalForceNewtons = blade.PreloadNewtons * _dynamics[i].ContactLoadFraction;
        }

        bool continuous = mode is WiperMode.Low or WiperMode.High;
        bool high = mode == WiperMode.High;
        float noLoad = high ? _omegaHigh : _omegaLow;

        if (_state == WiperMotorState.Stopped)
        {
            if (mode != WiperMode.Intermittent) _pause = 0f;
            bool start = sweepRequested || continuous;
            if (!start && mode == WiperMode.Intermittent)
            {
                if (_pause > 0f) _pause -= deltaSeconds;
                start = _pause <= 0f;
            }
            if (start)
            {
                _state = WiperMotorState.Running;
                _events |= WiperEvents.Start;
            }
        }
        else if (continuous && _state == WiperMotorState.Braking)
            _state = WiperMotorState.Running;

        _loadTorque = 0f;
        if (_state != WiperMotorState.Stopped)
        {
            _loadTorque = ComputeLoad(friction, _omega);
            if (_state == WiperMotorState.Running)
            {
                float target = noLoad * MathF.Max(MinSpeedFraction, 1f - _loadTorque / _stallTorque);
                float rise = _omegaHigh / MathF.Max(motor.SpinUpSeconds, 1e-3f) * deltaSeconds;
                float fall = _omegaHigh / MathF.Max(motor.BrakeSeconds, 1e-3f) * deltaSeconds;
                _omega = Math.Clamp(target, _omega - fall, _omega + rise);
                if (!continuous)
                {
                    float remaining = TwoPi - _crankAngle;
                    float brake = _omegaHigh / MathF.Max(motor.BrakeSeconds, 1e-3f);
                    if (remaining <= _omega * _omega / (2f * brake))
                    {
                        _state = WiperMotorState.Braking;
                        _brakeDecel = remaining > 1e-5f ? _omega * _omega / (2f * remaining) : brake;
                    }
                }
            }
            else
                _omega = MathF.Max(0f, _omega - _brakeDecel * deltaSeconds);

            _crankAngle += _omega * deltaSeconds;
            if (_crankAngle >= TwoPi)
            {
                if (continuous && _state == WiperMotorState.Running) _crankAngle -= TwoPi * MathF.Floor(_crankAngle / TwoPi);
                else Park(mode);
            }
            else if (_state == WiperMotorState.Braking && _omega <= 1e-3f)
                Park(mode);
        }
        else _omega = 0f;

        // Blades: driven angle, speeds, friction.
        float load = 0f;
        bool moving = _state != WiperMotorState.Stopped && _omega > 0f;
        for (int i = 0; i < _blades.Length; i++)
        {
            WiperBladeSpecs blade = _specs.Blades[i];
            float slope = DriveSlope(blade, _crankAngle);
            float slip = MathF.Abs(slope) * _omega * blade.RadiusMeters;
            ref WiperBladeState state = ref _blades[i];
            state.DriveAngleRad = DriveAngle(blade, _crankAngle);
            state.SlipSpeedMps = slip;
            float normal = state.NormalForceNewtons;
            float mu = Mu(friction, slip, state.Wetness01);
            state.CrankTorqueNm = moving ? mu * normal * blade.RadiusMeters * MathF.Abs(slope) : 0f;
            load += state.CrankTorqueNm;
            state.StickSlip01 = moving && normal > 0f ? Math.Clamp(1f - slip / friction.StickSlipSpeedMps, 0f, 1f) * (1f - state.Wetness01) : 0f;
            float half = MathF.Floor((_crankAngle + blade.PhaseRad) / MathF.PI);
            if (moving && half != _previousHalfTurn[i]) _events |= WiperEvents.Reversal;
            _previousHalfTurn[i] = half;
        }
        _loadTorque = load;
        CurrentAmps = _state == WiperMotorState.Running
            ? motor.NoLoadCurrentAmps + (motor.StallCurrentAmps - motor.NoLoadCurrentAmps) * MathF.Min(1f, load / _stallTorque)
            : 0f;

        // The passive yaw fades out while the motor drives the blades, and returns when it stops.
        float blendTarget = _state == WiperMotorState.Stopped ? 0f : 1f;
        _drivenBlend += (blendTarget - _drivenBlend) * (1f - MathF.Exp(-deltaSeconds / .1f));
        float yawScale = 1f - (1f - _specs.DrivenYawFactor) * _drivenBlend;
        for (int i = 0; i < _blades.Length; i++)
            _blades[i].YawRad = _dynamics[i].YawRad * yawScale;
    }

    private void Park(WiperMode mode)
    {
        _crankAngle = 0f;
        _omega = 0f;
        _brakeDecel = 0f;
        _state = WiperMotorState.Stopped;
        _events |= WiperEvents.Park;
        _pause = mode == WiperMode.Intermittent ? _specs.Motor.IntermittentPauseSeconds : 0f;
    }

    // Friction torque at the crank at the present crank speed, with the contact forces of the last passive step.
    private float ComputeLoad(WiperFrictionSpecs friction, float omega)
    {
        float sum = 0f;
        for (int i = 0; i < _blades.Length; i++)
        {
            WiperBladeSpecs blade = _specs.Blades[i];
            float slope = MathF.Abs(DriveSlope(blade, _crankAngle));
            sum += Mu(friction, slope * omega * blade.RadiusMeters, _blades[i].Wetness01) * _blades[i].NormalForceNewtons * blade.RadiusMeters * slope;
        }
        return sum;
    }

    // Dry glass (wetness 0) takes the original expression untouched; wet glass interpolates toward the wet coefficients.
    private static float Mu(WiperFrictionSpecs friction, float slipSpeed, float wetness)
    {
        float decay = MathF.Exp(-slipSpeed / friction.StickSlipSpeedMps);
        float dry = friction.DynamicCoefficient + (friction.StaticCoefficient - friction.DynamicCoefficient) * decay;
        if (wetness <= 0f) return dry;
        float wet = friction.WetDynamicFriction + (friction.WetStaticFriction - friction.WetDynamicFriction) * decay;
        return dry + (wet - dry) * wetness;
    }

    /// <summary>Blade angle driven by a crank at <paramref name="crankAngleRad"/> (rad).</summary>
    public static float DriveAngle(WiperBladeSpecs blade, float crankAngleRad) =>
        blade.SweepAngleRad * .5f * (1f - MathF.Cos(crankAngleRad + blade.PhaseRad));

    /// <summary>dθ/dφ: the blade angle per radian of the crank.</summary>
    public static float DriveSlope(WiperBladeSpecs blade, float crankAngleRad) =>
        blade.SweepAngleRad * .5f * MathF.Sin(crankAngleRad + blade.PhaseRad);
}
