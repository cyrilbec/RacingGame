using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Export des oiseaux publiés par l'hôte (plan 64).</summary>
internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_birds", CallConvs = [typeof(CallConvCdecl)])]
    internal static int Birds(nint handle, BirdInstanceView* destination, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (capacity < 0 || (destination == null && capacity > 0)) return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} invalide.");
            ReadOnlySpan<BirdInstanceView> birds = host.Host.Buffers.Birds;
            if (destination == null) return birds.Length;
            int count = Math.Min(capacity, birds.Length);
            birds[..count].CopyTo(new Span<BirdInstanceView>(destination, capacity));
            return count;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
