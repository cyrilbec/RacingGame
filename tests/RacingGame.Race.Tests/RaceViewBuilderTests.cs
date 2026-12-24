using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Constructeur de la vue de course : Predict, SigmaOf, AddAi, AddHuman, étendue (contrat-vue.md, § 5 ; plan 142, scénario U2).</summary>
public sealed class RaceViewBuilderTests
{
    private const float StepSeconds = 0.001f;

    private static readonly RoadAlignment Road = SyntheticStage.Build([SyntheticStage.Segment.Straight(4000f)], loop: false, SurfaceMaterialId.Asphalt, halfWidth: 800f).Course.Road;

    private static RaceViewBuilder NewBuilder(out RaceView view)
    {
        view = new RaceView(Road.Length, Road.IsLoop);
        return new RaceViewBuilder(view, Road, 10, StepSeconds);
    }

    private static VehicleState StateAt(float station, float lateral, float along, float left)
    {
        RoadFrame frame = Road.At(station);
        Vector3 position = frame.AtOffset(lateral);
        Vector2 left2 = new(-frame.Forward.Y, frame.Forward.X);
        Vector2 velocity = frame.Forward * along + left2 * left;
        return new VehicleState(position, Quaternion.Identity, new Vector3(velocity, 0f), Vector3.Zero, 0f, 0);
    }

    private static CarStateMessage HumanMessage(int id, long emitStep, VehicleState state) =>
        new(new MessageHeader(new ParticipantId((byte)id), ParticipantId.Broadcast, emitStep, 0, 0), new ParticipantId((byte)id), state, default, default, 0);

    [Fact(DisplayName = "vue de course : le décalage est positif à gauche de la route")]
    public void LateralOffset_IsPositiveToTheLeft()
    {
        Vector3 point = Road.At(500f).AtOffset(2f);
        RoadProjection projection = Road.Project(new Vector2(point.X, point.Y));
        Assert.Equal(2f, projection.Offset, 0.01f);
        Assert.Equal(500f, projection.Station, 0.05f);
    }

    [Fact(DisplayName = "vue de course : Predict en ligne droite et sur un arc")]
    public void Predict_ReferenceValues()
    {
        RaceViewBuilder.Predict(new Vector2(0, 0), new Vector2(50, 0), 0f, 0.1f, out Vector2 p, out Vector2 v);
        Assert.Equal(5f, p.X, 1e-3f); Assert.Equal(0f, p.Y, 1e-3f);
        Assert.Equal(50f, v.X, 1e-3f); Assert.Equal(0f, v.Y, 1e-3f);

        RaceViewBuilder.Predict(new Vector2(0, 0), new Vector2(50, 0), 0.2f, 0.1f, out p, out v);
        Assert.Equal(4.9997f, p.X, 1e-3f); Assert.Equal(0.05f, p.Y, 1e-3f);
        Assert.Equal(49.990f, v.X, 1e-3f); Assert.Equal(0.9999f, v.Y, 1e-3f);

        RaceViewBuilder.Predict(new Vector2(10, 5), new Vector2(0, -20), 0f, 0.5f, out p, out v);
        Assert.Equal(10f, p.X, 1e-3f); Assert.Equal(-5f, p.Y, 1e-3f);
        Assert.Equal(0f, v.X, 1e-3f); Assert.Equal(-20f, v.Y, 1e-3f);
    }

    [Fact(DisplayName = "vue de course : SigmaOf, plafonné à 5 m")]
    public void SigmaOf_ReferenceValues()
    {
        Assert.Equal(0.1f, RaceViewBuilder.SigmaOf(0f, 50f), 1e-3f);
        Assert.Equal(0.14f, RaceViewBuilder.SigmaOf(0.1f, 50f), 1e-3f);
        Assert.Equal(1.1f, RaceViewBuilder.SigmaOf(0.5f, 50f), 1e-3f);
        Assert.Equal(5f, RaceViewBuilder.SigmaOf(2f, 50f), 1e-3f);
    }

    [Fact(DisplayName = "vue de course : une IA est posée à sa station, son décalage et ses vitesses")]
    public void AddAi_WritesTheFrameOfTheRoad()
    {
        RaceViewBuilder builder = NewBuilder(out RaceView view);
        builder.Begin(1000);
        VehicleState state = StateAt(500f, 2f, 40f, 1f);
        builder.AddAi(1, in state);
        builder.End();
        RaceViewCar car = view.Car(1);
        Assert.True(car.Present);
        Assert.False(car.IsHuman);
        Assert.Equal(500f, car.StationMeters, 0.05f);
        Assert.Equal(2f, car.LateralMeters, 0.01f);
        Assert.Equal(40f, car.SpeedAlongMps, 0.01f);
        Assert.Equal(1f, car.SpeedLateralMps, 0.01f);
        Assert.Equal(0f, car.AgeSeconds);
        Assert.Equal(0f, car.SigmaMeters);
        Assert.Equal(1000, view.BuiltAtStep);
        Assert.Equal(1, view.Count);
    }

