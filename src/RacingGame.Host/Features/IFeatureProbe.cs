namespace RacingGame.Host.Features;

/// <summary>Observateur des modules, pour la vérification « frontière : écrivain unique » : appelé autour de chaque <see cref="IHostFeature.Publish"/>.</summary>
internal interface IFeatureProbe
{
    void Before(IHostFeature feature, in FrameView view);

    void After(IHostFeature feature, in FrameView view);
}
