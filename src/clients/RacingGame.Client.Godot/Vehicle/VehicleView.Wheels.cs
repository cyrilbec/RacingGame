using Godot;
using RacingGame.Host;
using RacingGame.Host.Presentation;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Wheels, tire deformation, centre of mass and exterior lights of the view.</summary>
public partial class VehicleView
{
    /// <summary>Verification API for tools/godot/verify_tire_deformation.gd: number of tire meshes drawn with the deformation shader.</summary>
    public int TireDeformationMeshCount() => _tireDeformation?.ShadedMeshCount ?? 0;

    /// <summary>Verification API: tire geometry measured on the mesh (metres): x = outer radius, y = rim radius, z = half width; zero when the wheel is not deformed.</summary>
    public Vector3 TireDeformationGeometry(int wheel) =>
        _tireDeformation?.GeometryOf(wheel) is { } geometry ? new Vector3(geometry.OuterRadius, geometry.RimRadius, geometry.HalfWidth) : Vector3.Zero;

    /// <summary>Verification API: shape the HUD draws for this wheel (x radial, y lateral, z longitudinal in metres, w inclination in rad); zero when the wheel is not deformed.</summary>
    public Vector4 TireHudShape(int wheel)
    {
        if ((uint)wheel >= WheelNames.Length || _tireDeformation is null) return Vector4.Zero;
        TireShapeView shape = _tireDeformation.ShapeOf(wheel);
        return new Vector4(shape.Radial, shape.Lateral, shape.Longitudinal, shape.GroundInclinationRad);
    }

    /// <summary>Verification API: rebuilds the tire deformation as if <c>visual.tireDeformation.enabled</c> had this value (off restores the original materials); false without a <c>tireDeformation</c> block.</summary>
    public bool RebuildTireDeformation(bool enabled)
    {
        if (_tireDeformation is null) return false;
        _tireDeformation.SetEnabled(enabled);
        return true;
    }

    /// <summary>
    /// Verification API: applies a deformation at once (no smoothing) to one wheel and returns what the shader receives:
    /// <c>meshes</c>, <c>shape</c>, <c>control</c>, <c>geometry</c> (instance uniforms of the first tire mesh) and the local frame (<c>axle</c>, <c>forward</c>, <c>down</c>).
    /// </summary>
    public global::Godot.Collections.Dictionary ForceTireDeformation(int wheel, float radial, float lateral, float longitudinal, float inclinationRad) =>
        _tireDeformation?.Force(wheel, radial, lateral, longitudinal, inclinationRad) ?? [];

    /// <summary>
    /// The published pose is the total centre of mass, which moves as the fuel burns: the body and the wheel rest
    /// positions follow it, so the model does not slide on the ground.
    /// </summary>
    private void ApplyCenterOfMass(NVector3 centerOfMass)
    {
        if (centerOfMass == default || NVector3.DistanceSquared(centerOfMass, _appliedCenterOfMass) < 1e-10f) return;
        _appliedCenterOfMass = centerOfMass;
        float axleMidpoint = -centerOfMass.X;
        _model.Position = Vector3.Down * (centerOfMass.Z - _staticSagMeters)
            + Vector3.Right * centerOfMass.Y
            + Vector3.Forward * axleMidpoint - _modelAxleMidpoint * _model.Scale;
        for (int i = 0; i < _wheels.Length; i++)
        {
            bool front = i < 2;
            float side = (i & 1) == 0 ? -1f : 1f;
            float track = front ? _specs.FrontTrackMeters : _specs.RearTrackMeters;
            float axleOffset = (front ? 0.5f : -0.5f) * _specs.WheelbaseMeters - centerOfMass.X;
            _wheels[i].RestPosition = new Vector3(side * track * 0.5f + centerOfMass.Y,
                (front ? _specs.FrontWheelRadiusMeters : _specs.WheelRadiusMeters) - centerOfMass.Z, -axleOffset);
        }
        Vector3 shift = _model.Position - _startModelPosition;
        InteriorCameraPosition = _startInteriorCamera is { } interior ? interior + shift : null;
        if (_cabinProbe is not null && _cabinLighting is { } cabin && InteriorCameraPosition is { } eye)
            _cabinProbe.Position = eye + new Vector3(cabin.Center[0], cabin.Center[1], cabin.Center[2]);
    }

