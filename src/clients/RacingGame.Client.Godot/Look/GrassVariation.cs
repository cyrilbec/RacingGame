using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Look;

/// <summary>Variation de l'herbe (plan 86, <see cref="HostRenderSetting.GrassVariation"/>) : pose l'uniforme <c>grass_varied</c> de GrassBlades.gdshader. `Auto` : variée dès Moyen.</summary>
internal static class GrassVariation
{
    internal const string Uniform = "grass_varied";

    /// <summary>1 variée, 0 uniforme.</summary>
    internal static float Amount()
    {
        int v = RenderSettingsApply.Value(HostRenderSetting.GrassVariation);
        return v == HostRenderSettingValues.Auto ? (RenderQualitySettings.Current >= RenderQuality.Moyen ? 1f : 0f) : (v > 0 ? 1f : 0f);
    }

    internal static void Apply(ShaderMaterial material) => material.SetShaderParameter(Uniform, Amount());
}
