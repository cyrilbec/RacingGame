using System.Runtime.InteropServices;
using RacingGame.Audio;
using RacingGame.Audio.Fmod;

namespace RacingGame.Physics.Headless;

/// <summary>Hôte natif sous Unreal : les DLL FMOD sont préchargées d'un autre dossier que celui de l'application, qui en a sa propre copie.</summary>
internal static class FmodPreloadScenarios
{
    public static void Verify()
    {
        string[] names = ["fmod.dll", "fmodstudio.dll"];
        if (!names.All(n => File.Exists(Path.Combine(AppContext.BaseDirectory, n))))
        {
            Console.WriteLine("DLL FMOD absentes : contrôle sans objet.");
            return;
        }
        string other = Path.Combine(AppContext.BaseDirectory, "fmod-prechargees");
        Directory.CreateDirectory(other);
        foreach (string name in names)
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(other, name), overwrite: true);
            NativeLibrary.Load(Path.Combine(other, name));
        }

        // Banque volontairement invalide : seul le démarrage de FMOD Studio est contrôlé.
        using var backend = new FmodCoreAudioBackend(studioBank: new StudioBankSource(null, new byte[16]));
        if (!backend.IsAvailable) throw new InvalidOperationException("backend FMOD indisponible avec des DLL préchargées");
    }
}
