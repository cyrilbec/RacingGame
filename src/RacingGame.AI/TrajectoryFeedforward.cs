namespace RacingGame.AI;

/// <summary>
/// Feed-forward of the trajectory mode of <see cref="AiDriver"/> (<c>contrat-pilote-ff.md</c>): the steering-wheel angle and the
/// longitudinal command stored in an <see cref="OptimalTrajectory"/>, read at the position of the car plus a short preview.
/// The steering is the kinematic part (<c>SR·L·κ</c>) plus the dynamic part of the file scaled by the square of the speed ratio,
/// since the lateral acceleration it carries follows <c>v²</c>. Nothing here allocates once built.
/// </summary>
internal sealed class TrajectoryFeedforward
{
    /// <summary>Look-ahead of the feed-forward, in seconds of travel.</summary>
    public const float PreviewSeconds = .1f;
    private const float MaxSpeedRatio = 1.5f;

    private readonly DrivableCorridor _corridor;
    private readonly float[] _steer, _curvature, _reference, _longitudinal;
    private readonly float _kinematicGain;

    public TrajectoryFeedforward(DrivableCorridor corridor, OptimalTrajectory trajectory, float wheelbaseMeters, float steeringRatio)
    {
        int count = corridor.Count;
        if (trajectory.LineOffsetsMeters.Count != count || trajectory.TargetSpeedMps.Count != count || trajectory.SteerFeedforwardRad.Count != count ||
            trajectory.LongitudinalFeedforward.Count != count || trajectory.ReferenceCurvature.Count != count)
            throw new ArgumentException($"The trajectory needs one value per corridor node ({count}).", nameof(trajectory));
        _corridor = corridor;
        _steer = [.. trajectory.SteerFeedforwardRad];
        _curvature = [.. trajectory.ReferenceCurvature];
        _reference = [.. trajectory.TargetSpeedMps];
        _longitudinal = [.. trajectory.LongitudinalFeedforward];
        _kinematicGain = wheelbaseMeters * steeringRatio;
    }

    /// <summary>Steering-wheel angle to add to the feedback, in radians (positive to the left), for a car at <paramref name="position"/> (fractional node) at <paramref name="speedMps"/>.</summary>
    public float Steer(float position, float speedMps)
    {
        float ahead = position + speedMps * PreviewSeconds / _corridor.SpacingMeters;
        float kinematic = _kinematicGain * Read(_curvature, ahead);
        float ratio = MathF.Min(MaxSpeedRatio, speedMps / MathF.Max(1f, Read(_reference, ahead)));
        return kinematic + (Read(_steer, ahead) - kinematic) * ratio * ratio;
    }

    /// <summary>Longitudinal command, -1 (brake) to +1 (throttle), scaled by the square of the speed factor.</summary>
    public float Longitudinal(float position, float speedMps, float speedFactor) =>
        Read(_longitudinal, position + speedMps * PreviewSeconds / _corridor.SpacingMeters) * speedFactor * speedFactor;

    private float Read(float[] values, float position)
    {
        int node = (int)MathF.Floor(position);
        return float.Lerp(values[_corridor.Index(node)], values[_corridor.Index(node + 1)], position - node);
    }
}
