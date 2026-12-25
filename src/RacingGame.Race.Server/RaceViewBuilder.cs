using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>Writes the race data (flags, distance, position, finish) and the phase of the view the builder is filling, before it is sealed (<c>contrat-course.md</c>, § 6, plan 144).</summary>
public interface IRaceViewRaceSource
{
    /// <summary>Fills the race data of <paramref name="view"/> for the server step <paramref name="step"/>; no allocation.</summary>
    void FillRaceView(RaceView view, long step);
}

/// <summary>Fills the <see cref="RaceView"/> of the AI world before its step, from the states the server knows (<c>contrat-vue.md</c>, § 4, plan 142).</summary>
public sealed class RaceViewBuilder(RaceView view, RoadAlignment road, int stepsPerBuild, float stepSeconds)
{
    /// <summary>Half-length and half-width of a car whose description is unknown, in metres.</summary>
    public const float DefaultHalfLengthMeters = 2.3f, DefaultHalfWidthMeters = 1.0f;

    /// <summary>Longest extrapolation of a human state, in seconds.</summary>
    public const float MaxPredictSeconds = 0.5f;

    private readonly float[] _halfLength = NewExtents(DefaultHalfLengthMeters), _halfWidth = NewExtents(DefaultHalfWidthMeters);
    private readonly int[] _roadHint = new int[RaceView.Capacity]; // mémo de la projection, sans effet sur le résultat
    private long _step;

    public RaceView View { get; } = view;
    public RoadAlignment Road { get; } = road;
    public int StepsPerBuild { get; } = Math.Max(1, stepsPerBuild);
    public float StepSeconds { get; } = stepSeconds;

    /// <summary>Source of the race data written at each build before the seal; null: the view carries cars only.</summary>
    public IRaceViewRaceSource? RaceSource { get; set; }

    private static float[] NewExtents(float value)
    {
        float[] extents = new float[RaceView.Capacity];
        Array.Fill(extents, value);
        return extents;
    }

    /// <summary>Half-length and half-width of a car: the largest |x| + radius and |y| + radius of its collision spheres; unchanged without sphere.</summary>
    public void SetExtent(int id, in CarDescription description)
    {
        if ((uint)id >= RaceView.Capacity || description.SphereCount == 0) return;
        float length = 0f, width = 0f;
        for (int i = 0; i < description.SphereCount; i++)
        {
            CarCollisionSphere sphere = description.GetSphere(i);
            length = MathF.Max(length, MathF.Abs(sphere.CenterMeters.X) + sphere.RadiusMeters);
            width = MathF.Max(width, MathF.Abs(sphere.CenterMeters.Y) + sphere.RadiusMeters);
        }
        _halfLength[id] = length;
        _halfWidth[id] = width;
    }

    public bool Due(long step) => step % StepsPerBuild == 0;

    public void Begin(long step)
    {
        _step = step;
        View.Clear();
    }

    /// <summary>An AI car: its state is the one of the step, age and uncertainty zero.</summary>
    public void AddAi(int id, in VehicleState state) =>
        Add(id, false, new Vector2(state.PositionMeters.X, state.PositionMeters.Y), new Vector2(state.LinearVelocityMps.X, state.LinearVelocityMps.Y), 0f, 0f);

    /// <summary>A human: its last state, as old as the step of its emission, moved on by at most 0.5 s along an arc.</summary>
    public void AddHuman(int id, in CarStateMessage message)
    {
        VehicleState state = message.State;
        Vector2 position = new(state.PositionMeters.X, state.PositionMeters.Y), velocity = new(state.LinearVelocityMps.X, state.LinearVelocityMps.Y);
        float age = Math.Max(0L, _step - message.Header.EmitStep) * StepSeconds;
        Predict(position, velocity, state.AngularVelocityRadPerSec.Z, MathF.Min(age, MaxPredictSeconds), out Vector2 predictedPosition, out Vector2 predictedVelocity);
        Add(id, true, predictedPosition, predictedVelocity, age, SigmaOf(age, velocity.Length()));
    }

    public void End()
    {
        View.Seal();
        View.BuiltAtStep = _step;
    }

    /// <summary>Builds the view of <paramref name="step"/> if it is due and a driver reads it: the AI cars (identifier index + 1), then the active humans.</summary>
    public void Build(long step, CarWorld ai, ReadOnlySpan<CarStateMessage> humanStates, ReadOnlySpan<bool> humanActive)
    {
        if (!Due(step) || !ai.WantsRaceView) return;
        Begin(step);
        for (int i = 0; i < ai.Count; i++) AddAi(i + 1, ai.Result(i).State);
        int humans = Math.Min(Math.Min(humanStates.Length, humanActive.Length), RaceView.Capacity);
        for (int id = 0; id < humans; id++)
            if (humanActive[id]) AddHuman(id, in humanStates[id]);
        RaceSource?.FillRaceView(View, step);
        End();
    }

    private void Add(int id, bool human, Vector2 position, Vector2 velocity, float age, float sigma)
    {
        RoadProjection projection = Road.Project(position, ref _roadHint[id]);
        Vector2 forward = Road.At(projection.Station).Forward;
        float station = projection.Station;
        float length = View.LengthMeters;
        if (View.IsLoop && length > 0f)
        {
            station -= length * MathF.Floor(station / length);
            if (station >= length) station = 0f;
        }
        View.Set(id, new RaceViewCar(true, human, station, projection.Offset,
            Vector2.Dot(velocity, forward), Vector2.Dot(velocity, new Vector2(-forward.Y, forward.X)),
            _halfLength[id], _halfWidth[id], age, sigma));
    }

    /// <summary>Moves a pose on by <paramref name="seconds"/> along an arc at constant speed and yaw rate (a straight line when the turn is below 1e-4 rad).</summary>
    public static void Predict(Vector2 position, Vector2 velocity, float yawRateRadPerSec, float seconds, out Vector2 predictedPosition, out Vector2 predictedVelocity)
    {
        double turn = (double)yawRateRadPerSec * seconds;
        double speed = Math.Sqrt((double)velocity.X * velocity.X + (double)velocity.Y * velocity.Y);
        if (Math.Abs(turn) < 1e-4 || speed == 0)
        {
            predictedPosition = position + velocity * seconds;
            predictedVelocity = velocity;
            return;
        }
        double heading = Math.Atan2(velocity.Y, velocity.X), end = heading + turn, radius = speed / yawRateRadPerSec;
        predictedPosition = new Vector2((float)(position.X + radius * (Math.Sin(end) - Math.Sin(heading))), (float)(position.Y + radius * (Math.Cos(heading) - Math.Cos(end))));
        predictedVelocity = new Vector2((float)(speed * Math.Cos(end)), (float)(speed * Math.Sin(end)));
    }

    /// <summary>Uncertainty on a position in metres: 0.1 + 4 min(age, 0.5)² + speed × max(age - 0.5, 0), at most 5.</summary>
    public static float SigmaOf(float ageSeconds, float speedMps)
    {
        float used = MathF.Min(ageSeconds, MaxPredictSeconds);
        return MathF.Min(5f, 0.1f + 4f * used * used + speedMps * MathF.Max(ageSeconds - MaxPredictSeconds, 0f));
    }
}
