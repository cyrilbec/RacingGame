using Godot;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>
/// Water thrown by every car in the rain: a bow wave and a jet of GPU particles shared by all cars, and the
/// trailing mist as a billboard <see cref="MultiMeshInstance3D"/>. Bow and jet are the host's particles (<c>IHostBuffers.ParticleSpawns</c>, kinds SprayBow and SprayJet) drawn
/// with the host's look table; the mist is <see cref="FrameView.SprayPuffs"/>. No position, velocity or mass is computed here, nothing is allocated per frame.
/// </summary>
internal sealed partial class SprayView : Node3D
{
    internal const float MistFadeStartMeters = 100f, MistFadeEndMeters = 150f;
    private const uint EmitFlags = (uint)(GpuParticles3D.EmitFlags.Position | GpuParticles3D.EmitFlags.Velocity | GpuParticles3D.EmitFlags.Color);

    private readonly GpuParticles3D _bow, _jet;
    private readonly MultiMeshInstance3D _mist;
    private readonly MultiMesh _mistMesh;
    private int _visiblePuffs, _emitted;

    /// <summary>Mist instances drawn at the last image (verification).</summary>
    internal int VisiblePuffs => _visiblePuffs;

    /// <summary>Bow and jet particles emitted since the creation (verification).</summary>
    internal int EmittedCount => _emitted;

    internal SprayView(ReadOnlySpan<ParticleLookView> ParticleLooks)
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
                ProximityFadeEnabled = Assembly.RenderSettingsApply.SoftFade,
                ProximityFadeDistance = 0.4f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
            }
        };
        _bow = AddEmitter("SprayBow", mesh, ParticleLooks[(int)ParticleKind.SprayBow]);
        _jet = AddEmitter("SprayJet", mesh, ParticleLooks[(int)ParticleKind.SprayJet]);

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
                    ProximityFadeEnabled = Assembly.RenderSettingsApply.SoftFade,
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

    private GpuParticles3D AddEmitter(string name, Mesh mesh, in ParticleLookView look)
    {
        Curve curve = new() { MaxValue = 4f };
        curve.AddPoint(new Vector2(0f, look.SizeStart));
        curve.AddPoint(new Vector2(look.SizeMidT, look.SizeMid));
        curve.AddPoint(new Vector2(1f, look.SizeEnd));
        float peak = look.OpacityPeak;
        Gradient fade = new()
        {
            Offsets = [0f, 0.1f, 0.4f, 1f],
            Colors = [new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, peak), new Color(1f, 1f, 1f, peak * 0.6f), new Color(1f, 1f, 1f, 0f)]
        };
        GpuParticles3D emitter = new()
        {
            Name = name,
            Amount = look.CapacityPerEmitter,
            Lifetime = look.LifetimeSeconds,
            LocalCoords = false,
            Emitting = false,
            DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-100f, -10f, -100f), new Vector3(200f, 30f, 200f)),
            TopLevel = true,
            DrawPass1 = mesh,
            ProcessMaterial = new ParticleProcessMaterial
            {
                Gravity = new Vector3(0f, look.GravityMps2, 0f), Color = new Color(look.ColorLinear.X, look.ColorLinear.Y, look.ColorLinear.Z),
                ScaleMin = look.ScaleMin, ScaleMax = look.ScaleMax, ScaleCurve = new CurveTexture { Curve = curve },
                ColorRamp = new GradientTexture1D { Gradient = fade }, AngleMin = -180f, AngleMax = 180f, LifetimeRandomness = look.LifetimeRandomness01
            }
        };
        AddChild(emitter);
        return emitter;
    }

    /// <summary>Verification API: hides the mist.</summary>
    internal void Reset()
    {
        _mistMesh.VisibleInstanceCount = 0;
        _visiblePuffs = 0;
    }

    internal void Present(in FrameView view, ReadOnlySpan<ParticleSpawnView> ParticleSpawns, Vector3 cameraPosition)
    {
        foreach (ref readonly ParticleSpawnView spawn in ParticleSpawns)
        {
            GpuParticles3D? emitter = spawn.Kind == (byte)ParticleKind.SprayBow ? _bow : spawn.Kind == (byte)ParticleKind.SprayJet ? _jet : null;
            if (emitter is null) continue;
            Vector3 velocity = new(spawn.Velocity.X, spawn.Velocity.Y, spawn.Velocity.Z);
            Vector3 position = new(spawn.Position.X, spawn.Position.Y, spawn.Position.Z);
            if (!velocity.IsFinite() || !position.IsFinite()) continue;
            emitter.EmitParticle(new Transform3D(Basis.Identity, position), velocity, Colors.White, Colors.White, EmitFlags);
            _emitted++;
        }
        PresentMist(in view, cameraPosition);
    }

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
