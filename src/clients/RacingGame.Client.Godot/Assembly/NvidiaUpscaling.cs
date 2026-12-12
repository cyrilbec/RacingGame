using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>DLSS, Reflex et génération d'images de l'addon `latency_upscaling` (Vulkan, Windows) ; sans lui, rien.</summary>
internal static class NvidiaUpscaling
{
    private static readonly StringName Singleton = "LatencyUpscaling";

    internal static void Apply()
    {
        if (!Engine.HasSingleton(Singleton)) return;
        GodotObject addon = Engine.GetSingleton(Singleton);

        // Valeurs 1 à 5 = DLSS_QUALITY_* de l'addon ; « Préréglage » = coupé.
        int dlss = Math.Max(RenderSettingsApply.Value(HostRenderSetting.GodotDlss), 0);
        addon.Set("dlss_enabled", dlss > 0);
        if (dlss > 0) addon.Set("dlss_quality", dlss);

        int reflex = RenderSettingsApply.Value(HostRenderSetting.GodotReflex);
        addon.Set("reflex_mode", reflex == HostRenderSettingValues.Auto ? 1 : reflex);

        // La génération n'est permise qu'au démarrage (latency_upscaling/fg/* de project.godot) ; ici elle s'allume ou non.
        int multiplier = RenderSettingsApply.Value(HostRenderSetting.GodotFrameGeneration);
        addon.Set("mfg_multiplier", multiplier > 1 ? multiplier : 0);
        addon.Set("frame_generation", multiplier > 1 ? 1 : 0);

        GD.Print($"RG_NVIDIA dlss={addon.Call("get_dlss_status")} reflex={addon.Call("get_reflex_status")} " +
                 $"fg={addon.Call("get_frame_generation_status")}");
    }
}
