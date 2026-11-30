using Godot;
using RacingGame.Physics.Contracts;

namespace RacingGame.Client.Vehicle;

/// <summary>
/// Shows the damage published in <c>VehiclePresentation.Damage</c> (plan 14): blend shapes <c>dmg_&lt;zone&gt;</c> weighted by
/// crush / maxCrush, and hidden <c>dmg_splitter</c> / <c>dmg_wing</c> parts. No simulation rule lives here.
/// </summary>
internal sealed class VehicleDamageVisualizer : IVehicleVisualExtension
{
    private readonly record struct Shape(MeshInstance3D Mesh, int Index, DamageZone Zone);

    private readonly Shape[] _shapes;
    private readonly float[] _maxCrush = new float[DamageZoneValues.Length];
    private readonly Node3D? _splitter, _wing;

    private VehicleDamageVisualizer(Shape[] shapes, IReadOnlyList<float> maxCrushMeters, Node3D? splitter, Node3D? wing)
    {
        _shapes = shapes;
        _splitter = splitter;
        _wing = wing;
        for (int z = 0; z < _maxCrush.Length; z++)
            _maxCrush[z] = MathF.Max(maxCrushMeters[z], 1e-4f);
    }

    /// <summary>Null when the model has neither a <c>dmg_*</c> blend shape nor a <c>dmg_*</c> part.</summary>
    public static VehicleDamageVisualizer? Create(Node3D model, IReadOnlyList<float> maxCrushMeters)
    {
        List<Shape> shapes = [];
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: not null } mesh) continue;
            for (int z = 0; z < DamageZoneValues.Length; z++)
            {
                int index = mesh.FindBlendShapeByName("dmg_" + DamageSpecs.ZoneName((DamageZone)z));
                if (index >= 0) shapes.Add(new Shape(mesh, index, (DamageZone)z));
            }
        }
        Node3D? splitter = model.FindChild("dmg_splitter", true, false) as Node3D;
        Node3D? wing = model.FindChild("dmg_wing", true, false) as Node3D;
        if (shapes.Count == 0 && splitter is null && wing is null) return null;
        return new VehicleDamageVisualizer([.. shapes], maxCrushMeters, splitter, wing);
    }

    public void Present(in VehiclePresentContext context)
    {
        DamageState? damage = context.Frame.Presentation.Damage;
        if (damage is not { } state)
        {
            Reset();
            return;
        }
        foreach (Shape shape in _shapes)
            shape.Mesh.SetBlendShapeValue(shape.Index, Math.Clamp(state.CrushMeters[(int)shape.Zone] / _maxCrush[(int)shape.Zone], 0f, 1f));
        if (_splitter is not null) _splitter.Visible = !state.SplitterDetached;
        if (_wing is not null) _wing.Visible = !state.WingDetached;
    }

    public void Reset()
    {
        foreach (Shape shape in _shapes) shape.Mesh.SetBlendShapeValue(shape.Index, 0f);
        if (_splitter is not null) _splitter.Visible = true;
        if (_wing is not null) _wing.Visible = true;
    }
}
