using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RacingGame.Controls;

namespace RacingGame.Frontend.Settings;

/// <summary>Lecture et écriture atomique des réglages JSON du dossier utilisateur.</summary>
internal static class SettingsFile
{
    /// <summary>Contenu du fichier, ou <c>null</c> s'il est absent, illisible ou corrompu.</summary>
    public static T? Read<T>(string directory, string fileName, JsonTypeInfo<T> typeInfo) where T : class
    {
        try
        {
            using FileStream input = File.OpenRead(Path.Combine(directory, fileName));
            return JsonSerializer.Deserialize(input, typeInfo);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Écrit le fichier par remplacement atomique ; <c>false</c> si le disque refuse.</summary>
    public static bool Write<T>(string directory, string fileName, T value, JsonTypeInfo<T> typeInfo) where T : class
    {
        try
        {
            Directory.CreateDirectory(directory);
            AtomicJsonFile.Write(Path.Combine(directory, fileName), null, output => JsonSerializer.Serialize(output, value, typeInfo));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
