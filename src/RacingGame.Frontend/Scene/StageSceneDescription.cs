using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Description statique d'une spéciale, lue une fois dans le contenu.</summary>
public sealed class StageSceneDescription
{
    public IReadOnlyDictionary<string, SurfaceFamily> Families => throw new NotImplementedException();
    public StageLookSettings Look => throw new NotImplementedException();
    public IReadOnlyList<Underpass> Underpasses => throw new NotImplementedException();
    public GrassLayout Grass => throw new NotImplementedException();
    public IReadOnlyList<PlantInstance> Plants => throw new NotImplementedException();
    public IReadOnlyList<TracksideInstance> Trackside => throw new NotImplementedException();
    public IReadOnlyList<Ribbon> Ribbons => throw new NotImplementedException();

    public static StageSceneDescription Describe(IContentStore store, string stageId) => throw new NotImplementedException();
}
