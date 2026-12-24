using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI;

public sealed partial class AiDriver
{
    /// <summary>Driver at the limit of the grip (<see cref="LimitControl"/>) in place of the historical controller; null (default): the historical driver, to the bit.
    /// The line position, the lap count and the way out of a spot the car is stuck in stay those of this class.</summary>
    public LimitControl? Limit { get; init; }

    /// <summary>Validated lap of the line at full grip, in seconds, from which the gap of a level is read (see <see cref="LimitLevel.ShareForRealGap"/>); 0: unknown.</summary>
    public float LimitReferenceSeconds { get; init; }

    private float _limitShare = 1f, _limitShareTarget = 1f;
    private int _limitCorner = -1;
    private bool _limitError;

    /// <summary>Share of the grip the driver takes (ρ) at the last command, with its level, its personality and the error of its corner: one without a style.</summary>
    public float DriverShare => Limit?.DriverShare ?? 1f;

    /// <summary>First lap of an attempt: the share starts at its target, and the error of the corner is drawn again.</summary>
    private void StartLimitShare()
    {
        _limitCorner = -1;
        _limitError = false;
        _limitShare = _limitShareTarget = 1f;
        _limitSnap = true;
    }

    private bool _limitSnap;

    /// <summary>A new lap: the gap of the lap (level, personality, noise) gives the share of the grip the profiles cost that much; it is reached at <see cref="LimitLevel.ShareRatePerSecond"/> at most.</summary>
    private void SetLimitShareTarget()
    {
        _limitShareTarget = Limit!.Course.ShareForRealGap(_style!.NextLapGap(IsWet), LimitReferenceSeconds);
        if (!_limitSnap) return;
        _limitShare = _limitShareTarget;
        _limitSnap = false;
    }

    /// <summary>Share of the style at this step: the lap's share, approached, then the error drawn when the car enters a corner (<see cref="LimitLevel.WithError"/>), held to the next one.</summary>
    private void UpdateLimitShare(float dt)
    {
        LimitControl limit = Limit!;
        _limitShare = LimitLevel.Approach(_limitShare, _limitShareTarget, dt);
        int corner = limit.Confidence.Corner(limit.Station);
        if (corner != _limitCorner)
        {
            _limitCorner = corner;
            _limitError = _style!.NextMistake();
        }
        limit.DriverShare = _limitError ? LimitLevel.WithError(_limitShare) : _limitShare;
    }

    private DriverInputs LimitCommand(float dt, in DriverKinematics body, in DriverObservation observation, float speed)
    {
        LimitControl limit = Limit!;
        if (_style is not null) UpdateLimitShare(dt);
        if (_limitWet is not null)
        {
            int node = (int)limit.Path.NodeAt[limit.Station];
            limit.TrackGrip = _limitWet.GripAt(node) * _airGrip;
            limit.WetCapMps = _limitWet.CapAt(node);
        }
        else if (_planActive) limit.TrackGrip = _airGrip;
        DriverInputs command = limit.GetCommand(dt, in body, in observation, MaxWheelRateRadPerSec);
        OffLineMeters = limit.LeftOfLineMeters;
        HeadingErrorRad = -limit.CourseErrorRad;
        YawErrorRadPerSec = limit.YawErrorRadPerSec;
        TargetSpeedMps = limit.TargetSpeedMps;
        _directionRefused = DirectionRefused(in observation);
        if (!UpdateRecovery(dt, observation.ForwardSpeedMps, speed, limit.TargetSpeedMps, HeadingErrorRad, observation.EngineRpm, out DriverInputs recovery))
            // Wheels still turning backwards after a back-out: the gearbox refuses the forward gear, lift and brake until it takes it.
            return _directionRefused ? command with { Throttle = 0f, Brake = 1f } : command;
        limit.Interrupt();
        return recovery;
    }
}
