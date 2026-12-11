using RacingGame.Frontend;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

// Mode photo : optique (FOV, netteté) et état (réglages, crans, capture).
internal static class PhotoModeScenarios
{
    public static void Verify()
    {
        VerifyFov();
        VerifySharpness();
        VerifyState();
        VerifyHost(replay: false);
        VerifyHost(replay: true);
    }

    private static bool Near(float actual, float expected, float rel = 0.005f) => MathF.Abs(actual - expected) <= rel * MathF.Abs(expected);

    private static void VerifyFov()
    {
        Require(Near(PhotoOptics.VerticalFovDegrees(35f), 37.85f), $"photo : FOV 35 mm = {PhotoOptics.VerticalFovDegrees(35f):F3}, attendu 37,85");
        Require(Near(PhotoOptics.VerticalFovDegrees(50f), 26.99f), $"photo : FOV 50 mm = {PhotoOptics.VerticalFovDegrees(50f):F3}, attendu 26,99");
        Require(Near(PhotoOptics.VerticalFovDegrees(24f), 53.13f), $"photo : FOV 24 mm = {PhotoOptics.VerticalFovDegrees(24f):F3}, attendu 53,13");
    }

    private static void VerifySharpness()
    {
        PhotoSharpness a = PhotoOptics.Sharpness(50f, 2.8f, 5f);
        Require(Near(a.NearMeters, 4.287f) && Near(a.FarMeters, 5.998f), $"photo : netteté 50 mm f/2.8 à 5 m = {a.NearMeters:F3} / {a.FarMeters:F3}, attendu 4,287 / 5,998");
        PhotoSharpness b = PhotoOptics.Sharpness(24f, 8f, 10f);
        Require(Near(b.NearMeters, 1.939f) && b.FarMeters == 0f, $"photo : netteté 24 mm f/8 à 10 m = {b.NearMeters:F3} / {b.FarMeters:F3}, attendu 1,939 / infini");
    }

    private static void VerifyState()
    {
        PhotoMode inactive = new();
        inactive.Adjust(PhotoSetting.Focal, 1);
        inactive.RequestCapture();
        Require(!inactive.Active && inactive.CaptureSerial == 0, "photo : inactif, Adjust et RequestCapture sans effet");

        PhotoMode m = new();
        m.Enter();
        Require(m.Active && m.FocalMm == 35f && MathF.Abs(m.FNumber - 5.6f) < 1e-4f && m.ExposureEv == 0f, "photo : défauts 35 mm, f/5.6, 0 IL");
        m.Adjust(PhotoSetting.Focal, 1);
        Require(m.FocalMm == 50f, $"photo : focale +1 = {m.FocalMm}, attendu 50");
        m.Adjust(PhotoSetting.Focal, -100);
        Require(m.FocalMm == 14f, $"photo : focale -100 = {m.FocalMm}, attendu 14");
        m.Adjust(PhotoSetting.Aperture, 100);
        Require(MathF.Abs(m.FNumber - 16f) < 1e-4f, $"photo : ouverture +100 = {m.FNumber}, attendu 16");
        m.Adjust(PhotoSetting.Exposure, 30);
        Require(MathF.Abs(m.ExposureEv - 3f) < 1e-4f, $"photo : exposition +30 = {m.ExposureEv}, attendu 3");

        m.RequestCapture();
        Require(m.CaptureSerial == 1, "photo : capture, numéro de série 1");
        m.Exit();
        m.Enter();
        Require(m.FocalMm == 14f, "photo : Enter garde les réglages précédents");
    }

    // Hôte : F11 entre (pause levée, FOV de 35 mm), touche 2 = 50 mm, Entrée = capture 1, Échap rétablit l'état d'avant ; en rejeu, plan de rejeu 0 pendant le mode.
    private static void VerifyHost(bool replay)
    {
        string where = replay ? "rejeu" : "conduite";
        using PauseScenarios.Rig rig = new(replay, replayCameras: replay);
        GameHost host = rig.Host;
        FrameView view = default;
        void Frames(int count) { for (int i = 0; i < count; i++) { host.UpdateControls(1d / 60d); rig.Frame(ref view); } }
        Frames(30);
        Require(!host.Loop!.IsPaused && view.Photo.Active == 0, $"photo hôte ({where}) : départ en marche, mode photo inactif");

        rig.PressNow(HostKeys.F11);
        Frames(10);
        Require(host.Loop.IsPaused, $"photo hôte ({where}) : F11, pause levée");
        Require(view.Photo.Active == 1, $"photo hôte ({where}) : F11, Photo.Active");
        Require(Near(view.Camera.FovDegrees, 37.85f), $"photo hôte ({where}) : FOV {view.Camera.FovDegrees:F2}, attendu 37,85 (35 mm)");
        Require(view.Camera.FreeActive != 0 && view.Camera.FreeFlying == 0, $"photo hôte ({where}) : caméra libre en orbite");
        Require(view.Camera.ReplayShot == 0, $"photo hôte ({where}) : ReplayShot {view.Camera.ReplayShot}, attendu 0 pendant le mode");
        if (replay) Require(view.Replay.UserPaused != 0, $"photo hôte ({where}) : replay en pause pendant le mode");

        rig.PressNow('2');
        Frames(5);
        Require(view.Photo.FocalMm == 50f && Near(view.Camera.FovDegrees, 26.99f), $"photo hôte ({where}) : touche 2, focale {view.Photo.FocalMm}, FOV {view.Camera.FovDegrees:F2}, attendu 50 mm / 26,99");
        Require(view.Photo.FocusMeters > 0f && view.Photo.NearSharpMeters > 0f, $"photo hôte ({where}) : mise au point {view.Photo.FocusMeters}, netteté {view.Photo.NearSharpMeters}");

        rig.PressNow(HostKeys.Enter);
        Frames(5);
        Require(view.Photo.CaptureSerial == 1, $"photo hôte ({where}) : Entrée, CaptureSerial {view.Photo.CaptureSerial}, attendu 1");

        rig.Press(HostKeys.Escape);
        Frames(10);
        Require(!host.Loop.IsPaused, $"photo hôte ({where}) : Échap, pause baissée");
        Require(view.Photo.Active == 0 && view.Camera.FreeActive == 0, $"photo hôte ({where}) : Échap, mode photo et caméra libre rétablis");
        if (replay) Require(view.Replay.UserPaused == 0, $"photo hôte ({where}) : Échap, replay relancé");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
