using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_rubber_fixture</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgRubberFixture
{
    public int StationCells, LateralCells;
    public float HalfWidthMeters;
    public int Width, Height, Version, HasDebris, PixelBytes;
    public byte* Pixels;
}

/// <summary>Miroir de <c>rg_water_fixture</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgWaterFixture
{
    public float CloudCover01, Intensity, OffRoadDepthMeters;
    public int Width, Height, Version;
    public float DeepestStationMeters, DeepestOffsetMeters;
    public int DeepestR8, PixelBytes;
    public byte* Pixels;
    public WeatherLookView Look;
}

/// <summary>Exports des commandes du client et de ses vérifications (API 19) : chacun relaie un membre du contrat.</summary>
internal static unsafe partial class Exports
{
    private const int TextCapacity = 512;

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_telemetry_visible", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetTelemetryVisible(nint handle, int visible)
    {
        try
        {
            Resolve(handle).Host.Commands.SetTelemetryVisible(visible != 0);
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_free_camera_dragging", CallConvs = [typeof(CallConvCdecl)])]
    internal static int FreeCameraDragging(nint handle)
    {
        try { return Resolve(handle).Host.Commands.FreeCameraDragging ? 1 : 0; }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_free_camera", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetFreeCamera(nint handle, int fly, float* flyAxes, int fast, int slow, int op, float a, float b)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (flyAxes == null) return ExportErrors.Fail(ExportErrors.Argument, "fly_axes nul.");
            if (!Enum.IsDefined((FreeCameraOp)op)) return ExportErrors.Fail(ExportErrors.Argument, $"op {op} inconnue.");
            host.Host.Commands.SetFreeCamera(new FreeCameraCommand(fly != 0, Vector(flyAxes), fast != 0, slow != 0, (FreeCameraOp)op, a, b));
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_viewer", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetViewer(nint handle, float* position, float* forward, float* up)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (position == null || forward == null || up == null) return ExportErrors.Fail(ExportErrors.Argument, "vecteur nul.");
            host.Host.Commands.SetViewer(new ViewerCommand(Vector(position), Vector(forward), Vector(up)));
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_replay_command", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ReplayCommandExport(nint handle, int kind, float value)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (!Enum.IsDefined((ReplayCommandKind)kind)) return ExportErrors.Fail(ExportErrors.Argument, $"kind {kind} inconnu.");
            host.Host.Commands.Replay(new ReplayCommand((ReplayCommandKind)kind, value));
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_weather_base", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetWeatherBase(nint handle, float* energies, float* ambientColor, float* fogColor)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (energies == null || ambientColor == null || fogColor == null) return ExportErrors.Fail(ExportErrors.Argument, "valeurs nulles.");
            host.Host.SetWeatherBase(new WeatherBaseCommand(energies[0], energies[1], energies[2], energies[3],
                *(Vector4*)ambientColor, *(Vector4*)fogColor));
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_rain_override", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetRainOverride(nint handle, float intensity01)
    {
        try
        {
            Resolve(handle).Host.SetRainOverride(intensity01);
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_force_tire_shape", CallConvs = [typeof(CallConvCdecl)])]
    internal static int ForceTireShape(nint handle, int wheel, float radial, float lateral, float longitudinal, float inclinationRad, TireShapeView* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if ((uint)wheel > 3u) return ExportErrors.Fail(ExportErrors.Argument, $"roue {wheel} hors de 0 à 3.");
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            *output = host.Host.ForceTireShape(wheel, radial, lateral, longitudinal, inclinationRad);
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_paint_rubber_fixture", CallConvs = [typeof(CallConvCdecl)])]
    internal static int PaintRubberFixture(nint handle, delegate* unmanaged[Cdecl]<float, float*, float*, float*, nint, void> profile, nint user,
        RgRubberFixture* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (profile == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "profil ou sortie nuls.");
            *output = default;
            return host.PaintRubberFixture(offset =>
            {
                float rubber = 0f, marbles = 0f, debris = 0f;
                profile(offset, &rubber, &marbles, &debris, user);
                return new RubberSample(rubber, marbles, debris);
            }, output) ? 1 : 0;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_publish_water_fixture", CallConvs = [typeof(CallConvCdecl)])]
    internal static int PublishWaterFixture(nint handle, RgWaterFixture* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle.");
            *output = default;
            return host.PublishWaterFixture(output) ? 1 : 0;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_present_free", CallConvs = [typeof(CallConvCdecl)])]
    internal static int PresentFree(nint handle, float* carPosition, float* carRotation, double delta, CameraView* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (carPosition == null || carRotation == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "pose ou sortie nulle.");
            *output = host.Host.Commands.PresentFree(Vector(carPosition), *(Quaternion*)carRotation, delta);
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_ground_height", CallConvs = [typeof(CallConvCdecl)])]
    internal static int GroundHeight(nint handle, float* position, float* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (position == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "position ou sortie nulle.");
            *output = host.Host.Commands.GroundHeight(Vector(position));
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_adjust_cockpit", CallConvs = [typeof(CallConvCdecl)])]
    internal static int AdjustCockpit(nint handle, byte* action, byte* refusal, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            // Capacité vérifiée avant l'action : un refus de tampon ne laisse pas la voiture réglée.
            if (action == null || refusal == null || capacity < TextCapacity) return ExportErrors.Fail(ExportErrors.Argument, "action ou tampon invalide.");
            return CopyText(host.Host.AdjustCockpitNamed(Text(action)), refusal, capacity);
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_adjust_seat", CallConvs = [typeof(CallConvCdecl)])]
    internal static int AdjustSeat(nint handle, byte* action)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (action == null) return ExportErrors.Fail(ExportErrors.Argument, "action nulle.");
            host.Host.AdjustSeatNamed(Text(action));
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_duplicate_profile", CallConvs = [typeof(CallConvCdecl)])]
    internal static int DuplicateProfile(nint handle, byte* name, byte* error, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (name == null || error == null || capacity < TextCapacity) return ExportErrors.Fail(ExportErrors.Argument, "nom ou tampon invalide.");
            return CopyText(host.Host.DuplicateActiveProfileNamed(Text(name)) ?? "", error, capacity);
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_simulated_connected", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetSimulatedConnected(nint handle, byte* fixture, int connected)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (fixture == null) return ExportErrors.Fail(ExportErrors.Argument, "fixture nulle.");
            host.Host.SetSimulatedConnected(Text(fixture), connected != 0);
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_simulated_axis", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetSimulatedAxis(nint handle, byte* fixture, int code, float value)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (fixture == null) return ExportErrors.Fail(ExportErrors.Argument, "fixture nulle.");
            host.Host.SetSimulatedAxis(Text(fixture), code, value);
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_simulated_button", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetSimulatedButton(nint handle, byte* fixture, int code, int down)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (fixture == null) return ExportErrors.Fail(ExportErrors.Argument, "fixture nulle.");
            host.Host.SetSimulatedButton(Text(fixture), code, down != 0);
            return ExportErrors.Ok;
        }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    private static Vector3 Vector(float* values) => new(values[0], values[1], values[2]);

    private static string Text(byte* text) => Marshal.PtrToStringUTF8((nint)text)!;

    private static int CopyText(string text, byte* buffer, int capacity) =>
        TryCopy(text, buffer, capacity) ? ExportErrors.Ok : ExportErrors.Fail(ExportErrors.Argument, "capacité insuffisante.");
}