    [Fact(DisplayName = "vue de course : un humain est extrapolé de son âge, au plus 0,5 s")]
    public void AddHuman_PredictsAndAges()
    {
        RaceViewBuilder builder = NewBuilder(out RaceView view);
        VehicleState state = StateAt(500f, -1.5f, 50f, 0f);
        builder.Begin(1000);
        builder.AddHuman(0, HumanMessage(0, 900, state));
        builder.End();
        RaceViewCar car = view.Car(0);
        Assert.True(car.IsHuman);
        Assert.Equal(0.1f, car.AgeSeconds, 1e-3f);
        Assert.Equal(505f, car.StationMeters, 0.05f);
        Assert.Equal(-1.5f, car.LateralMeters, 0.01f);
        Assert.Equal(0.14f, car.SigmaMeters, 1e-3f);

        builder.Begin(1000);
        builder.AddHuman(0, HumanMessage(0, -1000, state));
        builder.End();
        car = view.Car(0);
        Assert.Equal(2f, car.AgeSeconds, 1e-3f);
        Assert.Equal(525f, car.StationMeters, 0.05f);
        Assert.Equal(5f, car.SigmaMeters, 1e-3f);

        builder.Begin(1000);
        builder.AddHuman(0, HumanMessage(0, 1500, state));
        builder.End();
        Assert.Equal(0f, view.Car(0).AgeSeconds);
        Assert.Equal(500f, view.Car(0).StationMeters, 0.05f);
    }

    [Fact(DisplayName = "vue de course : l'étendue vient des sphères de collision, 2,3 m et 1,0 m par défaut")]
    public void SetExtent_FromTheCollisionSpheres()
    {
        RaceViewBuilder builder = NewBuilder(out RaceView view);
        VehicleState state = StateAt(100f, 0f, 30f, 0f);
        builder.Begin(0);
        builder.AddAi(1, in state);
        builder.AddAi(2, in state);
        builder.End();
        Assert.Equal(2.3f, view.Car(1).HalfLengthMeters);
        Assert.Equal(1f, view.Car(1).HalfWidthMeters);

        CarCollisionSphere[] spheres =
        [
            new(new Vector3(1.5f, 0f, 0.4f), 0.8f, 0.5f, 0.1f),
            new(new Vector3(-1.5f, 0f, 0.4f), 0.8f, 0.5f, 0.1f),
            new(new Vector3(0f, 0.2f, 0.4f), 0.8f, 0.5f, 0.1f),
        ];
        BodyResponseData response = default;
        CarDescription description = new(spheres, in response, 2.5f, Vector3.Zero);
        builder.SetExtent(2, in description);
        builder.Begin(0);
        builder.AddAi(2, in state);
        builder.End();
        Assert.Equal(2.3f, view.Car(2).HalfLengthMeters, 1e-4f);
        Assert.Equal(1f, view.Car(2).HalfWidthMeters, 1e-4f);
    }

    [Fact(DisplayName = "vue de course : Begin, AddAi, AddHuman, End et Due n'allouent pas")]
    public void Build_DoesNotAllocate()
    {
        RaceViewBuilder builder = NewBuilder(out RaceView view);
        VehicleState ai = StateAt(500f, 2f, 40f, 1f);
        CarStateMessage human = HumanMessage(0, 900, StateAt(520f, -1.5f, 50f, 0f));
        int due = 0;
        void Pass(long step)
        {
            if (builder.Due(step)) due++;
            builder.Begin(step);
            for (int id = 1; id < RaceView.Capacity; id++) builder.AddAi(id, in ai);
            builder.AddHuman(0, in human);
            builder.End();
        }
        Pass(1000);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int pass = 1; pass <= 50; pass++) Pass(1000 + pass * 10);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated == 0, $"allocation {allocated} o ({due})");
        Assert.Equal(RaceView.Capacity, view.Count);
    }

    [Fact(DisplayName = "vue de course : la construction n'est due que tous les StepsPerBuild pas")]
    public void Due_OnlyEveryStepsPerBuild()
    {
        RaceViewBuilder builder = NewBuilder(out _);
        Assert.Equal(10, builder.StepsPerBuild);
        Assert.True(builder.Due(0));
        Assert.True(builder.Due(1000));
        Assert.False(builder.Due(1001));
        Assert.False(builder.Due(1009));
    }
}
