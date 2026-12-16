using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host.Native;

/// <summary>Exports des réglages de rendu choisis dans le launcher.</summary>
internal static unsafe partial class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "rg_host_render_quality", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RenderQuality(nint handle)
    {
        try { return (int)Resolve(handle).Host.Render.RenderQuality; }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_render_effects", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RenderEffects(nint handle)
    {
        try { return Resolve(handle).Host.Render.RenderEffects; }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }

    // -1 = suivre le préréglage, donc toute erreur rend -2.
    [UnmanagedCallersOnly(EntryPoint = "rg_host_render_setting", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RenderSetting(nint handle, int setting)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (!Enum.IsDefined((HostRenderSetting)setting)) return ExportErrors.Fail(ExportErrors.State, "réglage de rendu inconnu.");
            return host.Host.Render.RenderSetting((HostRenderSetting)setting);
        }
        catch (Exception e)
        {
            ExportErrors.Fail(e);
            return ExportErrors.State;
        }
    }

    // Valeur décidée par l'hôte (choix, sinon préréglage) ; -1 si l'hôte ne décide pas ce réglage, donc toute erreur rend -2.
    [UnmanagedCallersOnly(EntryPoint = "rg_host_render_setting_effective", CallConvs = [typeof(CallConvCdecl)])]
    internal static int RenderSettingEffective(nint handle, int setting)
    {
        try
        {
            NativeHost host = Resolve(handle);
            if (!Enum.IsDefined((HostRenderSetting)setting)) return ExportErrors.Fail(ExportErrors.State, "réglage de rendu inconnu.");
            return host.Host.Render.EffectiveRenderSetting((HostRenderSetting)setting);
        }
        catch (Exception e)
        {
            ExportErrors.Fail(e);
            return ExportErrors.State;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "rg_host_display_mode", CallConvs = [typeof(CallConvCdecl)])]
    internal static int DisplayMode(nint handle)
    {
        try { return (int)Resolve(handle).Host.Render.DisplayMode; }
        catch (Exception e) { return ExportErrors.Fail(e); }
    }
}
