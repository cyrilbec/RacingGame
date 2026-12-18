using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Zones d'herbe publiées par l'hôte (<see cref="StageInfo.GrassZones"/>) : qui les fait calculer, et arrêt à la fermeture.</summary>
public sealed class GrassZonesTests
{
    [Fact(DisplayName = "herbe : zones calculées pour une session Godot seulement (ni Unreal, ni vérification)")]
    public void Option()
    {
        SessionStart start = new("v", "s");
        Assert.True(HostOptionsMapping.ToOptions(new HostLaunch(HostEngine.Godot, "racine"), in start).GrassZones);
        Assert.False(HostOptionsMapping.ToOptions(new HostLaunch(HostEngine.Unreal, "racine"), in start).GrassZones);
        Assert.False(new HostOptions { Content = HostOptionsMapping.ContentOf(new HostLaunch(HostEngine.Godot, "racine")), VehicleId = "v", StageId = "s" }.GrassZones);
    }

    [Fact(DisplayName = "herbe : calcul des zones annulé quand la session se ferme")]
    public async Task Annulation()
    {
        IContentStore store = new DirectoryContentStore(GameHostScenarios.FindClientRoot());
        StageSceneDescription description = StageSceneDescription.Describe(store, "sebring");
        using CancellationTokenSource cancel = new();
        cancel.Cancel();
        Task<GrassZonesInfo> zones = SessionInfoBuilder.GrassZones(store, description, cancel.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => zones);
        Assert.True(zones.IsCanceled);
    }
}
