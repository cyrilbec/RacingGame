using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Vehicle;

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
    private VehicleSurfaceMaterials? _surfaces;
    private readonly float[] _lastSpin = new float[4];
    private ulong _lastTicks;

    /// <summary>Builds the view from the vehicle package; nothing is in the tree yet. Frees the node on failure.</summary>
    internal static OpponentVehicleView Create(string packagePath, VehicleInfo vehicle, int index)
    {
        PackedScene scene = VehiclePackageLoader.LoadScene(packagePath, vehicle.Visual.Model);
        OpponentVehicleView view = new() { Name = $"Opponent{index}" };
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
            _travel[i] = isFront ? specs.SuspensionTravelFrontMeters : specs.SuspensionTravelRearMeters;
            Node3D hub = new() { Name = WheelNames[i], Position = _rest[i] };
            Node3D steering = new() { Name = "Steering" };
            Node3D spin = new() { Name = "Spin", Scale = Vector3.One * (radius / imported) };
            AddChild(hub);
            hub.AddChild(steering);
            steering.AddChild(spin);
            wheels[i].Reparent(spin, keepGlobalTransform: false);
            wheels[i].Position = Vector3.Zero;
            wheels[i].GetNodeOrNull<Node3D>($"{WheelNames[i]}Caliper")?.Reparent(steering);
            _hubs[i] = hub;
            _steering[i] = steering;
            _spin[i] = spin;
        }
        // The cockpit pieces of the model stay out of the opponent.
        if (model.GetNodeOrNull<Node3D>("SteeringWheel") is { } steeringWheel) steeringWheel.Visible = false;
        // Surface materials once the wheels are built (rims and discs are found under the hubs, the blur discs join the wheel groups).
        if (VehiclePackageLoader.ReadSurfaceSettings(packagePath) is var (surfaceRoles, surfacePaint))
            _surfaces = VehicleSurfaceMaterials.Create(model, surfaceRoles, surfacePaint, VehiclePackageLoader.LoadAo(packagePath),
                _hubs, (specs.FrontWheelRadiusMeters + specs.WheelRadiusMeters) * 0.5f, vehicle.Visual.Nodes?.Windshield);
        foreach (Node node in FindChildren("*", nameof(VisualInstance3D), owned: false))
            if (node is VisualInstance3D visual) visual.Layers = VehicleView.OpponentRenderLayer;
        if (model is VisualInstance3D root) root.Layers = VehicleView.OpponentRenderLayer;
    }

    /// <summary>Applies the published pose and wheels.</summary>
    internal void Present(in OpponentView opponent)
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
        if (_surfaces is not null)
        {
            // Angular speed from the spin published by the host (wrapped to one turn): shortest signed step over the elapsed time.
            ulong now = Time.GetTicksUsec();
            float dt = _lastTicks == 0 ? 0f : (now - _lastTicks) * 1e-6f;
            _lastTicks = now;
            for (int i = 0; i < 4; i++)
            {
                float spin = opponent.Wheels[i].SpinRad;
                if (dt > 1e-4f && float.IsFinite(spin))
                    _surfaces.SetWheelSpin(i, Mathf.Wrap(spin - _lastSpin[i], -Mathf.Pi, Mathf.Pi) / dt);
                _lastSpin[i] = float.IsFinite(spin) ? spin : 0f;
            }
        }
        _surfaces?.Update();
    }
}