    /// <summary>Rear camera of the interior screen: the host's anchor (from the body bounds), moved with the model as the centre of mass moves.</summary>
    private void ApplyRearCamera(in BodyAnchorsView anchors)
    {
        if (anchors.Valid != 0) RearCameraPosition = new Vector3(anchors.Rear.X, anchors.Rear.Y, anchors.Rear.Z) + _model.Position - _startModelPosition;
    }

    /// <summary>Verification API for tools/godot/verify_tire_emissions.gd: wheels with their four emitters.</summary>
    /// <summary>World position of the contact point of a wheel (centre minus the radius along the body's vertical axis); zero for an unknown wheel.</summary>
    internal Vector3 WheelContactPosition(int wheel)
    {
        if ((uint)wheel >= (uint)_wheels.Length) return Vector3.Zero;
        float radius = wheel < 2 ? _specs.FrontWheelRadiusMeters : _specs.WheelRadiusMeters;
        return _wheels[wheel].Hub.GlobalPosition - GlobalBasis.Y.Normalized() * radius;
    }

    /// <summary>Rolling radius of a wheel in metres.</summary>
    internal float WheelRadius(int wheel) => wheel < 2 ? _specs.FrontWheelRadiusMeters : _specs.WheelRadiusMeters;

    public int TireEmissionWheelCount() => _tireEmissions?.EquippedWheels ?? 0;

    /// <summary>Verification API: particles emitted by this wheel since the last reset.</summary>
    public int TireEmissionParticles(int wheel) => _tireEmissions?.EmittedCount(wheel) ?? 0;

    /// <summary>Verification API: presents one frame as the host publishes it (rubber smoke and soil dust particles to emit per wheel; ejection upward; <paramref name="surface"/> is a SurfaceType).</summary>
    public void PresentTireEmissions(Vector4 smokeParticles, Vector4 dustParticles, int surface)
    {
        List<ParticleSpawnView> particles = [];
        for (int wheel = 0; wheel < 4; wheel++)
        {
            for (int i = 0; i < (int)smokeParticles[wheel]; i++) particles.Add(InjectedParticle(ParticleKind.Smoke, wheel, surface, (uint)i));
            for (int i = 0; i < (int)dustParticles[wheel]; i++) particles.Add(InjectedParticle(ParticleKind.Dust, wheel, surface, (uint)i));
        }
        _tireEmissions?.Advance(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(particles));
    }

    private ParticleSpawnView InjectedParticle(ParticleKind kind, int wheel, int surface, uint seed) => new()
    {
        Position = new NVector3(0f, 0.3f, 0f), Velocity = new NVector3(0f, 2f, 0f), Scale = 1f, Seed = seed + 1,
        Kind = (byte)kind, Car = 0, Wheel = (byte)wheel, Surface = (byte)surface
    };

    /// <summary>Verification API: the reset of a new attempt.</summary>
    public void ResetPresentationForVerification() => ResetPresentation();

    private WheelView BuildWheel(int index, bool front, float side)
    {
        Node3D wheel = _wheelNodes[index];
        string wheelName = WheelNames[index];
        float track = front ? _specs.FrontTrackMeters : _specs.RearTrackMeters;
        float axleOffset = front ? _specs.FrontAxleOffsetMeters : _specs.RearAxleOffsetMeters;
        Vector3 restPosition = new(
            side * track * 0.5f + _specs.CenterOfMassLateralOffsetMeters,
            (front ? _specs.FrontWheelRadiusMeters : _specs.WheelRadiusMeters) - _specs.CenterOfMassHeightMeters,
            -axleOffset);
        Node3D hub = new() { Name = wheelName, Position = restPosition };
        Node3D steering = new() { Name = "Steering" };
        Node3D spin = new() { Name = "Spin" };
        AddChild(hub);
        hub.AddChild(steering);
        steering.AddChild(spin);
        wheel.Reparent(spin, keepGlobalTransform: false);
        wheel.Position = Vector3.Zero;
        AlignImportedWheelAxle(wheel, wheelName);
        spin.Basis = Basis.Identity.Scaled(Vector3.One * (front ? _specs.FrontWheelRadiusMeters / _importedFrontWheelRadiusMeters : _specs.WheelRadiusMeters / _importedWheelRadiusMeters));
        // An imported caliper follows the steering and suspension without spinning with the rim.
        wheel.GetNodeOrNull<Node3D>($"{wheelName}/{wheelName}Caliper")?.Reparent(steering);
        // Rest pose (no spin, no steering): the tire geometry is measured in the wheel frame here.
        foreach (IVehicleVisualExtension extension in _extensions) extension.AttachWheel(index, wheel, steering, wheelName);
        return new WheelView(hub, steering, spin, restPosition,
            front ? _specs.SuspensionTravelFrontMeters : _specs.SuspensionTravelRearMeters);
    }

