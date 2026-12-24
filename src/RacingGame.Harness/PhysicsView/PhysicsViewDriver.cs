using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using static RacingGame.Harness.CalibrationBenchSetup;

namespace RacingGame.Harness.PhysicsView;

/// <summary>Route plate de l'outil, avec un vibreur facultatif sous les roues gauches. <see cref="KerbStart"/> infini : pas de vibreur.</summary>
public sealed class PhysicsViewTrack : ITrackQuery
{
    public const float KerbLength = 24f, KerbHeight = .025f, ToothHeight = .012f, ToothPitch = .8f, RampLength = .8f, KerbInnerEdge = .35f, KerbOuterEdge = 1.8f;

    public float KerbStart { get; set; } = float.PositiveInfinity;

    public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
    {
        float height = Height(point.X - KerbStart, point.Y);
        sample = new TrackSurfaceSample
        {
            HeightMeters = height, Normal = Vector3.UnitZ, GripScale = 1f, Surface = height > 0f ? SurfaceType.Curb : SurfaceType.TarmacDry,
            MaterialId = height > 0f ? SurfaceMaterialId.Curb : SurfaceMaterialId.Asphalt,
        };
        return true;
    }

    /// <summary>Hauteur (m) à <paramref name="along"/> mètres du début du vibreur : rampe, dents arrondies, rampe.</summary>
    public static float Height(float along, float lateral)
    {
        if (!(along > 0f) || along >= KerbLength || lateral < KerbInnerEdge || lateral > KerbOuterEdge) return 0f;
        float ramp = Math.Clamp(MathF.Min(along, KerbLength - along) / RampLength, 0f, 1f);
        return ramp * (KerbHeight + ToothHeight * .5f * (1f - MathF.Cos(MathF.Tau * along / ToothPitch)));
    }
}

/// <summary>Pilote des manœuvres : lit l'état du pas précédent et rend les commandes ; garde le rapport et ses corrections d'un pas à l'autre.</summary>
public sealed class PhysicsViewDriver(VehicleSpecs specs)
{
    private const float ShiftPauseSeconds = .35f;
    private readonly HandlingBench.SpeedHold _hold = new();
    private float _lastShift = -1f, _lateral, _trim, _heldWheel, _limitWheel = float.PositiveInfinity;

    public VehicleRenderSnapshot State { get; private set; }
    public PhysicsTelemetry Telemetry { get; private set; }
    public int Gear { get; set; } = 1;
    public HandlingBench.SpeedHold Hold => _hold;

    public float Speed => HandlingBench.Speed(State);

    public void Observe(VehicleSimulator car)
    {
        State = car.ReadSnapshot();
        Telemetry = car.ReadTelemetry();
        float measured = Speed * State.AngularVelocityRadPerSec.Z;
        _lateral += (measured - _lateral) * (Dt / .1f);
    }

    /// <summary>Volant (rad) qui garde la voiture sur l'axe de la route.</summary>
    public float Straight()
    {
        Vector3 heading = Vector3.Transform(Vector3.UnitX, State.Orientation);
        return (.8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -State.PositionMeters.Y) * specs.SteeringRatio;
    }

    /// <summary>Volant (rad) qui tient l'accélération latérale <paramref name="g"/> (positive à gauche) à la vitesse courante.</summary>
    public float Corner(float g, bool learn = true)
    {
        float target = g * Gravity, speed = MathF.Max(Speed, 8f);
        if (learn) _trim = Math.Clamp(_trim + .004f * (target - _lateral) * Dt, -.06f, .06f);
        return (specs.WheelbaseMeters * target / (speed * speed) + _trim) * specs.SteeringRatio;
    }

    /// <summary>Volant tourné à <paramref name="ratePerSecond"/> jusqu'à ce que les deux pneus avant glissent entièrement, puis encore <paramref name="beyond"/> rad, puis tenu.</summary>
    public float RampPastFrontLimit(float seconds, float ratePerSecond, float beyond)
    {
        if (_heldWheel >= _limitWheel + beyond) return _heldWheel;
        _heldWheel = seconds * ratePerSecond;
        if (_limitWheel == float.PositiveInfinity && MathF.Min(Telemetry.FrontLeft.TireSaturation, Telemetry.FrontRight.TireSaturation) > .95f) _limitWheel = _heldWheel;
        return _heldWheel;
    }

    public float HeldWheel => _heldWheel;

    /// <summary>Gaz réduits quand les roues arrière patinent, pour les voitures sans antipatinage.</summary>
    public float LimitWheelspin(float throttle)
    {
        if (specs.TractionControl is not null) return throttle;
        float slip = MathF.Max(Telemetry.RearLeft.LongitudinalSlipRatio, Telemetry.RearRight.LongitudinalSlipRatio);
        return throttle * Math.Clamp(1f - (slip - .14f) / .1f, .1f, 1f);
    }

    /// <summary>Gaz réduits quand un pneu arrière approche de sa limite : la voiture sort du virage sans partir en glissade.</summary>
    public float LimitRearSlide(float throttle)
    {
        float saturation = MathF.Max(Telemetry.RearLeft.TireSaturation, Telemetry.RearRight.TireSaturation);
        return LimitWheelspin(throttle) * Math.Clamp(1f - (saturation - .45f) / .5f, .15f, 1f);
    }

    /// <summary>Pédale relâchée quand une roue va se bloquer, pour les voitures sans ABS ; avec l'ABS, le pilote appuie plus fort et le laisse agir.</summary>
    public float LimitLocking(float pedal)
    {
        if (specs.Abs is not null) return MathF.Min(1f, 1.35f * pedal);
        float worst = MathF.Min(MathF.Min(Telemetry.FrontLeft.LongitudinalSlipRatio, Telemetry.FrontRight.LongitudinalSlipRatio),
            MathF.Min(Telemetry.RearLeft.LongitudinalSlipRatio, Telemetry.RearRight.LongitudinalSlipRatio));
        return pedal * (Speed > 3f ? Math.Clamp(1f - (-worst - .1f) / .1f, .35f, 1f) : 1f);
    }

    /// <summary>Monte un rapport près de la zone rouge.</summary>
    public void Upshift(float seconds)
    {
        if (seconds - _lastShift < ShiftPauseSeconds || Gear >= (specs.ForwardGearRatios?.Length ?? 1)) return;
        if (State.Gear != Gear || State.EngineRpm < .965f * specs.EngineRedlineRpm) return;
        Gear++;
        _lastShift = seconds;
    }

    /// <summary>Rétrograde quand le rapport inférieur laisse le moteur sous <c>78 %</c> de la zone rouge.</summary>
    public void Downshift(float seconds)
    {
        if (seconds - _lastShift < ShiftPauseSeconds || Gear <= 2 || State.Gear != Gear || specs.ForwardGearRatios is not { } ratios) return;
        float rpm = Speed / specs.WheelRadiusMeters * ratios[Gear - 2] * specs.FinalDriveRatio * 60f / MathF.Tau;
        if (rpm > .78f * specs.EngineRedlineRpm) return;
        Gear--;
        _lastShift = seconds;
    }
}
