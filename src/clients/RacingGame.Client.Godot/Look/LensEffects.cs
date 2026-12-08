using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Effets d'objectif (plan 85) : aberration chromatique radiale par un <c>ColorRect</c> plein écran qui lit l'écran.
/// Calque -2 : sous l'interface (calque 1) et sous <see cref="FilmFinish"/> (-1), donc le HUD n'est jamais décalé.
/// </summary>
internal sealed partial class LensEffects : CanvasLayer
{
    /// <summary>Décalage des canaux rouge et bleu (par r²) selon le choix : Coupés, Discrets, Marqués.</summary>
    private static readonly float[] Amounts = [0f, 0.0015f, 0.003f];

    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://Look/lens_effects.gdshader") };
    private readonly ColorRect _rect;

    public LensEffects()
    {
        Name = "LensEffects";
        Layer = -2;
        _rect = new ColorRect { Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore };
        _rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_rect);
        Set(0);
    }

    /// <summary>Choix 0 à 2 ; 0 cache le nœud.</summary>
    public void Set(int value)
    {
        int v = Math.Clamp(value, 0, Amounts.Length - 1);
        _material.SetShaderParameter("amount", Amounts[v]);
        _rect.Visible = v > 0;
        Visible = v > 0;
    }

    /// <summary>Décalage appliqué (0 si coupé).</summary>
    public float Amount => Visible ? (float)_material.GetShaderParameter("amount") : 0f;

    /// <summary>Pose ou règle l'effet sur la fenêtre (une seule instance, ajoutée hors de la file d'initialisation).</summary>
    internal static void Apply(Viewport viewport, int value)
    {
        LensEffects? lens = viewport.GetNodeOrNull<LensEffects>("LensEffects");
        if (lens is null)
        {
            if (value == 0) return;
            lens = new LensEffects();
            viewport.CallDeferred(Node.MethodName.AddChild, lens);
        }
        lens.Set(value);
    }
}
