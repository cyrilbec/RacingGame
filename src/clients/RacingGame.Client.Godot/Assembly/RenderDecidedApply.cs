using Godot;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>Accès GDScript à <see cref="RenderSettingsApply.ApplyDecided"/> (contrôle verify_render_look).</summary>
internal sealed partial class RenderDecidedApply : RefCounted
{
    public void Apply(Viewport viewport, DirectionalLight3D sun, int scale, int upscaler, int maxFps, int cascades, int distance, bool applyFrameLimit)
        => RenderSettingsApply.ApplyDecided(viewport, sun, scale, upscaler, maxFps, cascades, distance, applyFrameLimit);
}
