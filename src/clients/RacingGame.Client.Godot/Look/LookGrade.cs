using Godot;

namespace RacingGame.Client.Godot;

/// <summary>Étalonnage commun aux deux clients (plan 85, `content/look/grading.json`) : LUT 16³ lue de `res://Look/luts/` et posée dans `Environment.AdjustmentColorCorrection`.</summary>
internal sealed partial class LookGrade : RefCounted
{
    private static readonly string[] Names = ["diffusion", "film"];
    private readonly Texture3D?[] _luts = new Texture3D?[Names.Length];

    /// <summary>0 : sans table ; 1 Diffusion, 2 Film. Les autres réglages `adjustment_*` sont conservés.</summary>
    public void Apply(global::Godot.Environment env, int choice)
    {
        if (choice <= 0)
        {
            env.AdjustmentColorCorrection = null;
            return;
        }
        env.AdjustmentEnabled = true;
        env.AdjustmentColorCorrection = Lut(Math.Min(choice, Names.Length) - 1);
    }

    private Texture3D? Lut(int index) => _luts[index] ??= GD.Load<Texture3D>($"res://Look/luts/{Names[index]}.png");
}
