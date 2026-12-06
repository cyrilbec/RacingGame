using RacingGame.Frontend.Scene;

namespace RacingGame.Host;

/// <summary>
/// Description statique d'une spéciale ou d'un véhicule lue sans hôte ni session (exports de description, outils) : mêmes copies
/// que <see cref="SessionInfo.StageScene"/> et <see cref="VehicleInfo.Scene"/>, mais les erreurs de contenu sont levées.
/// </summary>
public static class HostSceneDescriptions
{
    /// <exception cref="InvalidDataException">Contenu illisible.</exception>
    public static StageSceneInfo Stage(HostContent content, string stageId) =>
        SessionInfoBuilder.StageScene(content.AsContentStore(), stageId) ?? throw new InvalidDataException($"Description de la spéciale '{stageId}' illisible.");

    /// <exception cref="InvalidDataException">Contenu illisible.</exception>
    public static VehicleSceneInfo Vehicle(HostContent content, string vehicleId) =>
        SessionInfoBuilder.VehicleScene(content.AsContentStore(), vehicleId) ?? throw new InvalidDataException($"Description du véhicule '{vehicleId}' illisible.");

    /// <summary>Nom de la famille de matériaux (minuscules, sans accent) ; ce que lit <c>materials_look.json</c>.</summary>
    public static string FamilyName(int family) => ((SurfaceFamily)family).ToString().ToLowerInvariant();
}
