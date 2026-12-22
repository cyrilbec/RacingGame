using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Plan 141, prompt 09 : le style d'une IA lit l'eau de la piste dès son premier tour.</summary>
public sealed class StyleMouilleTests
{
    [Fact(DisplayName = "style : sous la pluie, le premier tour porte déjà l'écart du mouillé")]
    public void PremierTour_PorteLEcartDuMouille()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        StageSetup wet = SyntheticStage.Oval().WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        TrackWaterState water = wet.CreateWater()!;
        DriverPersonality wetDriver = new(0f, 0f, 0f, .02f, .5f);
        AiDriver driver = new(in specs, RacingLine.Constant(new DrivableCorridor(wet), 0), AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs), .85f)
        {
            Style = new DriverStyle(wetDriver, 100, 1, 0),
            BindsWetGrip = true,
        };
        driver.BindTrackState(water);

        float first = float.NaN;
        // Une seconde simulée suffit : le facteur du premier tour est fixé dès la première commande.
        LapSimulation.RunStint(wet, in specs, driver, 0, 1,
            new LapRunOptions { MaxSimulatedSeconds = 1f, StepObserver = _ => { if (float.IsNaN(first)) first = driver.LapFactor; } }, water: water);

        Assert.Equal(AiLevel.PaceFactorFor(.02f), first, 5);
        Assert.True(first < 1f);
    }
}
