namespace RacingGame.Frontend;

public readonly record struct PhotoSharpness(float NearMeters, float FarMeters); // FarMeters 0 = infini

public static class PhotoOptics
{
    public static float VerticalFovDegrees(float focalMm) => 0f;

    public static PhotoSharpness Sharpness(float focalMm, float fNumber, float focusMeters) => default;
}

public enum PhotoSetting { Focal, Aperture, Exposure }

public sealed class PhotoMode
{
    public bool Active { get; }
    public float FocalMm { get; }
    public float FNumber { get; }
    public float ExposureEv { get; }
    public uint CaptureSerial { get; }

    public void Enter() { }

    public void Exit() { }

    public void Adjust(PhotoSetting setting, int steps) { }

    public void RequestCapture() { }
}
