using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Crée l'effet de compositeur qui relaie le rappel de rendu vers un effet C# (RenderCallbackRelay.gd) : le rappel natif reçoit des objets
/// neufs à chaque image (RenderDataRD, RenderSceneDataRD), que la liaison C# envelopperait à chaque image ; le relais ne transmet que des valeurs.
/// L'effet C# ne garde pas le relais (pas de cycle de références) : seul le compositeur le tient.
/// </summary>
internal static class RenderCallbackRelay
{
    private const string ScriptPath = "res://Gameplay/Post/RenderCallbackRelay.gd";
    private static readonly StringName TargetName = "target";

    /// <summary>Relais appelé au passage PostTransparent, qui appelle <c>Render</c> de <paramref name="target"/>.</summary>
    internal static CompositorEffect Create(RefCounted target)
    {
        CompositorEffect effect = (CompositorEffect)GD.Load<GDScript>(ScriptPath).New().AsGodotObject();
        effect.EffectCallbackType = CompositorEffect.EffectCallbackTypeEnum.PostTransparent;
        effect.Set(TargetName, target);
        return effect;
    }
}
