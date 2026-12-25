using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Race;

/// <summary>A state of a car simulated elsewhere at the end of <paramref name="Step"/>, as a hybrid recording sees it.</summary>
internal readonly record struct RemoteCarSample(long Step, OpponentState State, Vector3 AngularVelocity);

/// <summary>
/// Ghost of a car simulated elsewhere, seen by a session as a body of its contact solver. It is fed with the state of the remote car at the end
/// of a step, then predicted to the current step of the session at constant velocity. The impulses it receives are accumulated, not applied to
/// the real car: <see cref="TakeImpulse"/> hands them to the owner of the car. ISO 8855 world coordinates, SI units; no allocation after the construction.
/// </summary>
public sealed class RemoteCarBody : IChassisCollisionBody
{
    private readonly CarDescription _description;
    private readonly float _stepSeconds;

    private Vector3 _sampledPosition, _sampledVelocity, _sampledAngularVelocity;
    private Quaternion _sampledOrientation = Quaternion.Identity;
    private long _sampleStep;

    private Vector3 _position, _velocity, _angularVelocity;
    private Quaternion _orientation = Quaternion.Identity;
    private Vector3 _impulse, _angularImpulse, _shift;
    private Vector3 _deltaVelocity, _deltaAngularVelocity;
    private long _predictedStep;

    // Impulses sent to the remote car and not yet acknowledged in a received state ("in flight"), oldest first, in a preallocated ring.
    public const int InFlightCapacity = 512;
    private readonly uint[] _flightSequence = new uint[InFlightCapacity];
    private readonly long[] _flightStep = new long[InFlightCapacity];
    // Step from which a received state holds the effect of the impulse (long.MaxValue: not known, only the sequence acknowledges it).
    private readonly long[] _flightAck = new long[InFlightCapacity];
    private readonly Vector3[] _flightVelocity = new Vector3[InFlightCapacity], _flightAngular = new Vector3[InFlightCapacity], _flightShift = new Vector3[InFlightCapacity];
    private int _flightHead, _flightCount;
    private uint _nextSequence = 1;

    // Prediction under network conditions (null: the constant-velocity extrapolation below, unchanged bit for bit).
    private readonly RemoteCarPredictor? _predictor;
    private readonly float _decayPerSecond = 1f / OffsetDecaySeconds;
    private Vector3 _offset;
    private Quaternion _offsetOrientation = Quaternion.Identity;
    private long _decayStep;
    private bool _hasDisplay;

    /// <summary>Time constant of the decay of the display offset (s).</summary>
    public const float OffsetDecaySeconds = .15f;
    /// <summary>Offset above which the display jumps to the prediction (m).</summary>
    public const float SnapMeters = 3f;
    private const float MaxCorrectedHorizonSeconds = 2f;

    public RemoteCarBody(in CarDescription description, SimulationRate rate, bool predict = false, RemoteCarModel model = RemoteCarPredictor.Model)
    {
        _description = description;
        _stepSeconds = rate.StepDeltaSeconds;
        if (predict) _predictor = new RemoteCarPredictor(rate, model);
    }

    /// <summary>True once a state was received: before it the body has no pose and does not take part in contacts (a human describes itself before its first state).</summary>
    public bool HasSample { get; private set; }

    /// <summary>True when the body extrapolates with a <see cref="RemoteCarPredictor"/> and smooths its display.</summary>
    public bool IsPredicted => _predictor is not null;

    /// <summary>True when the display pose (prediction + offset) exists: the body was predicted at least once since its last discontinuity.</summary>
    public bool HasDisplay => _hasDisplay;

    /// <summary>Jumps of the display to the prediction (offset above <see cref="SnapMeters"/>).</summary>
    public int Snaps { get; private set; }

    /// <summary>Current offset of the display from the prediction (m).</summary>
    public Vector3 DisplayOffsetMeters => _offset;

    /// <summary>Pose shown: predicted pose at the current step plus the decaying offset (center of mass).</summary>
    public Vector3 DisplayPositionMeters => _position + _offset;

    public Quaternion DisplayOrientation => _predictor is null ? _orientation : Quaternion.Normalize(_offsetOrientation * _orientation);

