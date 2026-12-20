using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 139, prompt 03 (contrat-pipeline.md, section 4) : le monde des IA dans son thread donne, à chaque pas, les mêmes états au bit près que le mode réseau synchrone de
/// même latence (2 lots, conditions nulles) ; Sebring, 8 IA, gomme, course de 3 tours, 60 s, à 1 000 et 2 000 Hz.
/// </summary>
public sealed class PipelineTests(ITestOutputHelper output)
{
    private static Lazy<PipelineScenarios.Result> Course(int hz) => new(() =>
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        var configuration = HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
        return PipelineScenarios.Run(configuration, TestVehicles.ReferenceId, specs, SebringFixture.Stage.Value, hz);
    });

    private static readonly Dictionary<int, Lazy<PipelineScenarios.Result>> Runs = new() { [1000] = Course(1000), [2000] = Course(2000) };

    private PipelineScenarios.Result Result(int hz)
    {
        PipelineScenarios.Result r = Runs[hz].Value;
        output.WriteLine($"{hz} Hz : {r.Steps} pas, premier écart au pas {r.FirstDifferentStep} (participant {r.FirstDifferentCar}), contacts appliqués S/P {r.Contacts[0]}/{r.Contacts[1]} "
            + $"(premier au pas {r.FirstContactStep[0]}/{r.FirstContactStep[1]}), octets alloués par la session S/P {r.SessionBytes[0]}/{r.SessionBytes[1]}, par le pipeline {r.ThreadBytes}, "
            + $"messages ignorés S/P {r.Dropped[0]}/{r.Dropped[1]}, pas du serveur S/P {r.ServerSteps[0]}/{r.ServerSteps[1]}");
        return r;
    }

    [Theory(DisplayName = "pipeline : états du joueur et de toutes les IA, classements identiques au bit près à chaque pas")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void EgaliteAuBit(int hz)
    {
        PipelineScenarios.Result r = Result(hz);
        Assert.True(r.FirstDifferentStep == 0, $"premier écart au pas {r.FirstDifferentStep}, participant {r.FirstDifferentCar} (0 joueur, 1 à 8 IA, -1 classement)");
        Assert.Equal(r.Steps, r.ServerSteps[0]);
        Assert.Equal(r.Steps, r.ServerSteps[1]);
    }

    [Theory(DisplayName = "pipeline : au moins un contact joueur-IA appliqué dans les 10 premières secondes, identique en S et en P")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void ContactJoueurIa(int hz)
    {
        PipelineScenarios.Result r = Result(hz);
        Assert.True(r.Contacts[0] >= 1 && r.Contacts[1] >= 1, $"contacts appliqués S {r.Contacts[0]}, P {r.Contacts[1]}");
        Assert.Equal(r.Contacts[0], r.Contacts[1]);
        Assert.Equal(r.FirstContactStep[0], r.FirstContactStep[1]);
        Assert.InRange(r.FirstContactStep[1], 1, (long)(PipelineScenarios.ContactSeconds * hz));
    }

    [Theory(DisplayName = "pipeline : aucun message ignoré, 0 octet alloué par pas après 5 s (session et pipeline)")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void ZeroAllocation(int hz)
    {
        PipelineScenarios.Result r = Result(hz);
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Assert.All(r.SessionBytes, n => Assert.Equal(0, n));
        Assert.Equal(0, r.ThreadBytes);
    }
}