    /// <summary>
    /// The imported wheel group (child of the pivot, named like it) may lean its axle off the pivot X axis (IndyCar: 3.2 degrees
    /// front, 1.8 rear, the modelled camber). Spinning about X would then wobble the wheel; the lean is removed here (the camber
    /// comes from the physics steering roll), keeping the group's scale and its half-turn about Y.
    /// </summary>
    internal static void AlignImportedWheelAxle(Node3D pivot, string wheelName)
    {
        if (pivot.GetNodeOrNull<Node3D>(wheelName) is not { } group) return;
        Vector3 axle = group.Basis.X.Normalized();
        if (!axle.IsFinite() || Mathf.Abs(axle.X) < 0.5f) return;
        group.Basis = new Basis(new Quaternion(axle, new Vector3(Mathf.Sign(axle.X), 0f, 0f))) * group.Basis;
    }

    private void UpdateWheel(WheelView wheel, float compressionMeters,
        float steeringAngle, float camber, float angularSpeed, float dt)
    {
        float compression = float.IsFinite(compressionMeters)
            ? Math.Clamp(compressionMeters, 0f, wheel.TravelMeters) : 0f;
        wheel.Hub.Position = wheel.RestPosition + Vector3.Up * compression;
        float yaw = float.IsFinite(steeringAngle) ? steeringAngle : 0f;
        float roll = float.IsFinite(camber) ? camber : 0f;
        wheel.Steering.Quaternion = new Quaternion(Vector3.Up, yaw) * new Quaternion(Vector3.Forward, roll);
        if (float.IsFinite(angularSpeed))
        {
            wheel.SpinRadians = Mathf.PosMod(wheel.SpinRadians - angularSpeed * dt, Mathf.Tau);
            wheel.Spin.Rotation = new Vector3(wheel.SpinRadians, 0f, 0f);
        }
    }

    private void ConfigureBrakeLamps()
    {
        foreach (Node node in _model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } meshInstance)
                continue;

