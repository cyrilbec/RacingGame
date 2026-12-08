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
        if (!string.Equals(libraryName, "fmod", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;

        string fileName = OperatingSystem.IsWindows() ? "fmod.dll" :
            OperatingSystem.IsMacOS() ? "libfmod.dylib" : "libfmod.so";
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
        public long ProcessedBlocks;
    }
}
