using System.Text.Json;

namespace RacingGame.Controls;

/// <summary>Shared mechanics of the user JSON stores: atomic replacement and newer-version detection.</summary>
internal static class AtomicJsonFile
{
    /// <summary>
    /// Writes through a temporary file, then replaces <paramref name="path"/>. The previous file becomes
    /// <paramref name="backupPath"/> when one is given; otherwise any valid backup stays untouched.
    /// </summary>
    public static void Write(string path, string? backupPath, Action<Stream> write)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (FileStream output = new(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(output);
                output.Flush(flushToDisk: true);
            }

            if (File.Exists(path)) File.Replace(temporary, path, backupPath);
            else File.Move(temporary, path);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>True when the file's top-level "version" is greater than <paramref name="currentVersion"/>.</summary>
    public static bool IsNewerVersion(string path, int currentVersion)
    {
        try
        {
            using FileStream input = File.OpenRead(path);
            using JsonDocument data = JsonDocument.Parse(input);
            return data.RootElement.ValueKind == JsonValueKind.Object &&
                data.RootElement.TryGetProperty("version", out JsonElement version) &&
                version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out int number) &&
                number > currentVersion;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        catch (JsonException) { return false; }
    }
}
