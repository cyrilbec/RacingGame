using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Opponent car: the package model with its four wheels, no cockpit, dashboard, mirrors, HUD or visual extension. It applies
/// <see cref="OpponentView"/> (body pose and wheels) as published by the host; nothing is computed here, nothing is allocated per frame.
/// </summary>
internal sealed partial class OpponentVehicleView : Node3D
{
    private static readonly string[] WheelNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];

    private readonly Node3D[] _hubs = new Node3D[4];
    private readonly Node3D[] _steering = new Node3D[4];
    private readonly Node3D[] _spin = new Node3D[4];
    private readonly Vector3[] _rest = new Vector3[4];
    private readonly float[] _travel = new float[4];
    private readonly float[] _radius = new float[4];
    private VehicleSurfaceMaterials? _surfaces;
    private VehicleDamageVisualizer? _damage;
    private VehicleLamps? _lamps;
    private bool _ghost;

    /// <summary>Ghost of the best lap: pale blue, 35 % opaque, unshaded, no shadow (contrat-fantome.md).</summary>
    private static StandardMaterial3D? _ghostMaterial;
    private static StandardMaterial3D GhostMaterial => _ghostMaterial ??= new StandardMaterial3D
    {
        AlbedoColor = new Color(0.6f, 0.8f, 1.0f, 0.35f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    /// <summary>Translucent copy of the player's car for the best-lap ghost: same model and wheel pose code, no surface, damage or lamps.</summary>
    internal static OpponentVehicleView CreateGhost(string packagePath, VehicleInfo vehicle) => Create(packagePath, vehicle, 0, ghost: true);

    /// <summary>Builds the view from the vehicle package; nothing is in the tree yet. Frees the node on failure.</summary>
    internal static OpponentVehicleView Create(string packagePath, VehicleInfo vehicle, int index, bool ghost = false)
    {
        PackedScene scene = VehiclePackageLoader.LoadScene(packagePath, vehicle.Visual.Model);
        OpponentVehicleView view = new() { Name = ghost ? "Ghost" : $"Opponent{index}", _ghost = ghost };
        try
        {
            view.Build(scene, vehicle, packagePath);
            return view;
        }
        catch
        {
            view.Free();
            throw;
        }
    }

    private void Build(PackedScene scene, VehicleInfo vehicle, string packagePath)
    {
        VehicleDynamicsInfo specs = vehicle.Dynamics;
        Node instance = scene.Instantiate();
        if (instance is not Node3D model)
        {
            instance.Free();
            throw new InvalidDataException("The vehicle model must have a Node3D root.");
        }
        Node3D[] wheels = new Node3D[4];
        for (int i = 0; i < 4; i++)
        {
            wheels[i] = model.GetNodeOrNull<Node3D>(WheelNames[i])!;
            if (wheels[i] is null)
            {
                model.Free();
                throw new InvalidDataException($"The vehicle model needs a Node3D named '{WheelNames[i]}' directly under its root.");
            }
        }
        Vector3 front = (wheels[0].Position + wheels[1].Position) * 0.5f;
        Vector3 rear = (wheels[2].Position + wheels[3].Position) * 0.5f;
        float frontTrack = wheels[1].Position.X - wheels[0].Position.X;
        float rearTrack = wheels[3].Position.X - wheels[2].Position.X;
        float wheelbase = rear.Z - front.Z;
        if (!front.IsFinite() || !rear.IsFinite() || !(frontTrack > 0.001f && rearTrack > 0.001f && wheelbase > 0.001f))
        {
            model.Free();
            throw new InvalidDataException("Wheel pivots must span a positive track and wheelbase, with +X right and -Z forward.");
        }

        // Same placement as VehicleView: the model's floor origin is the loaded ride height under the centre of mass.
        Vector3 axleMidpoint = new((front.X + rear.X) * 0.5f, 0f, (front.Z + rear.Z) * 0.5f);
        float axleOffset = (specs.FrontAxleOffsetMeters + specs.RearAxleOffsetMeters) * 0.5f;
        float track = (specs.FrontTrackMeters + specs.RearTrackMeters) * 0.5f;
        model.Scale = new Vector3(track / ((frontTrack + rearTrack) * 0.5f), model.Scale.Y, specs.WheelbaseMeters / wheelbase);
        model.Position = Vector3.Down * (specs.CenterOfMassHeightMeters - specs.StaticSagMeters)
            + Vector3.Right * specs.CenterOfMassLateralOffsetMeters
            + Vector3.Forward * axleOffset - axleMidpoint * model.Scale;
        AddChild(model);

        for (int i = 0; i < 4; i++)
        {
            bool isFront = i < 2;
            float side = (i & 1) == 0 ? -1f : 1f;
            float wheelTrack = isFront ? specs.FrontTrackMeters : specs.RearTrackMeters;
            float offset = isFront ? specs.FrontAxleOffsetMeters : specs.RearAxleOffsetMeters;
            float radius = isFront ? specs.FrontWheelRadiusMeters : specs.WheelRadiusMeters;
            float imported = isFront ? vehicle.Visual.ImportedFrontWheelRadiusMeters : vehicle.Visual.ImportedWheelRadiusMeters;
            _rest[i] = new Vector3(side * wheelTrack * 0.5f + specs.CenterOfMassLateralOffsetMeters,
                radius - specs.CenterOfMassHeightMeters, -offset);
            _radius[i] = radius;
            _travel[i] = isFront ? specs.SuspensionTravelFrontMeters : specs.SuspensionTravelRearMeters;
            Node3D hub = new() { Name = WheelNames[i], Position = _rest[i] };
            Node3D steering = new() { Name = "Steering" };
            Node3D spin = new() { Name = "Spin" };
            AddChild(hub);
            hub.AddChild(steering);
            steering.AddChild(spin);
            wheels[i].Reparent(spin, keepGlobalTransform: false);
            wheels[i].Position = Vector3.Zero;
            VehicleView.AlignImportedWheelAxle(wheels[i], WheelNames[i]);
            spin.Basis = Basis.Identity.Scaled(Vector3.One * (radius / imported));
            wheels[i].GetNodeOrNull<Node3D>($"{WheelNames[i]}Caliper")?.Reparent(steering);
            _hubs[i] = hub;
            _steering[i] = steering;
            _spin[i] = spin;
        }
        // The cockpit pieces of the model stay out of the opponent.
        if (model.GetNodeOrNull<Node3D>("SteeringWheel") is { } steeringWheel) steeringWheel.Visible = false;
        if (_ghost)
        {
            MakeGhost();
            return;
        }
        VehicleLivery.Apply(model, vehicle.Scene?.Liveries);
        // Surface materials once the wheels are built (rims and discs are found under the hubs).
        if (VehiclePackageLoader.SurfaceSettings(vehicle.Scene) is var (surfaceRoles, surfacePaint))
            _surfaces = VehicleSurfaceMaterials.Create(model, surfaceRoles, surfacePaint, VehiclePackageLoader.LoadAo(packagePath.GetBaseDir()),
                _hubs, (specs.FrontWheelRadiusMeters + specs.WheelRadiusMeters) * 0.5f, vehicle.Visual.Nodes?.Windshield);
        _lamps = VehicleLamps.Create(model, vehicle.Scene?.Lamps);
        // Dégâts : mêmes formes de mélange et pièces que le joueur, poids publiés par l'hôte (OpponentExtras).
        _damage = VehicleDamageVisualizer.Create(model, vehicle.Visual.DamageZoneNames);
        foreach (Node node in FindChildren("*", nameof(VisualInstance3D), owned: false))
            if (node is VisualInstance3D visual) visual.Layers = VehicleView.OpponentRenderLayer;
        if (model is VisualInstance3D root) root.Layers = VehicleView.OpponentRenderLayer;
    }

    /// <summary>One translucent material on every mesh, no shadow, no lights, hidden until the host publishes a ghost pose.</summary>
    private void MakeGhost()
    {
        foreach (Node node in FindChildren("*", "", owned: false))
        {
            if (node is MeshInstance3D mesh)
            {
                mesh.MaterialOverride = GhostMaterial;
                mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
            else if (node is Light3D light) light.Visible = false;
            if (node is VisualInstance3D visual) visual.Layers = VehicleView.OpponentRenderLayer;
        }
        Visible = false;
    }

    /// <summary>World position of the contact point of a wheel (centre minus the radius along the body's vertical axis); zero for an unknown wheel.</summary>
    internal Vector3 WheelContactPosition(int wheel)
    {
        if ((uint)wheel >= 4u || _hubs[wheel] is not { } hub) return Vector3.Zero;
        return hub.GlobalPosition - GlobalBasis.Y.Normalized() * _radius[wheel];
    }

    /// <summary>Rolling radius of a wheel in metres.</summary>
    internal float WheelRadius(int wheel) => _radius[wheel & 3];

    /// <summary>Applies the published body pose and wheels only (also the ghost of the best lap).</summary>
    internal void PresentPose(in OpponentView opponent)
    {
        System.Numerics.Vector3 position = opponent.Body.Position;
        System.Numerics.Quaternion rotation = opponent.Body.Rotation;
        GlobalTransform = new Transform3D(new Basis(new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W)),
            new Vector3(position.X, position.Y, position.Z));
        for (int i = 0; i < 4; i++)
        {
            ref readonly OpponentWheel wheel = ref opponent.Wheels[i];
            float compression = float.IsFinite(wheel.SuspensionMeters) ? Math.Clamp(wheel.SuspensionMeters, 0f, _travel[i]) : 0f;
            _hubs[i].Position = _rest[i] + Vector3.Up * compression;
            _steering[i].Quaternion = new Quaternion(Vector3.Up, float.IsFinite(wheel.SteerRad) ? wheel.SteerRad : 0f);
            // The host integrates the spin with the sign of the wheel speed; the player's view subtracts it.
            _spin[i].Rotation = new Vector3(float.IsFinite(wheel.SpinRad) ? -wheel.SpinRad : 0f, 0f, 0f);
        }
    }

    /// <summary>Applies the published pose, wheels and surface (dirt, wetness, brake dust: <c>FrameView.OpponentExtras</c>, same index).</summary>
    internal void Present(in OpponentView opponent, in OpponentExtraView extra, byte lampFlags, in SkyView sky)
    {
        PresentPose(in opponent);
        // Surface publiée par l'hôte (saleté, mouillé, poussière de frein), sans rayures ni film d'eau : la session ne les publie pas.
        // Dégâts publiés : zones écrasées, aileron et splitter arrachés, roues cassées (moyeu masqué).
        _damage?.Apply(in extra.ZoneWeight01, extra.SplitterDetached, extra.WingDetached);
        for (int i = 0; i < 4; i++) _hubs[i].Visible = (extra.BrokenWheelMask & (1 << i)) == 0;
        _surfaces?.ApplySurfaceState(extra.Spray, extra.Front, extra.Top, extra.Wet, extra.Dust, Vector4.Zero, 0f, null);
        _surfaces?.Update();
        // Feux de nuit (bit 4 du drapeau : lumière réelle, sinon lentilles et halo seuls) ; ciel en mode 0 : éteints.
        _lamps?.Present(sky.Mode != 0, lampFlags, sky.EmissiveScale, false);
    }
}
