using Godot;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>
/// Water thrown by every car in the rain (plan 40, contrat-rendu-gerbe.md): a bow wave and a jet of GPU particles shared by all cars, and the
/// trailing mist as a billboard <see cref="MultiMeshInstance3D"/>. It applies <see cref="FrameView.SprayCars"/> (mass flow per wheel, velocity)
/// and <see cref="FrameView.SprayPuffs"/> as the host publishes them; no mass or physics is computed here, nothing is allocated per frame.
/// </summary>
internal sealed partial class SprayView : Node3D
{
    internal const float BowParticleKg = 0.5f, JetParticleKg = 0.3f, EmissionRangeMeters = 80f, MistFadeStartMeters = 100f, MistFadeEndMeters = 150f;
    internal const int MaxEmitPerFrame = 64;
    private const uint EmitFlags = (uint)(GpuParticles3D.EmitFlags.Position | GpuParticles3D.EmitFlags.Velocity | GpuParticles3D.EmitFlags.Color);

    private readonly GpuParticles3D _bow, _jet;
    private readonly MultiMeshInstance3D _mist;
    private readonly MultiMesh _mistMesh;
    private readonly float[] _bowMass = new float[FrameView.MaxSprayCars * 4], _jetMass = new float[FrameView.MaxSprayCars * 4];
    private readonly Random _random = new(40);
    private VehicleView? _player;
    private OpponentVehicleView?[] _opponents = [];
    private int _visiblePuffs, _emitted;

    /// <summary>Mist instances drawn at the last image (verification).</summary>
    internal int VisiblePuffs => _visiblePuffs;

    /// <summary>Bow and jet particles emitted since the creation (verification).</summary>
    internal int EmittedCount => _emitted;

