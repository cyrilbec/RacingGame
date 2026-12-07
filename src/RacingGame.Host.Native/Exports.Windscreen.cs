using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Exports du pare-brise et des essuie-glaces.</summary>
internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_wiper_geometry", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetWiperGeometry(nint handle, RgWiperGeometry* geometry)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (geometry == null) return ExportErrors.Fail(ExportErrors.Argument, "géométrie nulle.");
            if (geometry->StructSize != (uint)sizeof(RgWiperGeometry))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {geometry->StructSize} (attendu {sizeof(RgWiperGeometry)}).");
            host.SetWiperGeometry(in *geometry);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_windscreen", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetWindscreen(nint handle, RgWindscreenFrame* frame)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (frame == null) return ExportErrors.Fail(ExportErrors.Argument, "pare-brise nul.");
            if (frame->StructSize != (uint)sizeof(RgWindscreenFrame))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {frame->StructSize} (attendu {sizeof(RgWindscreenFrame)}).");
            host.Host.Commands.SetWindscreen(frame->ToFrame());
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_windscreen_water", CallConvs = [typeof(CallConvCdecl)])]
    internal static int WindscreenWater(nint handle, RgWindscreenWater* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            if (output->StructSize != (uint)sizeof(RgWindscreenWater))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {output->StructSize} (attendu {sizeof(RgWindscreenWater)}).");
            host.WindscreenWater(output);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
