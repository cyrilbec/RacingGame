using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Shows the damage published in <c>FrameView.Damage</c>: blend shapes <c>dmg_&lt;zone&gt;</c> weighted by
/// <c>Damage.ZoneWeight01</c> (computed by the host), and hidden <c>dmg_splitter</c> / <c>dmg_wing</c> parts. No simulation rule lives here.
/// </summary>
internal sealed class VehicleDamageVisualizer : IVehicleVisualExtension
{
    private readonly record struct Shape(MeshInstance3D Mesh, int Index, int Zone);

    private readonly Shape[] _shapes;
    private readonly Node3D? _splitter, _wing;

    private VehicleDamageVisualizer(Shape[] shapes, Node3D? splitter, Node3D? wing)
    {
        _shapes = shapes;
        _splitter = splitter;
        _wing = wing;
    }

    /// <summary>Null when the model has neither a <c>dmg_*</c> blend shape nor a <c>dmg_*</c> part.</summary>
    public static VehicleDamageVisualizer? Create(Node3D model, IReadOnlyList<string> zoneNames)
    {
        List<Shape> shapes = [];
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: not null } mesh) continue;
            for (int z = 0; z < zoneNames.Count; z++)
            {
                int index = mesh.FindBlendShapeByName("dmg_" + zoneNames[z]);
                if (index >= 0) shapes.Add(new Shape(mesh, index, z));
            }
        }
        Node3D? splitter = model.FindChild("dmg_splitter", true, false) as Node3D;
        Node3D? wing = model.FindChild("dmg_wing", true, false) as Node3D;
        if (shapes.Count == 0 && splitter is null && wing is null) return null;
        return new VehicleDamageVisualizer([.. shapes], splitter, wing);
    }

    public void Present(in VehiclePresentContext context)
    {
        ref readonly DamageView damage = ref context.View.Damage;
        Apply(in damage.ZoneWeight01, damage.SplitterDetached, damage.WingDetached);
    }

    /// <summary>Poids de zone et pièces arrachées publiés (joueur : <c>Damage</c> ; adversaire : <c>OpponentExtras[i]</c>).</summary>
    internal void Apply(in DamageWeights10 weights, byte splitterDetached, byte wingDetached)
    {
        foreach (Shape shape in _shapes)
            shape.Mesh.SetBlendShapeValue(shape.Index, weights[shape.Zone]);
        if (_splitter is not null) _splitter.Visible = splitterDetached == 0;
        if (_wing is not null) _wing.Visible = wingDetached == 0;
    }

    public void Reset()
    {
        foreach (Shape shape in _shapes) shape.Mesh.SetBlendShapeValue(shape.Index, 0f);
        if (_splitter is not null) _splitter.Visible = true;
        if (_wing is not null) _wing.Visible = true;
    }
}
