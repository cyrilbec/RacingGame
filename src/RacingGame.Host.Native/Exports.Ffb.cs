using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Export de télémétrie FFB (API 16).</summary>
internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_copy_ffb_telemetry", CallConvs = [typeof(CallConvCdecl)])]
    internal static int CopyFfbTelemetry(nint handle, RgFfbSample* destination, int capacity, int* count)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (capacity < 0 || (destination == null && capacity > 0) || count == null)
                return ExportErrors.Fail(ExportErrors.Argument, $"destination ou compteur nul, ou capacité {capacity} invalide.");
            ReadOnlySpan<HostFfbPoint> points = host.Host.Buffers.FfbTelemetry;
            int copied = Math.Min(capacity, points.Length);
            for (int i = 0; i < copied; i++)
            {
                HostFfbPoint p = points[i];
                destination[i] = new RgFfbSample
                {
                    SentNormalized = p.SentNormalized, LateralNm = p.LateralNm, VerticalNm = p.VerticalNm,
                    LongitudinalNm = p.LongitudinalNm, RawTorqueNm = p.RawTorqueNm, ProcessedTorqueNm = p.ProcessedTorqueNm,
                };
            }
            *count = copied;
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
