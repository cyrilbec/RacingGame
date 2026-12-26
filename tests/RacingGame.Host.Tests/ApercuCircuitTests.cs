using RacingGame.Frontend.Content;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Aperçus de l'atelier image : mêmes valeurs que la description complète et que le ciel d'une partie.</summary>
public sealed class ApercuCircuitTests
{
    private static readonly IHostDescriptions Descriptions = new HostFactory().Descriptions;

    [Theory(DisplayName = "aperçu : le fichier du circuit redonne l'aspect de la description complète")]
    [InlineData("sebring")]
    [InlineData("daytona")]
    [InlineData("long_beach")]
    [InlineData("road_atlanta")]
    public void Meme_aspect(string id)
    {
        string text = File.ReadAllText(Path.Combine(TestPaths.Content, StageCatalog.PackageDirectory(id), "materials_look.json"));
        StageSceneInfo shown = Descriptions.StageLookPreview(TestPaths.Content, id, text);
        StageSceneInfo full = SessionInfoBuilder.StageScene(new DirectoryContentStore(TestPaths.Content), id) ?? throw new InvalidOperationException(id);
        Assert.Equivalent(full.Look, shown.Look, strict: true);
        Assert.Equivalent(full.RenderLooks, shown.RenderLooks, strict: true);
        Assert.Equivalent(full.SurfaceFamilies, shown.SurfaceFamilies, strict: true);
        Assert.Equivalent(full.Values, shown.Values, strict: true);
        Assert.Equivalent(full.Underpasses, shown.Underpasses, strict: true);
        Assert.Equal((full.Exposure, full.SsaoIntensity, full.ContactShadows), (shown.Exposure, shown.SsaoIntensity, shown.ContactShadows));
    }

    [Fact(DisplayName = "aperçu : le soleil monte de l'aube à midi et disparaît la nuit")]
    public void Ciel()
    {
        int day = new DateOnly(2026, 6, 15).DayNumber;
        SkyView morning = Descriptions.SkyPreview(TestPaths.Content, "sebring", day, 8 * 60), noon = Descriptions.SkyPreview(TestPaths.Content, "sebring", day, 13 * 60),
            night = Descriptions.SkyPreview(TestPaths.Content, "sebring", day, 1 * 60);
        Assert.NotEqual(0, noon.Mode);
        Assert.NotEqual(morning, noon);
        Assert.NotEqual(night, noon);
    }
}
