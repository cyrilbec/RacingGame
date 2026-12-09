namespace RacingGame.Frontend;

public readonly record struct PhotoSharpness(float NearMeters, float FarMeters); // FarMeters 0 = infini

public static class PhotoOptics
{
    private const double SensorHeightMm = 24.0;
    private const double CircleOfConfusionMm = 0.03;

    public static float VerticalFovDegrees(float focalMm)
    {
        double f = focalMm;
        return (float)(2.0 * Math.Atan(SensorHeightMm / (2.0 * f)) * 180.0 / Math.PI);
    }

    public static PhotoSharpness Sharpness(float focalMm, float fNumber, float focusMeters)
    {
        double f = focalMm;
        double n = fNumber;
        double s = Math.Max(focusMeters * 1000.0, f + 1.0);
        double h = f * f / (n * CircleOfConfusionMm) + f;
        double near = s * (h - f) / (h + s - 2.0 * f);
        double far = s < h ? s * (h - f) / (h - s) : 0.0;
        return new PhotoSharpness((float)(near / 1000.0), (float)(far / 1000.0));
    }
}

public enum PhotoSetting { Focal, Aperture, Exposure }

public sealed class PhotoMode
{
    private static readonly float[] FocalSteps = { 14f, 18f, 24f, 28f, 35f, 50f, 70f, 85f, 105f, 135f, 200f };
    private static readonly float[] ApertureSteps = { 1.4f, 2f, 2.8f, 4f, 5.6f, 8f, 11f, 16f };
    private const int ExposureLimitThirds = 9; // ±3 IL par pas de 1/3

    private int _focalIndex = 4;    // 35 mm
    private int _apertureIndex = 4; // f/5.6
    private int _exposureThirds;

    public bool Active { get; private set; }
    public float FocalMm => FocalSteps[_focalIndex];
    public float FNumber => ApertureSteps[_apertureIndex];
    public float ExposureEv => _exposureThirds / 3f;
    public uint CaptureSerial { get; private set; }

    public void Enter() => Active = true;

    public void Exit() => Active = false;

    public void Adjust(PhotoSetting setting, int steps)
    {
        if (!Active) return;
        switch (setting)
        {
            case PhotoSetting.Focal:
                _focalIndex = Math.Clamp(_focalIndex + steps, 0, FocalSteps.Length - 1);
                break;
            case PhotoSetting.Aperture:
                _apertureIndex = Math.Clamp(_apertureIndex + steps, 0, ApertureSteps.Length - 1);
                break;
            case PhotoSetting.Exposure:
                _exposureThirds = Math.Clamp(_exposureThirds + steps, -ExposureLimitThirds, ExposureLimitThirds);
                break;
        }
    }

    public void RequestCapture()
    {
        if (!Active) return;
        CaptureSerial++;
    }
}