    /// <summary>Position of the reference point of the displayed pose.</summary>
    public Vector3 DisplayReferencePositionMeters => DisplayPositionMeters - Vector3.Transform(_description.CenterOfMassOffsetMeters, DisplayOrientation);

    /// <summary>Velocity of the reference point of the car as predicted.</summary>
    public Vector3 PredictedReferenceVelocityMps => _velocity - Vector3.Cross(_angularVelocity, Vector3.Transform(_description.CenterOfMassOffsetMeters, _orientation));

    public Vector3 PositionMeters => _position;
    public Quaternion Orientation => _orientation;
    public Vector3 LinearVelocityMps => _velocity;
    public Vector3 AngularVelocityRadPerSec => _angularVelocity;

    /// <summary>Impulses overwritten in the ring before being acknowledged. Must stay 0.</summary>
    public int InFlightOverflow { get; private set; }

    /// <summary>Norm of the linear impulse accumulated since the last prediction (N·s).</summary>
    public float PendingImpulseNorm => _impulse.Length();

    /// <summary>Number of impulses sent and not yet acknowledged.</summary>
    public int InFlightCount => _flightCount;

    /// <summary>Forgets the impulses in flight: the car they were sent to will never apply them (restored snapshot, messages dropped).</summary>
    public void ClearInFlight()
    {
        _flightHead = 0;
        _flightCount = 0;
    }

    /// <summary>
    /// Records the state received from the remote car at the end of step <paramref name="step"/>. <paramref name="appliedSequence"/> is the
    /// highest impulse number whose effect is already included in that state: the impulses up to it leave the ring.
    /// </summary>
    public void SetSample(long step, in VehicleState state, uint appliedSequence = 0, float steerRoadWheelRad = 0f)
    {
        ReleaseAcknowledged(appliedSequence, step);
        HasSample = true;
        _sampleStep = step;
        // The state is read at the reference position of the car; the body works at its center of mass.
        Vector3 offset = Vector3.Transform(_description.CenterOfMassOffsetMeters, state.Orientation);
        _sampledPosition = state.PositionMeters + offset;
        _sampledOrientation = state.Orientation;
        _sampledVelocity = state.LinearVelocityMps + Vector3.Cross(state.AngularVelocityRadPerSec, offset);
        _sampledAngularVelocity = state.AngularVelocityRadPerSec;
        if (_predictor is not null) FeedPredictor(step, steerRoadWheelRad);
    }

    // Oldest first: an impulse leaves the ring once a sequence or a step acknowledges it.
    private void ReleaseAcknowledged(uint appliedSequence, long sampleStep)
    {
        while (_flightCount > 0 && (_flightSequence[_flightHead] <= appliedSequence || _flightAck[_flightHead] <= sampleStep))
        {
            _flightHead = (_flightHead + 1) % InFlightCapacity;
            _flightCount--;
        }
    }

    /// <summary>
    /// The target applied the impulses up to number <paramref name="sequence"/> from step <paramref name="step"/> on (a human, contrat-contacts.md, section 3):
    /// they leave the ring at the first state sampled at <paramref name="step"/> or later, at once if one already was.
    /// </summary>
    public void Acknowledge(uint sequence, long step)
    {
        for (int i = 0; i < _flightCount; i++)
        {
            int k = (_flightHead + i) % InFlightCapacity;
            if (_flightSequence[k] <= sequence) _flightAck[k] = Math.Min(_flightAck[k], step);
        }
        ReleaseAcknowledged(0, _sampleStep);
    }

