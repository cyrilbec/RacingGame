using System.Text;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>
/// Aperçu de l'aspect d'une spéciale : le texte fourni remplace <c>materials_look.json</c>, sans l'écrire. Les noms du GLB sont lus une fois ;
/// chaque aperçu passe par les lecteurs du jeu, donc par leurs bornes et leurs matrices de couleur.
/// </summary>
public sealed class StageLookPreview(IContentStore store, string stageId)
{
    private readonly GlbInfo? _model = StageSceneDescription.ReadModel(store, stageId);

    /// <exception cref="InvalidDataException">Texte qui n'est pas du JSON, d'une autre version ou hors vocabulaire.</exception>
    public StageSceneDescription Read(string lookJson)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(lookJson);
        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes);
            return StageSceneDescription.DescribeLook(new Overlay(store, $"{StageCatalog.PackageDirectory(stageId)}/{SceneJson.LookFileName}", bytes),
                stageId, _model);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    /// <summary>Contenu d'origine, un fichier remplacé.</summary>
    private sealed class Overlay(IContentStore inner, string path, byte[] bytes) : IContentStore
    {
        public bool FileExists(string file) => file == path || inner.FileExists(file);
        public Stream OpenRead(string file) => file == path ? new MemoryStream(bytes, writable: false) : inner.OpenRead(file);
        public IReadOnlyList<string> ListDirectories(string directory) => inner.ListDirectories(directory);
    }
}
