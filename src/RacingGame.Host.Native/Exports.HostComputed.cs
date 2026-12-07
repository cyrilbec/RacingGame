using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_dashboard_rehearsal</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgDashboardRehearsal
{
    public uint StructSize;
    public int Page;
    public double TimeSeconds;
    public byte Active, TyrePresence;
    private short _reserved;
    public DashboardView Signals;
    public StageView Stage;
    public Vector4 TyreTemperatureC, TyrePressureBar, DiscTemperatureC, OptimalTemperatureC;

    public readonly DashboardRehearsalCommand ToCommand() => new()
    {
        Active = Active, Signals = Signals, Stage = Stage, Page = Page, TimeSeconds = TimeSeconds, TyrePresence = TyrePresence,
        TyreTemperatureC = TyreTemperatureC, TyrePressureBar = TyrePressureBar, DiscTemperatureC = DiscTemperatureC,
        OptimalTemperatureC = OptimalTemperatureC,
    };
}

/// <summary>Miroir de <c>rg_wiper_rehearsal</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgWiperRehearsal
{
    public uint StructSize;
    public byte Active, Restart, Passive, SweepFirst;
    public int Mode;
    public Vector3 Air, SpecificForce;
    public float StepSeconds;
    public int Steps;
    public float RainRateMmPerH;

    public readonly WiperRehearsalCommand ToCommand() => new()
    {
        Active = Active, Restart = Restart, Passive = Passive, SweepFirst = SweepFirst, Mode = Mode, Air = Air, SpecificForce = SpecificForce,
        StepSeconds = StepSeconds, Steps = Steps, RainRateMmPerH = RainRateMmPerH,
    };
}

/// <summary>Exports des calculs de présentation tenus par l'hôte (API 19).</summary>
internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_settle_soft_parts", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SettleSoftParts(nint handle, float* specificForce, float seconds, SoftPartsView* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (specificForce == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "force ou sortie nulle.");
            *output = host.Host.SettleSoftParts(new Vector3(specificForce[0], specificForce[1], specificForce[2]), seconds);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_rehearse_dashboard", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RehearseDashboard(nint handle, RgDashboardRehearsal* command, DashboardScreenView* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (command == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "commande ou sortie nulle.");
            if (command->StructSize != (uint)sizeof(RgDashboardRehearsal))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {command->StructSize} (attendu {sizeof(RgDashboardRehearsal)}).");
            *output = host.Host.RehearseDashboard(command->ToCommand());
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_rehearse_wipers", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RehearseWipers(nint handle, RgWiperRehearsal* command, WiperRehearsalView* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (command == null || output == null) return ExportErrors.Fail(ExportErrors.Argument, "commande ou sortie nulle.");
            if (command->StructSize != (uint)sizeof(RgWiperRehearsal))
                return ExportErrors.Fail(ExportErrors.Argument, $"struct_size {command->StructSize} (attendu {sizeof(RgWiperRehearsal)}).");
            *output = host.Host.RehearseWipers(command->ToCommand());
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_set_tire_points", CallConvs = [typeof(CallConvCdecl)])]
    internal static int SetTirePoints(nint handle, int wheel, Vector3* points, int count, TireGeometryView* output)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if ((uint)wheel > 3u) return ExportErrors.Fail(ExportErrors.Argument, $"roue {wheel} hors de 0 à 3.");
            if (count < 0 || (points == null && count > 0) || output == null) return ExportErrors.Fail(ExportErrors.Argument, "points ou sortie nuls.");
            host.Host.SetTirePoints(wheel, new ReadOnlySpan<Vector3>(points, count), out *output);
            return ExportErrors.Ok;
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_grass_chunk", CallConvs = [typeof(CallConvCdecl)])]
    internal static int GrassChunk(nint handle, int cellX, int cellZ, GrassPointView* output, int capacity)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (output == null || capacity <= 0) return ExportErrors.Fail(ExportErrors.Argument, "sortie nulle ou capacité non positive.");
            return host.Host.GrassChunk(cellX, cellZ, new Span<GrassPointView>(output, capacity));
        }
        catch (Exception e)
        {
            return ExportErrors.Fail(e);
        }
    }
}
