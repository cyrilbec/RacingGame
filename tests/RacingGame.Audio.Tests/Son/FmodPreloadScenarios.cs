using System.Runtime.InteropServices;
using RacingGame.Audio;
using RacingGame.Audio.Fmod;

namespace RacingGame.Audio.Tests;

/// <summary>Hôte natif sous Unreal : fmod.dll est préchargée d'un autre dossier que celui de l'application, qui en a sa propre copie.</summary>
internal static class FmodPreloadScenarios
{
    public static void Verify()
    {
        const string Name = "fmod.dll";
        string own = Path.Combine(AppContext.BaseDirectory, Name);
        if (!File.Exists(own))
        {
            Console.WriteLine("DLL FMOD absente : contrôle sans objet.");
            return;
        }
        string other = Path.Combine(AppContext.BaseDirectory, "fmod-prechargees");
        Directory.CreateDirectory(other);
        File.Copy(own, Path.Combine(other, Name), overwrite: true);
        NativeLibrary.Load(Path.Combine(other, Name));

        using var backend = new FmodCoreAudioBackend();
        if (!backend.IsAvailable) throw new InvalidOperationException("backend FMOD indisponible avec une DLL préchargée");
    }
}
