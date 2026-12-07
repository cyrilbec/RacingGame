using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

/// <summary>Scénario « natif : » des commandes et vérifications du client (plan 79, prompt 10) : chaque export agit sur la partie.</summary>
internal static unsafe partial class NativeHostScenarios
{
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RubberProfile(float offset, float* rubber, float* marbles, float* debris, nint user)
    {
        *rubber = MathF.Abs(offset) < 2f ? 1f : .3f;
        *marbles = .5f;
        *debris = 0f;
    }

    public static void VerifyClientCommands()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var pointer = (delegate* unmanaged[Cdecl]<nint, int, float, float, int>)&Exports.NotifyPointer;
        var telemetry = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.SetTelemetryVisible;
        var dragging = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.FreeCameraDragging;
        var freeCamera = (delegate* unmanaged[Cdecl]<nint, int, float*, int, int, int, float, float, int>)&Exports.SetFreeCamera;
        var viewer = (delegate* unmanaged[Cdecl]<nint, float*, float*, float*, int>)&Exports.SetViewer;
        var replay = (delegate* unmanaged[Cdecl]<nint, int, float, int>)&Exports.ReplayCommandExport;
        var weatherBase = (delegate* unmanaged[Cdecl]<nint, float*, float*, float*, int>)&Exports.SetWeatherBase;
        var rain = (delegate* unmanaged[Cdecl]<nint, float, int>)&Exports.SetRainOverride;
        var tireShape = (delegate* unmanaged[Cdecl]<nint, int, float, float, float, float, TireShapeView*, int>)&Exports.ForceTireShape;
        var tirePoints = (delegate* unmanaged[Cdecl]<nint, int, Vector3*, int, TireGeometryView*, int>)&Exports.SetTirePoints;
        var paint = (delegate* unmanaged[Cdecl]<nint, delegate* unmanaged[Cdecl]<float, float*, float*, float*, nint, void>, nint, RgRubberFixture*, int>)&Exports.PaintRubberFixture;
        var water = (delegate* unmanaged[Cdecl]<nint, RgWaterFixture*, int>)&Exports.PublishWaterFixture;
        var present = (delegate* unmanaged[Cdecl]<nint, float*, float*, double, CameraView*, int>)&Exports.PresentFree;
        var ground = (delegate* unmanaged[Cdecl]<nint, float*, float*, int>)&Exports.GroundHeight;
        var cockpit = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, int, int>)&Exports.AdjustCockpit;
        var seat = (delegate* unmanaged[Cdecl]<nint, byte*, int>)&Exports.AdjustSeat;
        var duplicate = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, int, int>)&Exports.DuplicateProfile;
        var connected = (delegate* unmanaged[Cdecl]<nint, byte*, int, int>)&Exports.SetSimulatedConnected;
        var axis = (delegate* unmanaged[Cdecl]<nint, byte*, int, float, int>)&Exports.SetSimulatedAxis;
        var button = (delegate* unmanaged[Cdecl]<nint, byte*, int, int, int>)&Exports.SetSimulatedButton;
        Require(sizeof(RgRubberFixture) == 40 && sizeof(RgHostOptions) == 112, $"tailles {sizeof(RgRubberFixture)} et {sizeof(RgHostOptions)} (attendu 40 et 112)");

        byte* text = stackalloc byte[512];
        float* axes = stackalloc float[3] { 0f, 0f, 0f };
        float* four = stackalloc float[4] { 1f, 1f, 1f, 1f };
        foreach (byte simulated in new byte[] { 0, 1 })
        {
            using UserScope scope = new();
            using Utf8 s = new();
            RgHostOptions o = Make(s, clientRoot, scope.Sub("user"), VehicleId, StageId, engine: 0);
            o.SimulatedControls = simulated;
            using NativePace pace = new();
            int code;
            nint handle;
            using (pace.Inject()) code = CreateHost(&o, out handle);
            FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
            try
            {
                Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
                if (simulated == 0)
                {
                    Require(connected(handle, s.Of("pedals"), 1) == -2 && axis(handle, s.Of("pedals"), 0, 1f) == -2 && button(handle, s.Of("rim"), 0, 1) == -2,
                        "périphériques simulés sans simulated_controls : -2 attendu");
                    continue;
                }
                // Fixtures publiées à t = 0 : avant le démarrage, comme les vérifications Godot.
                RgRubberFixture rubber = default;
                Require(paint(handle, &RubberProfile, 0, &rubber) == 1, $"rg_host_paint_rubber_fixture : {LastError()}");
                Require(rubber.PixelBytes == rubber.Width * rubber.Height * 3 && rubber.Pixels != null
                    && new ReadOnlySpan<byte>(rubber.Pixels, rubber.PixelBytes).ContainsAnyExcept((byte)0), "texture de gomme vide");
                RgWaterFixture wet = default;
                int published = water(handle, &wet);
                Require(published == 0 || (published == 1 && wet.PixelBytes == wet.Width * wet.Height && wet.Pixels != null), $"rg_host_publish_water_fixture : {published}");

                Require(start(handle) == 0, "rg_host_start");
                NativeHost host = HostOf(handle);
                pace.Attach(host);
                void Frames(int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        Require(tick(handle, PariteFrame, view) == 0, "rg_host_tick");
                        pace.Advance(PariteFrame);
                    }
                }
                void Ok(int result, string name) => Require(result == 0, $"{name} : {result} {LastError()}");

                Ok(connected(handle, s.Of("pedals"), 0), "rg_host_set_simulated_connected");
                Ok(connected(handle, s.Of("pedals"), 1), "rg_host_set_simulated_connected");
                Ok(axis(handle, s.Of("pedals"), 0, 30000f), "rg_host_set_simulated_axis");
                Ok(button(handle, s.Of("rim"), 0, 1), "rg_host_set_simulated_button");
                Require(connected(handle, null, 1) == -1, "fixture nulle : -1 attendu");
                Frames(10);

                Ok(telemetry(handle, 1), "rg_host_set_telemetry_visible");
                Ok(freeCamera(handle, 0, axes, 0, 0, (int)FreeCameraOp.ToggleFree, 0f, 0f), "rg_host_set_free_camera");
                Require(host.Host.Commands.CameraState.FreeActive != 0, "caméra libre non activée");
                Require(freeCamera(handle, 0, axes, 0, 0, 99, 0f, 0f) == -1, "opération inconnue : -1 attendu");
                Require(dragging(handle) == 0, "glisser avant le clic");
                Ok(pointer(handle, (int)HostPointerEvent.SecondaryDown, 0f, 0f), "rg_host_notify_pointer");
                Frames(2);
                Require(dragging(handle) == 1, "glisser après le clic droit : 1 attendu");
                Vector3 position = view->Body.Position;
                Quaternion rotation = Quaternion.Identity;
                CameraView camera = default;
                Ok(present(handle, (float*)&position, (float*)&rotation, PariteFrame, &camera), "rg_host_present_free");
                Require(camera.FreeActive != 0 && camera.FovDegrees > 0f, "pose de caméra libre vide");
                float height = float.NaN;
                Ok(ground(handle, (float*)&position, &height), "rg_host_ground_height");
                Require(float.IsFinite(height), $"hauteur du sol {height}");
                Ok(viewer(handle, (float*)&position, (float*)&position, (float*)&position), "rg_host_set_viewer");
                Ok(replay(handle, (int)ReplayCommandKind.TogglePause, 0f), "rg_host_replay_command");
                Require(replay(handle, 99, 0f) == -1, "commande de rejeu inconnue : -1 attendu");
                Ok(weatherBase(handle, four, four, four), "rg_host_set_weather_base");
                Ok(rain(handle, 1f), "rg_host_set_rain_override");
                Frames(2);

                Vector3[] points = FrontiereClientScenarios.TirePoints(.3475f, .22f, .15f);
                TireGeometryView geometry = default;
                fixed (Vector3* data = points) Ok(tirePoints(handle, 0, data, points.Length, &geometry), "rg_host_set_tire_points");
                Frames(2);
                TireShapeView shape = default;
                Ok(tireShape(handle, 0, .02f, 0f, 0f, 0f, &shape), "rg_host_force_tire_shape");
                Require(shape.Enabled == 1, "forme forcée sans déformation");
                Require(tireShape(handle, 4, 0f, 0f, 0f, 0f, &shape) == -1, "roue 4 : -1 attendu");

                Ok(cockpit(handle, s.Of("TcIncrease"), text, 512), "rg_host_adjust_cockpit");
                Require(cockpit(handle, s.Of("Inconnue"), text, 512) == -1, "action inconnue : -1 attendu");
                Require(cockpit(handle, s.Of("TcIncrease"), text, 8) == -1, "tampon trop court : -1 attendu");
                Ok(seat(handle, s.Of("SeatForward")), "rg_host_adjust_seat");
                Ok(duplicate(handle, s.Of("Copie de vérification"), text, 512), "rg_host_duplicate_profile");
                Require((Str(text) ?? "").Length == 0, $"copie de profil refusée : {Str(text)}");
                Console.WriteLine($"    commandes du client : caméra libre, glisser, sol {height:F2} m, gomme {rubber.Width} x {rubber.Height}, eau {published}, cockpit, profil et périphériques simulés");
            }
            finally
            {
                DestroyHost(handle);
                NativeMemory.Free(view);
            }
        }
    }
}
