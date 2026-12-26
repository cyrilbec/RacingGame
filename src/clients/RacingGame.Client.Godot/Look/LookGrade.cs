using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Étalonnage commun aux deux clients (plan 85, `content/look/grading.json`) : LUT 16³ lue de `res://Look/luts/` et posée dans `Environment.AdjustmentColorCorrection`.
/// Les réglages de tons du circuit (<see cref="StageLook.ToneShift"/>) s'appliquent avant la table, dans une LUT composée ; neutres, la table commune est posée telle quelle.
/// </summary>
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
        int index = Math.Min(choice, Names.Length) - 1;
        ColorGrade.Parameters shift = StageLook.ToneShift();
        env.AdjustmentColorCorrection = shift == ColorGrade.Neutral ? Lut(index) : Composed(index, shift);
    }

    private Texture3D? Lut(int index) => _luts[index] ??= GD.Load<Texture3D>($"res://Look/luts/{Names[index]}.png");

    private (int Index, ColorGrade.Parameters Shift, Texture3D? Lut) _composed;

    private Texture3D? Composed(int index, in ColorGrade.Parameters shift)
    {
        if (_composed.Lut is null || _composed.Index != index || _composed.Shift != shift)
            _composed = (index, shift, Lut(index) is { } shared ? ColorGrade.Compose(shift, shared) : null);
        return _composed.Lut;
    }
}
