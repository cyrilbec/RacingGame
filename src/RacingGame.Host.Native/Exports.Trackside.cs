using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Host;

namespace RacingGame.Host.Native;

internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_trackside_objects", CallConvs = [typeof(CallConvCdecl)])]
    internal static int TracksideObjects(nint handle, TracksideObjectView* destination, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (capacity < 0 || (destination == null && capacity > 0))
                return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} invalide.");
            ReadOnlySpan<TracksideObjectView> objects = host.Host.Buffers.TracksideObjects;
            if (destination == null) return objects.Length;
            int count = Math.Min(capacity, objects.Length);
            objects[..count].CopyTo(new Span<TracksideObjectView>(destination, capacity));
            return count;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    /// <summary>API 25 : table statique de liaison ; même convention que rg_host_trackside_objects.</summary>
    [UnmanagedCallersOnly(EntryPoint = "rg_host_trackside_bindings", CallConvs = [typeof(CallConvCdecl)])]
    internal static int TracksideBindings(nint handle, TracksideBindingView* destination, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (capacity < 0 || (destination == null && capacity > 0))
                return ExportErrors.Fail(ExportErrors.Argument, $"destination nulle ou capacité {capacity} invalide.");
            ReadOnlySpan<TracksideBindingView> bindings = host.Host.Buffers.TracksideBindings;
            if (destination == null) return bindings.Length;
            int count = Math.Min(capacity, bindings.Length);
            bindings[..count].CopyTo(new Span<TracksideBindingView>(destination, capacity));
            return count;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
