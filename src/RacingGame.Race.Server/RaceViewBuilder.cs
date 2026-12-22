using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>Fills the <see cref="RaceView"/> of the AI world before its step, from the states the server knows (<c>contrat-vue.md</c>, § 4, plan 142).</summary>
public sealed class RaceViewBuilder(RaceView view, RoadAlignment road, int stepsPerBuild, float stepSeconds)
{
    public RaceView View { get; } = view;
    public RoadAlignment Road { get; } = road;
    public int StepsPerBuild { get; } = stepsPerBuild;
    public float StepSeconds { get; } = stepSeconds;
    public void SetExtent(int id, in CarDescription description) => throw new NotImplementedException();
    public bool Due(long step) => throw new NotImplementedException();
    public void Begin(long step) => throw new NotImplementedException();
    public void AddAi(int id, in VehicleState state) => throw new NotImplementedException();
    public void AddHuman(int id, in CarStateMessage message) => throw new NotImplementedException();
    public void End() => throw new NotImplementedException();
    public void Build(long step, CarWorld ai, ReadOnlySpan<CarStateMessage> humanStates, ReadOnlySpan<bool> humanActive) => throw new NotImplementedException();
    public static void Predict(Vector2 position, Vector2 velocity, float yawRateRadPerSec, float seconds, out Vector2 predictedPosition, out Vector2 predictedVelocity) => throw new NotImplementedException();
    public static float SigmaOf(float ageSeconds, float speedMps) => throw new NotImplementedException();
}
