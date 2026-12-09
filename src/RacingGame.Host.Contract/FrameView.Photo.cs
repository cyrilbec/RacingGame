using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>
/// Mode photo (version 21). Hors mode photo tout est à 0. Actif : focale, ouverture et exposition réglées par l'utilisateur,
/// mise au point sur le centre de la caisse, netteté entre <see cref="NearSharpMeters"/> et <see cref="FarSharpMeters"/>
/// (0 = infini). <see cref="CaptureSerial"/> change à chaque demande de capture.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct PhotoView
{
    public byte Active;
    public uint CaptureSerial;
    public float FocalMm, FNumber, ExposureEv, FocusMeters, NearSharpMeters, FarSharpMeters;
}
