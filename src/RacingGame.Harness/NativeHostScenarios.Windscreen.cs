using RacingGame.Physics;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

public static unsafe partial class NativeHostScenarios
{
    /// <summary>
    /// Pare-brise d'un client natif (API C version 7) : sans <c>rg_host_set_windscreen</c>, aucune eau ; avec (bloc écrit aux décalages de
    /// rg_host.h) sous la pluie, <c>rg_host_windscreen_water</c> publie des gouttes dans le rectangle de la vitre et son film. Refus : -1.
    /// </summary>
    public static void VerifyWindscreen()
    {
        const int FrameSize = 100, WaterSize = 56, BladeStride = 20;
        const float Width = 1.4f, Height = .8f;
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var setWindscreen = (delegate* unmanaged[Cdecl]<nint, RgWindscreenFrame*, int>)&Exports.SetWindscreen;
        var water = (delegate* unmanaged[Cdecl]<nint, RgWindscreenWater*, int>)&Exports.WindscreenWater;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        string requestPath = Path.Combine(scope.Sub("req"), "demande.json");
        new SessionRequest
        {
            VehicleId = VehicleId, StageId = StageId,
            Conditions = new HostConditions(HostWeatherPreset.Constant, 30f, 0, 1d, HostInitialWater.Soaked, null),
        }.Save(requestPath);
        RgHostOptions o = Make(s, clientRoot, scope.Sub("user"), null, null);
        o.SessionPath = s.Of(requestPath);
        using NativePace pace = new();
        int code;
        nint handle;
        using (pace.Inject()) code = CreateHost(&o, out handle);
        FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        byte* block = (byte*)NativeMemory.AllocZeroed(FrameSize);
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(sizeof(RgWindscreenFrame) == FrameSize && sizeof(RgWindscreenWater) == WaterSize && sizeof(WindscreenDropView) == 12,
                $"tailles : {sizeof(RgWindscreenFrame)} ({FrameSize}), {sizeof(RgWindscreenWater)} ({WaterSize}), {sizeof(WindscreenDropView)} (12)");
            int declared = Exports.Resolve(handle).Host.Info.Vehicle.Visual.Wipers?.Blades.Count ?? 0;
            Require(declared > 0, "visual.wipers absent");
            RgWindscreenFrame* frame = (RgWindscreenFrame*)block;
            void Fill()
            {
                new Span<byte>(block, FrameSize).Clear();
                *(uint*)block = FrameSize;
                *(int*)(block + 4) = declared;
                *(float*)(block + 8) = Width;
                *(float*)(block + 12) = Height;
                *(float*)(block + 16) = .55f;
                for (int i = 0; i < declared; i++)
                {
                    float* blade = (float*)(block + 20 + i * BladeStride);
                    blade[0] = .45f + .6f * i; blade[1] = .02f;
                    blade[2] = 1f; blade[3] = 0f;
                    blade[4] = 1f;
                }
            }
            RgWindscreenWater state = new() { StructSize = WaterSize };
            Require(start(handle) == 0, $"rg_host_start : {LastError()}");
            pace.Attach(HostOf(handle));
            Require(water(handle, &state) == 0 && state.Wet == 0 && state.DropCount == 0 && state.Drops == null && state.FilmMicrometers == null,
                $"sans pare-brise : wet {state.Wet}, {state.DropCount} gouttes");
            Fill(); *(uint*)block = FrameSize - 4;
            Require(setWindscreen(handle, frame) == -1, "struct_size 96 : -1 attendu");
            Fill(); *(int*)(block + 4) = declared + 1;
            Require(setWindscreen(handle, frame) == -1, "blade_count en trop : -1 attendu");
            Fill(); *(float*)(block + 8) = 0f;
            Require(setWindscreen(handle, frame) == -1, "largeur nulle : -1 attendu");
            Fill(); *(float*)(block + 20) = float.NaN;
            Require(setWindscreen(handle, frame) == -1, "pivot non fini : -1 attendu");
            Fill(); *(float*)(block + 36) = 0f;
            Require(setWindscreen(handle, frame) == -1, "sens nul : -1 attendu");
            Require(setWindscreen(handle, null) == -1 && setWindscreen(0, frame) == -1 && water(handle, null) == -1, "bloc ou poignée nuls : -1 attendu");
            Fill();
            Require(setWindscreen(handle, frame) == 0, $"rg_host_set_windscreen : {LastError()}");

            for (int image = 0; image < 150; image++)   // 2,5 s de temps virtuel
            {
                Require(tick(handle, 1d / 60d, view) == 0, "rg_host_tick");
                pace.Advance(1d / 60d);
            }
            state = new() { StructSize = WaterSize };
            Require(water(handle, &state) == 0, $"rg_host_windscreen_water : {LastError()}");
            Require(state.Wet == 1 && state.DropCount > 0 && state.DropCount <= 4096 && state.FilmCellsX == 128 && state.FilmCellsY == 64,
                $"sous la pluie ({view->Weather.RainRateMmPerHour:F1} mm/h) : wet {state.Wet}, {state.DropCount} gouttes, film {state.FilmCellsX}x{state.FilmCellsY}");
            float film = 0f;
            for (int i = 0; i < state.FilmCellsX * state.FilmCellsY; i++) film = Math.Max(film, state.FilmMicrometers[i]);
            float largest = 0f;
            for (int i = 0; i < state.DropCount; i++)
            {
                WindscreenDropView drop = state.Drops[i];
                Require(drop.X >= 0f && drop.X <= Width && drop.Y >= 0f && drop.Y <= Height && drop.RadiusMeters is > 0f and < .03f,
                    $"goutte {i} hors de la vitre : ({drop.X}, {drop.Y}), rayon {drop.RadiusMeters}");
                largest = Math.Max(largest, drop.RadiusMeters);
            }
            Console.WriteLine($"    pare-brise natif : {view->Weather.RainRateMmPerHour:F1} mm/h, {state.DropCount} gouttes (rayon max {largest * 1000f:F1} mm), " +
                $"film max {film:F1} µm ; sans description aucune eau, refus -1 vérifiés");
        }
        finally
        {
            pace.Dispose();
            DestroyHost(handle);
            NativeMemory.Free(view);
            NativeMemory.Free(block);
        }
    }
}
