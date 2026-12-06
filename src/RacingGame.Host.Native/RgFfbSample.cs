using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_ffb_sample</c> (rg_host.h) : échantillon de télémétrie du retour de force.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgFfbSample
{
    public float SentNormalized, LateralNm, VerticalNm, LongitudinalNm, RawTorqueNm, ProcessedTorqueNm;
}
