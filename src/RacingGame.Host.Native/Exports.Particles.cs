using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Exports des particules publiées par l'hôte (plan 81).</summary>
internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_particle_spawns", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ParticleSpawns(nint handle, ParticleSpawnView* destination, int capacity, int* dropped)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (capacity < 0 || (destination == null && capacity > 0)) return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} invalide.");
            IHostBuffers buffers = host.Host.Buffers;
            if (dropped != null) *dropped = buffers.ParticleSpawnsDropped;
            ReadOnlySpan<ParticleSpawnView> spawns = buffers.ParticleSpawns;
            if (destination == null) return spawns.Length;
            int count = Math.Min(capacity, spawns.Length);
            spawns[..count].CopyTo(new Span<ParticleSpawnView>(destination, capacity));
            return count;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_particle_looks", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ParticleLooks(nint handle, ParticleLookView* destination, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (capacity < 0 || (destination == null && capacity > 0)) return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} invalide.");
            return host.Host.ParticleLooks(new Span<ParticleLookView>(destination, capacity));
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