            if (meshInstance.MaterialOverride is { } materialOverride)
            {
                if (materialOverride is StandardMaterial3D { ResourceName: "BrakeLamps" } brakeLamp)
                    meshInstance.MaterialOverride = CreateBrakeLamp(brakeLamp);
                continue;
            }

            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (meshInstance.GetActiveMaterial(surface) is StandardMaterial3D { ResourceName: "BrakeLamps" } brakeLamp)
                    meshInstance.SetSurfaceOverrideMaterial(surface, CreateBrakeLamp(brakeLamp));
            }
        }

        AddBrakeLight(_model.GetNodeOrNull<Node3D>("BrakeLightLeft"));
        AddBrakeLight(_model.GetNodeOrNull<Node3D>("BrakeLightRight"));
    }

    /// <summary>Gives the <c>visual.rainLight</c> meshes their own emissive materials; an absent or unresolved node leaves the list empty.</summary>
    private void ConfigureRainLight()
    {
        _rainLamps.Clear();
        if (_rainLightConfiguration?.Node is not { } path || _model.GetNodeOrNull<Node3D>(path) is not { } node)
            return;
        foreach (Node candidate in node.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(node))
        {
            if (candidate is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (instance.GetActiveMaterial(surface) is not BaseMaterial3D source) continue;
                StandardMaterial3D material = (StandardMaterial3D)source.Duplicate();
                material.EmissionEnabled = true;
                material.Emission = new Color(1f, 0.1f, 0.03f);
                material.EmissionEnergyMultiplier = 0f;
                instance.SetSurfaceOverrideMaterial(surface, material);
                _rainLamps.Add(material);
            }
        }
    }

    /// <summary>True when the rain light is switched on (dashboard signal <c>rainLight</c>); false without the signal.</summary>
    private bool _rainLightOn;
    public bool RainLightOn() => _rainLightOn;
    /// <summary>Number of emissive materials driven by <c>visual.rainLight.node</c> (0 when absent).</summary>
    public int RainLightMaterialCount() => _rainLamps.Count;
    /// <summary>Current emission energy of the rain light (0 when off or absent).</summary>
    public float RainLightEnergy() => _rainLamps.Count > 0 ? _rainLamps[0].EmissionEnergyMultiplier : 0f;

    private void PresentRainLight(in DashboardView dashboard, float dt)
    {
        int rainLight = (int)DashboardSignalId.RainLight;
        ApplyRainLight((dashboard.AvailableMask & (1UL << rainLight)) != 0 && dashboard.Values[rainLight] > 0.5f, dt);
    }

    /// <summary>Verification only: applies the rain light signal as the solver would, for <paramref name="seconds"/> of presentation time.</summary>
    public void SetRainLightForVerification(bool on, double seconds) => ApplyRainLight(on, (float)seconds);

    private void ApplyRainLight(bool on, float dt)
    {
        _rainLightOn = on;
        _rainLightClock += dt;
        if (_rainLamps.Count == 0) return;
        float energy = 0f;
        if (_rainLightOn)
        {
            bool blink = _rainLightConfiguration is { Blink: true };
            float hz = _rainLightConfiguration?.FrequencyHz ?? 2f;
            energy = !blink || Math.Floor(_rainLightClock * hz * 2.0) % 2.0 == 0.0 ? 3f : 0f;
        }
        foreach (StandardMaterial3D lamp in _rainLamps)
            lamp.EmissionEnergyMultiplier = energy;
    }

    private StandardMaterial3D CreateBrakeLamp(StandardMaterial3D material)
    {
        StandardMaterial3D lamp = (StandardMaterial3D)material.Duplicate();
        _brakeLamps.Add(lamp);
        return lamp;
    }

    private void AddBrakeLight(Node3D? anchor)
    {
        if (anchor is null) return;
        OmniLight3D lamp = new() { LightColor = Colors.Red, OmniRange = 1f, Visible = false };
        anchor.AddChild(lamp);
        _brakeLights.Add(lamp);
    }

    private void AddHeadlight(Node3D? anchor)
    {
        if (anchor is null) return;
        SpotLight3D spot = new()
        {
            Rotation = new Vector3(Mathf.DegToRad(-5f), 0f, 0f),
            LightColor = new Color(1f, 0.82f, 0.61f),
            LightEnergy = 3.2f,
            SpotRange = 48f,
            SpotAngle = 24f
        };
        anchor.AddChild(spot);
        _legacyHeadlights.Add(spot);
    }

    private void AddBackfireEffect(Node3D anchor)
    {
        StandardMaterial3D flameMaterial = new()
        {
            AlbedoColor = new Color(1f, 0.25f, 0.035f),
            EmissionEnabled = true,
            Emission = new Color(1f, 0.19f, 0.025f),
            EmissionEnergyMultiplier = 3.5f
        };
        _backfireFlame = new MeshInstance3D
        {
            Name = "AntiLagFlame",
            Mesh = new SphereMesh { Radius = 0.065f, Height = 0.26f, RadialSegments = 8, Rings = 4 },
            Position = new Vector3(0f, 0f, 0.09f),
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0f, 0f),
            MaterialOverride = flameMaterial,
            Visible = false
        };
        _backfireLight = new OmniLight3D
        {
            Name = "AntiLagFlash",
            Position = new Vector3(0f, 0f, 0.12f),
            LightColor = new Color(1f, 0.28f, 0.06f),
            LightEnergy = 4.5f,
            OmniRange = 5.5f,
            Visible = false
        };
        anchor.AddChild(_backfireFlame);
        anchor.AddChild(_backfireLight);
    }

    private sealed class WheelView(Node3D hub, Node3D steering, Node3D spin, Vector3 restPosition, float travelMeters)
    {
        public Node3D Hub { get; } = hub;
        public Node3D Steering { get; } = steering;
        public Node3D Spin { get; } = spin;
        public Vector3 RestPosition { get; set; } = restPosition;
        public float TravelMeters { get; } = travelMeters;
        public float SpinRadians { get; set; }
    }
}