    internal SprayView()
    {
        Name = "SprayView";
        ImageTexture puff = VehicleTireEmissions.CreatePuffTexture();
        QuadMesh mesh = new()
        {
            Size = Vector2.One,
            Material = new StandardMaterial3D
            {
                AlbedoTexture = puff,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                BillboardKeepScale = true,
                VertexColorUseAsAlbedo = true,
                ProximityFadeEnabled = true,
                ProximityFadeDistance = 0.4f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
            }
        };
        _bow = AddEmitter("SprayBow", mesh, 3000, 0.6, 0.35f, 0.7f, 0.45f);
        _jet = AddEmitter("SprayJet", mesh, 4000, 0.5, 0.2f, 0.45f, 0.35f);

        _mistMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            InstanceCount = FrameView.MaxSprayPuffs,
            VisibleInstanceCount = 0,
            Mesh = new QuadMesh
            {
                Size = Vector2.One,
                Material = new StandardMaterial3D
                {
                    AlbedoTexture = puff,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                    BillboardKeepScale = true,
                    VertexColorUseAsAlbedo = true,
                    ProximityFadeEnabled = true,
                    ProximityFadeDistance = 1f,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
                }
            }
        };
        _mist = new MultiMeshInstance3D
        {
            Name = "SprayMist",
            Multimesh = _mistMesh,
            TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-5000f, -500f, -5000f), new Vector3(10000f, 1000f, 10000f))
        };
        AddChild(_mist);
    }

    private GpuParticles3D AddEmitter(string name, Mesh mesh, int amount, double lifetime, float scaleMin, float scaleMax, float opacity)
    {
        Curve curve = new() { MaxValue = 4f };
        curve.AddPoint(new Vector2(0f, 0.6f));
        curve.AddPoint(new Vector2(0.4f, 1.3f));
        curve.AddPoint(new Vector2(1f, 1.9f));
        Gradient fade = new()
        {
            Offsets = [0f, 0.1f, 0.4f, 1f],
            Colors = [new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, opacity), new Color(1f, 1f, 1f, opacity * 0.6f), new Color(1f, 1f, 1f, 0f)]
        };
        GpuParticles3D emitter = new()
        {
            Name = name,
            Amount = amount,
            Lifetime = lifetime,
            LocalCoords = false,
            Emitting = false,
            DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-100f, -10f, -100f), new Vector3(200f, 30f, 200f)),
            TopLevel = true,
            DrawPass1 = mesh,
            ProcessMaterial = new ParticleProcessMaterial
            {
                Gravity = new Vector3(0f, -9.8f, 0f), Color = new Color(0.92f, 0.96f, 1f),
                ScaleMin = scaleMin, ScaleMax = scaleMax, ScaleCurve = new CurveTexture { Curve = curve },
                ColorRamp = new GradientTexture1D { Gradient = fade }, AngleMin = -180f, AngleMax = 180f, LifetimeRandomness = 0.3f
            }
        };
        AddChild(emitter);
        return emitter;
    }

    /// <summary>Gives the views of the cars whose wheels place the emitters: the player and the opponents (published index i + 1).</summary>
    internal void Bind(VehicleView player, OpponentVehicleView?[] opponents)
    {
        _player = player;
        _opponents = opponents;
    }

    /// <summary>Verification API: forgets the accumulated masses and hides the mist.</summary>
    internal void Reset()
    {
        Array.Clear(_bowMass);
        Array.Clear(_jetMass);
        _mistMesh.VisibleInstanceCount = 0;
        _visiblePuffs = 0;
    }

    internal void Present(in FrameView view, Vector3 cameraPosition, double delta)
    {
        float dt = double.IsFinite(delta) ? (float)Math.Clamp(delta, 0.0, 0.25) : 0f;
        int cars = Math.Min(1 + view.OpponentCount, FrameView.MaxSprayCars);
        for (int car = 0; car < cars; car++)
            EmitCar(car, in view.SprayCars[car], cameraPosition, dt);
        for (int slot = cars * 4; slot < _bowMass.Length; slot++) _bowMass[slot] = _jetMass[slot] = 0f;
        PresentMist(in view, cameraPosition);
    }

    private void EmitCar(int car, in SprayCarView spray, Vector3 camera, float dt)
    {
        Node3D? body = car == 0 ? _player : (car - 1 < _opponents.Length ? _opponents[car - 1] : null);
        if (body is null || body.GlobalPosition.DistanceSquaredTo(camera) > EmissionRangeMeters * EmissionRangeMeters)
        {
            Array.Clear(_bowMass, car * 4, 4);
            Array.Clear(_jetMass, car * 4, 4);
            return;
        }
        Basis basis = body.GlobalBasis.Orthonormalized();
        Vector3 forward = -basis.Z, up = basis.Y, right = basis.X;
        Vector3 velocity = new(spray.Velocity.X, spray.Velocity.Y, spray.Velocity.Z);
        if (!velocity.IsFinite()) velocity = Vector3.Zero;
        float speed = velocity.Length();
        for (int wheel = 0; wheel < 4; wheel++)
        {
            ref readonly SprayWheelView flow = ref spray.Wheels[wheel];
            int slot = car * 4 + wheel;
            float bowRate = float.IsFinite(flow.BowKgPerS) && flow.BowKgPerS > 0f ? flow.BowKgPerS : 0f;
            float jetRate = float.IsFinite(flow.JetKgPerS) && flow.JetKgPerS > 0f ? flow.JetKgPerS : 0f;
            _bowMass[slot] += bowRate * dt;
            _jetMass[slot] += jetRate * dt;
            int bows = Take(ref _bowMass[slot], BowParticleKg), jets = Take(ref _jetMass[slot], JetParticleKg);
            if (bows + jets == 0) continue;
            Vector3 contact = car == 0 ? _player!.WheelContactPosition(wheel) : _opponents[car - 1]!.WheelContactPosition(wheel);
            float radius = car == 0 ? _player!.WheelRadius(wheel) : _opponents[car - 1]!.WheelRadius(wheel);
            Vector3 side = (wheel & 1) == 0 ? -right : right; // left wheel throws to the left
            Vector3 bowOrigin = contact + forward * (0.9f * radius) + side * 0.15f;
            Vector3 bowVelocity = velocity * 0.3f + side * (2f + 0.15f * speed) + up * (1f + 0.05f * speed);
            for (int i = 0; i < bows; i++) Emit(_bow, bowOrigin, bowVelocity);
            Vector3 jetOrigin = contact - forward * (0.4f * radius) + up * (0.6f * radius);
            Vector3 jetVelocity = velocity * 0.85f + up * (0.08f * speed);
            for (int i = 0; i < jets; i++) Emit(_jet, jetOrigin, jetVelocity);
            _emitted += bows + jets;
        }
    }

    /// <summary>Whole particles of a mass accumulator (the excess beyond the per-frame cap is lost).</summary>
    private static int Take(ref float accumulated, float particleKg)
    {
        int count = (int)MathF.Floor(accumulated / particleKg);
        if (count <= 0) return 0;
        accumulated -= count * particleKg;
        return Math.Min(count, MaxEmitPerFrame);
    }

    private void Emit(GpuParticles3D emitter, Vector3 origin, Vector3 velocity)
    {
        float k = 1f + 0.15f * (float)(_random.NextDouble() * 2.0 - 1.0);
        Vector3 v = velocity * k + new Vector3(Jitter(), Jitter(), Jitter()) * (0.15f * velocity.Length());
        emitter.EmitParticle(new Transform3D(Basis.Identity, origin), v, Colors.White, Colors.White, EmitFlags);
    }

    private float Jitter() => (float)(_random.NextDouble() * 2.0 - 1.0) * 0.5f;

    private void PresentMist(in FrameView view, Vector3 camera)
    {
        int count = Math.Clamp(view.SprayPuffCount, 0, FrameView.MaxSprayPuffs);
        for (int k = 0; k < count; k++)
        {
            ref readonly SprayPuffView puff = ref view.SprayPuffs[k];
            Vector3 position = new(puff.Position.X, puff.Position.Y, puff.Position.Z);
            float scale = 2.5f * puff.RadiusMeters;
            float distance = position.DistanceTo(camera);
            float fade = Math.Clamp((MistFadeEndMeters - distance) / (MistFadeEndMeters - MistFadeStartMeters), 0f, 1f);
            float alpha = (1f - MathF.Exp(-puff.OpticalDepth)) * 0.8f * fade;
            if (!float.IsFinite(alpha) || !position.IsFinite() || !float.IsFinite(scale)) { alpha = 0f; scale = 0.01f; position = Vector3.Zero; }
            _mistMesh.SetInstanceTransform(k, new Transform3D(Basis.Identity.Scaled(Vector3.One * scale), position));
            _mistMesh.SetInstanceColor(k, new Color(0.85f, 0.88f, 0.92f, alpha));
        }
        _mistMesh.VisibleInstanceCount = count;
        _visiblePuffs = count;
    }
}