    private void FeedPredictor(long step, float steer)
    {
        RemoteCarPredictor predictor = _predictor!;
        // Time went back (new attempt, restored snapshot): nothing to be continuous with.
        if (predictor.HasSample && step < predictor.SampleStep)
        {
            predictor.Reset();
            ResetDisplay();
        }
        bool continuous = _hasDisplay && predictor.HasSample && (_predictedStep - predictor.SampleStep) * _stepSeconds <= MaxCorrectedHorizonSeconds;
        Vector3 displayedBefore = default;
        Quaternion displayedOrientationBefore = Quaternion.Identity;
        if (continuous)
        {
            predictor.Predict(_predictedStep, out Vector3 p, out Quaternion q, out _, out _);
            displayedBefore = p + _offset;
            displayedOrientationBefore = _offsetOrientation * q;
        }
        predictor.AddSample(step, _sampledPosition, _sampledOrientation, _sampledVelocity, _sampledAngularVelocity, steer);
        if (!continuous) { if (_hasDisplay) ResetDisplay(); return; }
        // The displayed pose stays where it was: the offset absorbs the jump between the old and the new prediction at the current step.
        predictor.Predict(_predictedStep, out Vector3 after, out Quaternion qAfter, out _, out _);
        _offset = displayedBefore - after;
        _offsetOrientation = Quaternion.Normalize(displayedOrientationBefore * Quaternion.Conjugate(qAfter));
        if (_offset.LengthSquared() > SnapMeters * SnapMeters)
        {
            Snaps++;
            ResetDisplayOffset();
        }
    }

    private void ResetDisplayOffset()
    {
        _offset = Vector3.Zero;
        _offsetOrientation = Quaternion.Identity;
    }

    private void ResetDisplay()
    {
        ResetDisplayOffset();
        _hasDisplay = false;
    }

    /// <summary>Predicts the body to the end of step <paramref name="step"/> from the last sample and the impulses in flight, and clears the accumulated impulses.</summary>
    public void PredictTo(long step)
    {
        if (_predictor is not null) { PredictWithModel(step); return; }
        float elapsed = (step - _sampleStep) * _stepSeconds;
        Vector3 velocity = _sampledVelocity, angular = _sampledAngularVelocity, position = _sampledPosition + _sampledVelocity * elapsed;
        for (int i = 0; i < _flightCount; i++)
        {
            int k = (_flightHead + i) % InFlightCapacity;
            velocity += _flightVelocity[k];
            angular += _flightAngular[k];
            position += _flightShift[k] + _flightVelocity[k] * ((step - _flightStep[k]) * _stepSeconds);
        }
        _position = position;
        float rate = angular.Length();
        _orientation = rate < 1e-6f
            ? _sampledOrientation
            : Quaternion.Normalize(Quaternion.Concatenate(_sampledOrientation,
                Quaternion.CreateFromAxisAngle(angular / rate, rate * elapsed)));
        _velocity = velocity;
        _angularVelocity = angular;
        _predictedStep = step;
        _impulse = _angularImpulse = _shift = _deltaVelocity = _deltaAngularVelocity = Vector3.Zero;
    }

