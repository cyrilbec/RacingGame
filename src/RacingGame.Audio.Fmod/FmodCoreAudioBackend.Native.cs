using System.Reflection;
using System.Runtime.InteropServices;

namespace RacingGame.Audio.Fmod;

/// <summary>Résolution de la bibliothèque native FMOD et contexte mémoire partagé avec le callback DSP.</summary>
public sealed unsafe partial class FmodCoreAudioBackend
{
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "Location vide en NativeAOT (repli sur AppContext.BaseDirectory, deja prevu) ; comportement Godot inchange.")]
    private static IntPtr ResolveFmodLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        bool core = string.Equals(libraryName, "fmod", StringComparison.OrdinalIgnoreCase);
        if (!core && !string.Equals(libraryName, FMOD.Studio.STUDIO_VERSION.dll, StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;

        string fileName = OperatingSystem.IsWindows() ? $"{libraryName}.dll" :
            OperatingSystem.IsMacOS() ? $"lib{libraryName}.dylib" : $"lib{libraryName}.so";
        if (TryLoadAlreadyLoaded(fileName, out IntPtr loaded)) return loaded;
        string? assemblyDirectory = string.IsNullOrEmpty(assembly.Location) ? null : Path.GetDirectoryName(assembly.Location);
        string[] candidates =
        [
            assemblyDirectory is null ? string.Empty : Path.Combine(assemblyDirectory, fileName),
            Path.Combine(AppContext.BaseDirectory, fileName),
            Path.Combine(Environment.CurrentDirectory, fileName)
        ];

        foreach (string candidate in candidates)
        {
            if (candidate.Length == 0 || !File.Exists(candidate)) continue;
            try { return NativeLibrary.Load(candidate); }
            catch (DllNotFoundException exception)
            {
                throw new DllNotFoundException($"FMOD Core exists at '{candidate}' but the operating system could not load it or one of its native dependencies.", exception);
            }
            catch (BadImageFormatException exception)
            {
                throw new BadImageFormatException($"FMOD Core at '{candidate}' has an incompatible architecture for this Godot process.", exception);
            }
        }
        return IntPtr.Zero;
    }

    /// <summary>
    /// Réutilise la bibliothèque déjà présente dans le processus (le client Unreal précharge celles voisines de l'hôte). Une
    /// seconde copie chargée d'un autre dossier ne connaît pas les handles de la première : ERR_INVALID_HANDLE.
    /// </summary>
    private static bool TryLoadAlreadyLoaded(string fileName, out IntPtr handle)
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        foreach (System.Diagnostics.ProcessModule module in process.Modules)
            if (string.Equals(module.ModuleName, fileName, StringComparison.OrdinalIgnoreCase))
                return NativeLibrary.TryLoad(module.FileName, out handle);
        handle = IntPtr.Zero;
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Context
    {
        public int SampleRate;
        public IntPtr CabinHandle;
        public IntPtr WipersHandle;
        public IntPtr RainHandle;
        public IntPtr SurfaceHandle;
        public IntPtr ImpactsHandle;
        public IntPtr ScrapeHandle;
        public IntPtr AuxHandle;
        public IntPtr EngineHandle;
        public IntPtr CarHandle;
        public IntPtr ContactsHandle;
        public IntPtr CrossfeedHandle;
        public long ProcessedBlocks;
    }

    private static void Check(FMOD.RESULT result, string operation)
    {
        if (result != FMOD.RESULT.OK)
            throw new InvalidOperationException($"FMOD Core {operation} failed: {result}.");
    }

    // La poignée est un emplacement non managé : la voix se retrouve sans allouer.
    private static T? Voice<T>(IntPtr handle) where T : class =>
        handle == IntPtr.Zero ? null : System.Runtime.CompilerServices.Unsafe.As<T>(GCHandle.FromIntPtr(handle).Target);
}
