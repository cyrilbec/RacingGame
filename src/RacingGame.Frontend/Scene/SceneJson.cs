using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Lecture commune des fichiers JSON d'une spéciale : fichier absent ou illisible, null.</summary>
internal static class SceneJson
{
    public const string LookFileName = "materials_look.json";

    public static JsonDocument? Open(IContentStore store, string stageId, string fileName)
    {
        string path = $"{StageCatalog.PackageDirectory(stageId)}/{fileName}";
        if (!store.FileExists(path)) return null;
        try
        {
            using Stream stream = store.OpenRead(path);
            return JsonDocument.Parse(stream);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Repère Godot (fichiers de contenu) vers ISO 8855.</summary>
    public static Vector3 ToIso(Vector3 godot) => new EngineCoordinates(EngineAxes.Godot).ToIsoPosition(godot);
}
