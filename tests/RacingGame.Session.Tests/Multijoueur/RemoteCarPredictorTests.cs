using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Race;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 138, prompt 04 (contrat-prediction.md, sections 2 et 3) : prédicteur des voitures distantes et lissage de l'affichage.</summary>
public sealed class RemoteCarPredictorTests
{
    private static readonly SimulationRate Rate = new(1000);

    private static RemoteCarPredictor Fed(RemoteCarModel model, float speed, float yawRate, float deceleration = 0f, float steer = 0f)
    {
        RemoteCarPredictor predictor = new(Rate, model);
        // Quarante échantillons à 10 ms : l'accélération filtrée a convergé vers sa valeur et la dernière vitesse est celle demandée.
        for (int k = 0; k < 40; k++)
        {
            // deceleration > 0 : la voiture ralentit de cette valeur par seconde, donc elle allait plus vite avant.
            float s = speed + deceleration * (39 - k) * .01f;
            predictor.AddSample(k * 10, new Vector3(k * s * .01f, 0, 0), Quaternion.Identity, new Vector3(s, 0, 0), new Vector3(0, 0, yawRate), steer);
        }
        return predictor;
    }

    private static void Predict(RemoteCarPredictor predictor, float seconds, out Vector3 position, out Vector3 velocity)
    {
        predictor.Predict(predictor.SampleStep + (long)Math.Round(seconds * 1000), out position, out _, out velocity, out _);
    }

    [Fact(DisplayName = "RemoteCarPredictor M1 : 50 m/s en ligne droite, à 0,1 s la voiture est 5 m devant")]
    public void StraightLine()
    {
        RemoteCarPredictor predictor = Fed(RemoteCarModel.M1, 50f, 0f);
        Vector3 origin = new(39 * 50f * .01f, 0, 0);
        Predict(predictor, .1f, out Vector3 position, out _);
        Assert.Equal(5f, position.X - origin.X, 1e-4);
        Assert.Equal(0f, position.Y, 1e-4);
    }

    [Fact(DisplayName = "RemoteCarPredictor M1 : virage constant, à 0,2 s la position suit l'arc de rayon 100 m")]
    public void ConstantTurn()
    {
        RemoteCarPredictor predictor = Fed(RemoteCarModel.M1, 50f, .5f);
        Vector3 origin = new(39 * 50f * .01f, 0, 0);
        Predict(predictor, .2f, out Vector3 position, out _);
        const double radius = 100;
        Assert.Equal(radius * Math.Sin(.1), position.X - origin.X, 1e-3);
        Assert.Equal(radius * (1 - Math.Cos(.1)), position.Y, 1e-3);
    }

    [Fact(DisplayName = "RemoteCarPredictor M1 : freinage constant, la voiture s'arrête à 0,5 s et ne recule pas")]
    public void BrakingStops()
    {
        RemoteCarPredictor predictor = Fed(RemoteCarModel.M1, 10f, 0f, deceleration: 20f);
        Assert.Equal(-20f, predictor.Acceleration, 1e-2);
        predictor.Predict(predictor.SampleStep, out Vector3 start, out _, out _, out _);
        Predict(predictor, 1f, out Vector3 position, out Vector3 velocity);
        Assert.Equal(2.5f, position.X - start.X, 1e-2);
        Assert.Equal(0f, velocity.X, 1e-3);
    }

    [Fact(DisplayName = "RemoteCarPredictor : saut de 1 m à l'échantillon, 150 ms plus tard le décalage d'affichage vaut e^-1 m")]
    public void SmoothingDecays()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        RemoteCarBody body = new(AdversairesScenarios.Solver(specs, opponent: true).Describe(), Rate, true, RemoteCarModel.M1);
        VehicleState at(float x) => new(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 0);
        body.SetSample(0, at(0));
        for (int n = 1; n <= 100; n++) body.PredictTo(n);
        body.SetSample(100, at(1f));
        Assert.Equal(1.0, body.DisplayOffsetMeters.Length(), 1e-4);
        for (int n = 101; n <= 250; n++) body.PredictTo(n);
        Assert.Equal(Math.Exp(-1), body.DisplayOffsetMeters.Length(), 1e-3);
        Assert.Equal(0, body.Snaps);
    }

    [Fact(DisplayName = "RemoteCarPredictor : un décalage de plus de 3 m est remis à zéro et compté")]
    public void BigJumpSnaps()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        RemoteCarBody body = new(AdversairesScenarios.Solver(specs, opponent: true).Describe(), Rate, true, RemoteCarModel.M1);
        VehicleState at(float x) => new(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 0);
        body.SetSample(0, at(0));
        for (int n = 1; n <= 100; n++) body.PredictTo(n);
        body.SetSample(100, at(5f));
        Assert.Equal(1, body.Snaps);
        Assert.Equal(0.0, body.DisplayOffsetMeters.Length(), 1e-6);
    }
}
