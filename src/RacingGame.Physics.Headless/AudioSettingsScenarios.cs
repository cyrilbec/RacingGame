using RacingGame.Audio;

namespace RacingGame.Physics.Headless;

internal static class AudioSettingsScenarios
{
    public static void Verify()
    {
        AudioSettings d = AudioSettings.Default;
        Require(d.ReverbEnabled && d.WheelImpactsEnabled && d.BodyImpactsEnabled && d.ImpactVolumeDb == 0f, "Audio defaults must be all true and 0 dB.");
        Require(new AudioSettings(ImpactVolumeDb: 40f).Normalized().ImpactVolumeDb == 6f, "40 dB must clamp to 6.");
        Require(new AudioSettings(ImpactVolumeDb: -100f).Normalized().ImpactVolumeDb == -24f, "-100 dB must clamp to -24.");
        Require(new AudioSettings(ImpactVolumeDb: float.NaN).Normalized().ImpactVolumeDb == 0f, "NaN must become 0 dB.");
        Require(MathF.Abs(new AudioSettings().ImpactGain - 1f) < 1e-6f, "0 dB gain must be 1.");
        Require(MathF.Abs(new AudioSettings(ImpactVolumeDb: -6f).ImpactGain - .5012f) < 1e-4f, "-6 dB gain must be 0.5012.");

        string dir = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-audio-settings-"));
        try
        {
            Require(AudioSettings.Load(dir) == d, "A missing file must load the defaults.");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, AudioSettings.FileName);
            File.WriteAllText(file, "{ not json");
            Require(AudioSettings.Load(dir) == d, "A broken file must load the defaults.");
            File.WriteAllText(file, "{\"reverbEnabled\":false,\"unknownField\":3,\"impactVolumeDb\":40}");
            AudioSettings partial = AudioSettings.Load(dir);
            Require(!partial.ReverbEnabled && partial.WheelImpactsEnabled && partial.BodyImpactsEnabled && partial.ImpactVolumeDb == 6f,
                "Unknown fields are ignored, absent ones default, volume is clamped.");
            AudioSettings custom = new(false, true, false, -9.5f);
            Require(custom.Save(dir), "Saving must succeed.");
            Require(AudioSettings.Load(dir) == custom, "Save then load must round-trip.");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}