    // A body that was hit does not keep the extra yaw rate or the extra lateral velocity of the impulse: the tires bring both back (time constants of a road car).
    private const float YawTau = .1f, LatTau = .45f;
    private void PredictWithModel(long step)
    {
        if (_hasDisplay)
        {
            float factor = MathF.Exp(-(step - _decayStep) * _stepSeconds * _decayPerSecond);
            _offset *= factor;
            _offsetOrientation = _offsetOrientation.W >= 1f ? Quaternion.Identity : Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, _offsetOrientation, factor));
        }
        _decayStep = step;
        _hasDisplay = true;
        _predictor!.Predict(step, out Vector3 position, out Quaternion orientation, out Vector3 velocity, out Vector3 angular);
        Vector3 forward = Vector3.Transform(Vector3.UnitX, orientation);
        forward = new Vector3(forward.X, forward.Y, 0f);
        forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitX;
        for (int i = 0; i < _flightCount; i++)
        {
            int k = (_flightHead + i) % InFlightCapacity;
            float elapsed = (step - _flightStep[k]) * _stepSeconds, turn = _flightAngular[k].Length();
            float decay = MathF.Exp(-elapsed / YawTau), angle = turn * YawTau * (1f - decay);
            Vector3 dv = _flightVelocity[k], along = forward * Vector3.Dot(dv, forward), across = dv - along;
            float lateralDecay = MathF.Exp(-elapsed / LatTau);
            velocity += along + across * lateralDecay;
            angular += _flightAngular[k] * decay;
            position += _flightShift[k] + along * elapsed + across * (LatTau * (1f - lateralDecay));
            // The turn an impulse gives has lasted since the impulse, not since the sample: a state many steps old (the latency of a link) must not turn the body at once.
            if (turn > 1e-6f)
                orientation = Quaternion.Normalize(Quaternion.Concatenate(orientation, Quaternion.CreateFromAxisAngle(_flightAngular[k] / turn, angle)));
        }
        _position = position;
        _orientation = orientation;
        _velocity = velocity;
        _angularVelocity = angular;
        _predictedStep = step;
        _impulse = _angularImpulse = _shift = _deltaVelocity = _deltaAngularVelocity = Vector3.Zero;
    }

    // ---- Replay mode: the recorded samples are the truth, the body interpolates between the two around the step (no prediction, no impulse).
    private Vector3 _replayP0, _replayV0, _replayW0, _replayP1, _replayV1, _replayW1;
    private Quaternion _replayQ0 = Quaternion.Identity, _replayQ1 = Quaternion.Identity;
    private long _replayStep0, _replayStep1;
    private bool _replayHasSample;

    /// <summary>Starts again from no sample (restart of the replay).</summary>
    public void ResetReplay() => _replayHasSample = false;

    /// <summary>Takes the sample of <paramref name="step"/> as the newer one of the pair; the previous newer one becomes the older one.</summary>
    public void PushReplaySample(long step, in VehicleState state)
    {
        Vector3 offset = Vector3.Transform(_description.CenterOfMassOffsetMeters, state.Orientation);
        if (_replayHasSample)
        {
            _replayStep0 = _replayStep1; _replayP0 = _replayP1; _replayV0 = _replayV1; _replayW0 = _replayW1; _replayQ0 = _replayQ1;
        }
        _replayStep1 = step;
        _replayP1 = state.PositionMeters + offset;
        _replayV1 = state.LinearVelocityMps + Vector3.Cross(state.AngularVelocityRadPerSec, offset);
        _replayW1 = state.AngularVelocityRadPerSec;
        _replayQ1 = state.Orientation;
        if (!_replayHasSample)
        {
            _replayStep0 = step; _replayP0 = _replayP1; _replayV0 = _replayV1; _replayW0 = _replayW1; _replayQ0 = _replayQ1;
            _replayHasSample = true;
        }
    }

    /// <summary>
    /// Pose at the end of step <paramref name="step"/>: the position by cubic Hermite between the two samples (their positions and velocities),
    /// the orientation by spherical interpolation, the velocities linearly. Past the newer sample (end of the recording): extrapolated at its velocity for one interval.
    /// </summary>
    public void InterpolateTo(long step)
    {
        if (!_replayHasSample) return;
        long span = _replayStep1 - _replayStep0;
        if (span > 0 && step > _replayStep1)
        {
            // Past the last sample of the recording: the car goes on at its last velocity for one more interval, then stops.
            float ahead = Math.Min(step - _replayStep1, span) * _stepSeconds;
            _position = _replayP1 + _replayV1 * ahead;
            float turn = _replayW1.Length();
            _orientation = turn < 1e-6f ? _replayQ1 : Quaternion.Normalize(Quaternion.Concatenate(_replayQ1, Quaternion.CreateFromAxisAngle(_replayW1 / turn, turn * ahead)));
            _velocity = _replayV1;
            _angularVelocity = _replayW1;
            _predictedStep = step;
            return;
        }
        float t = span <= 0 ? 1f : Math.Clamp((step - _replayStep0) / (float)span, 0f, 1f);
        _position = Hermite(_replayP0, _replayV0, _replayP1, _replayV1, t, span * _stepSeconds);
        _orientation = Quaternion.Slerp(_replayQ0, _replayQ1, t);
        _velocity = Vector3.Lerp(_replayV0, _replayV1, t);
        _angularVelocity = Vector3.Lerp(_replayW0, _replayW1, t);
        _predictedStep = step;
    }

    // Cubic Hermite between two positions and their velocities, `seconds` apart.
    private static Vector3 Hermite(Vector3 p0, Vector3 v0, Vector3 p1, Vector3 v1, float t, float seconds)
    {
        float t2 = t * t, t3 = t2 * t;
        float h00 = 2f * t3 - 3f * t2 + 1f, h10 = t3 - 2f * t2 + t, h01 = -2f * t3 + 3f * t2, h11 = t3 - t2;
        return h00 * p0 + h10 * seconds * v0 + h01 * p1 + h11 * seconds * v1;
    }

    // How far the replay may stand from a state of the race that the recording leaves out. The quantization of the two samples around it comes on
    // top (position 1/1 024 m, velocity 1/20 m/s): the pose shown stays well under the 1 cm of the replay.
    private const float ReplayPositionToleranceMeters = .004f, ReplayVelocityToleranceMps = .1f, ReplayAngleToleranceRad = .0025f,
        ReplaySuspensionToleranceMeters = .008f;
    // Wheels are only drawn: these two cap how far a spinning or steered wheel may be shown from the race.
    private const float ReplaySteerToleranceRad = .2f, ReplayWheelSpeedToleranceRadPerS = 30f;

    /// <summary>
    /// True when a replay that only holds <paramref name="from"/> and <paramref name="to"/> gives back every state of <paramref name="between"/> (steps between
    /// the two, oldest first), interpolating as <see cref="InterpolateTo"/> does: pose of the reference point, orientation, velocity and wheels within the tolerances.
    /// </summary>
    internal bool ReplayGives(in RemoteCarSample from, in RemoteCarSample to, ReadOnlySpan<RemoteCarSample> between)
    {
        if (between.IsEmpty) return true;
        Vector3 center = _description.CenterOfMassOffsetMeters;
        Vector3 offset0 = Vector3.Transform(center, from.State.Orientation), offset1 = Vector3.Transform(center, to.State.Orientation);
        Vector3 p0 = from.State.PositionMeters + offset0, v0 = from.State.LinearVelocityMps + Vector3.Cross(from.AngularVelocity, offset0);
        Vector3 p1 = to.State.PositionMeters + offset1, v1 = to.State.LinearVelocityMps + Vector3.Cross(to.AngularVelocity, offset1);
        long span = to.Step - from.Step;
        float seconds = span * _stepSeconds;
        // The chord of two unit quaternions an angle apart is half that angle.
        const float chord = .25f * ReplayAngleToleranceRad * ReplayAngleToleranceRad;
        // Newest first: a state that does not fit is most often just before the newest one.
        for (int i = between.Length - 1; i >= 0; i--)
        {
            ref readonly RemoteCarSample truth = ref between[i];
            float t = (truth.Step - from.Step) / (float)span;
            Vector3 velocity = Vector3.Lerp(from.State.LinearVelocityMps, to.State.LinearVelocityMps, t);
            if (Vector3.DistanceSquared(velocity, truth.State.LinearVelocityMps) > ReplayVelocityToleranceMps * ReplayVelocityToleranceMps) return false;
            if (Vector4.DistanceSquared(Vector4.Lerp(from.State.SuspensionMeters, to.State.SuspensionMeters, t), truth.State.SuspensionMeters) >
                ReplaySuspensionToleranceMeters * ReplaySuspensionToleranceMeters) return false;
            if (Vector4.DistanceSquared(Vector4.Lerp(from.State.WheelSteerRad, to.State.WheelSteerRad, t), truth.State.WheelSteerRad) >
                ReplaySteerToleranceRad * ReplaySteerToleranceRad) return false;
            if (Vector4.DistanceSquared(Vector4.Lerp(from.State.WheelSpeedsRadPerSec, to.State.WheelSpeedsRadPerSec, t), truth.State.WheelSpeedsRadPerSec) >
                ReplayWheelSpeedToleranceRadPerS * ReplayWheelSpeedToleranceRadPerS) return false;
            Quaternion orientation = Quaternion.Slerp(from.State.Orientation, to.State.Orientation, t), expected = truth.State.Orientation;
            if (Quaternion.Dot(orientation, expected) < 0f) expected = Quaternion.Negate(expected);
            if (Quaternion.Subtract(orientation, expected).LengthSquared() > chord) return false;
            Vector3 position = Hermite(p0, v0, p1, v1, t, seconds) - Vector3.Transform(center, orientation);
            if (Vector3.DistanceSquared(position, truth.State.PositionMeters) > ReplayPositionToleranceMeters * ReplayPositionToleranceMeters) return false;
        }
        return true;
    }

    /// <summary>The position of the reference point of the car (the pose body works at the center of mass).</summary>
    public Vector3 ReferencePositionMeters => _position - Vector3.Transform(_description.CenterOfMassOffsetMeters, _orientation);

    public int CollisionSphereCount => _description.SphereCount;

    public void GetBoundingSphere(out Vector3 centerMeters, out float radiusMeters)
    {
        centerMeters = _position;
        radiusMeters = _description.BoundingRadiusMeters;
    }

    public void GetCollisionSphere(int index, out Vector3 centerMeters, out float radiusMeters, out float friction, out float restitution)
    {
        CarCollisionSphere sphere = _description.GetSphere(index);
        centerMeters = _position + Vector3.Transform(sphere.CenterMeters, _orientation);
        radiusMeters = sphere.RadiusMeters;
        friction = sphere.Friction;
        restitution = sphere.Restitution;
    }

    public Vector3 ContactVelocityAt(Vector3 worldPointMeters) =>
        _velocity + Vector3.Cross(_angularVelocity, worldPointMeters - _position);

    public float InverseContactMass(Vector3 worldPointMeters, Vector3 direction)
    {
        Quaternion inverse = Quaternion.Inverse(_orientation);
        Vector3 localDirection = Vector3.Transform(direction, inverse);
        Vector3 localOffset = Vector3.Transform(worldPointMeters - _position, inverse);
        Vector3 arm = Vector3.Cross(localOffset, localDirection);
        var (linear, angular) = _description.Response.Solve(localDirection, arm);
        return Vector3.Dot(linear, localDirection) + Vector3.Dot(angular, arm);
    }

    public void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs)
    {
        Vector3 moment = Vector3.Cross(worldPointMeters - _position, impulseNs);
        _impulse += impulseNs;
        _angularImpulse += moment;
        Quaternion inverse = Quaternion.Inverse(_orientation);
        var (linear, angular) = _description.Response.Solve(Vector3.Transform(impulseNs, inverse), Vector3.Transform(moment, inverse));
        Vector3 deltaVelocity = Vector3.Transform(linear, _orientation), deltaAngular = Vector3.Transform(angular, _orientation);
        _velocity += deltaVelocity;
        _angularVelocity += deltaAngular;
        _deltaVelocity += deltaVelocity;
        _deltaAngularVelocity += deltaAngular;
    }

    public void ApplyContactPositionShift(Vector3 shiftMeters)
    {
        _shift += shiftMeters;
        _position += shiftMeters;
    }

    /// <summary>
    /// Hands over the impulses accumulated since the last prediction: linear (N·s), angular about the position of the body (N·m·s) and the
    /// shift (m). True when one of them is not zero; the accumulators are then cleared, the impulse gets the next number and enters the ring of
    /// impulses in flight until a received state acknowledges it (a state sampled at <paramref name="expiresAtSampleStep"/> or later acknowledges it too).
    /// </summary>
    public bool TakeImpulse(out Vector3 linearNs, out Vector3 angularNms, out Vector3 shiftMeters, out uint sequence, long expiresAtSampleStep = long.MaxValue)
    {
        linearNs = _impulse;
        angularNms = _angularImpulse;
        shiftMeters = _shift;
        sequence = 0;
        bool any = linearNs != Vector3.Zero || angularNms != Vector3.Zero || shiftMeters != Vector3.Zero;
        if (any)
        {
            sequence = _nextSequence++;
            if (_flightCount == InFlightCapacity)
            {
                _flightHead = (_flightHead + 1) % InFlightCapacity;
                _flightCount--;
                InFlightOverflow++;
            }
            int k = (_flightHead + _flightCount) % InFlightCapacity;
            _flightSequence[k] = sequence;
            _flightStep[k] = _predictedStep;
            _flightAck[k] = expiresAtSampleStep;
            _flightVelocity[k] = _deltaVelocity;
            _flightAngular[k] = _deltaAngularVelocity;
            _flightShift[k] = shiftMeters;
            _flightCount++;
        }
        _impulse = _angularImpulse = _shift = _deltaVelocity = _deltaAngularVelocity = Vector3.Zero;
        return any;
    }
}
