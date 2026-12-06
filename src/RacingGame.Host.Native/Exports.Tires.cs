using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Export de géométrie des pneus (API 17).</summary>
internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_tire_geometry", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetTireGeometry(nint handle, int wheel, float outerRadiusMeters, float rimRadiusMeters, float halfWidthMeters)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if ((uint)wheel > 3u) return ExportErrors.Fail(ExportErrors.Argument, $"roue {wheel} hors de 0 à 3.");
            if (!(float.IsFinite(outerRadiusMeters) && outerRadiusMeters > 0f && float.IsFinite(rimRadiusMeters) && rimRadiusMeters > 0f
                && float.IsFinite(halfWidthMeters) && halfWidthMeters > 0f))
                return ExportErrors.Fail(ExportErrors.Argument, "rayons et demi-largeur : finis et positifs attendus.");
            host.Host.SetTireGeometry(wheel, outerRadiusMeters, rimRadiusMeters, halfWidthMeters);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
