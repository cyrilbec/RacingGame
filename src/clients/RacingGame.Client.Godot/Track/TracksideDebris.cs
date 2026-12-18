using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Debris thrown by a trackside object that breaks (<see cref="ParticleKind.Debris"/> with <c>Car = 255</c>): one world emitter shared
/// by the whole track, neither a car nor a wheel. The host publishes position, velocity and seed; this class only tumbles each shard
/// around a random axis and lets the ground (a height field that follows the focus point, ground layer only) bounce it. The appearance
/// comes from the host's look table (<see cref="ParticleLookView"/>) of the kind. Nothing is allocated per frame.
/// </summary>
internal sealed partial class TracksideDebris : Node3D
{
    private const uint EmitFlags = (uint)(GpuParticles3D.EmitFlags.Position | GpuParticles3D.EmitFlags.Velocity | GpuParticles3D.EmitFlags.Color
        | GpuParticles3D.EmitFlags.RotationScale);
    private const byte TracksideCar = 255;

    private readonly GpuParticles3D _emitter;
    private readonly ParticleProcessMaterial _process;
    private GpuParticlesCollisionHeightField3D? _ground;
    private int _emitted;

    /// <summary>Verification API: debris particles emitted since the creation.</summary>
    internal int EmittedCount => _emitted;

    internal TracksideDebris(ReadOnlySpan<ParticleLookView> particleLooks)
    {
        Name = "TracksideDebris";
        ParticleLookView look = particleLooks[(int)ParticleKind.Debris];
        float size = look.BaseSizeMeters > 0f ? look.BaseSizeMeters : 0.007f;
        _process = Material(in look);
        _emitter = new GpuParticles3D
        {
            Name = "TracksideDebrisShards",
            Amount = Math.Max(look.CapacityPerEmitter, 1),
            Lifetime = Math.Max(look.LifetimeSeconds, 0.1f),
            LocalCoords = false,
            Emitting = false,
            TopLevel = true,
            DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-5000f, -500f, -5000f), new Vector3(10000f, 1000f, 10000f)),
            ProcessMaterial = _process,
            CollisionBaseSize = size,
            DrawPass1 = new BoxMesh
            {
                Size = Vector3.One * size,
                Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1f }
            }
        };
        AddChild(_emitter);
        // Sol de collision créé au chargement, masqué (un champ de hauteur visible se redessine à chaque image) jusqu'aux premiers éclats.
        if (Assembly.RenderSettingsApply.LandingResolution is { } resolution)
        {
            _ground = new GpuParticlesCollisionHeightField3D
            {
                Name = "DebrisGround",
                TopLevel = true,
                Visible = false,
                Size = new Vector3(48f, 8f, 48f),
                Resolution = resolution,
                UpdateMode = GpuParticlesCollisionHeightField3D.UpdateModeEnum.Always,
                CullMask = StageMaterials.GroundLayer
            };
            AddChild(_ground);
        }
    }

    /// <summary>
    /// Emits the track debris of the frame (kind Debris, <c>Car = 255</c>); the other particles are ignored. <paramref name="focus"/> is the
    /// point the ground collision follows (the player's car), built at load and shown here, only when the particle collision setting is on.
    /// </summary>
    internal void Present(ReadOnlySpan<ParticleSpawnView> particles, Vector3 focus)
    {
        if (particles.IsEmpty) return;
        if (_ground is not null)
        {
            _ground.Visible = true;
            _ground.GlobalPosition = focus + Vector3.Up * 2f;
        }
        foreach (ref readonly ParticleSpawnView particle in particles)
        {
            if (particle.Kind != (byte)ParticleKind.Debris || particle.Car != TracksideCar) continue;
            Vector3 origin = new(particle.Position.X, particle.Position.Y, particle.Position.Z);
            Vector3 velocity = new(particle.Velocity.X, particle.Velocity.Y, particle.Velocity.Z);
            if (!origin.IsFinite() || !velocity.IsFinite()) continue;
            uint state = particle.Seed | 1u;
            Vector3 axis = new(Unit(ref state) * 2f - 1f, Unit(ref state) * 2f - 1f, Unit(ref state) * 2f - 1f);
            axis = axis.LengthSquared() > 1e-4f ? axis.Normalized() : Vector3.Up;
            Basis basis = new Basis(axis, Unit(ref state) * Mathf.Tau).Scaled(Vector3.One * (particle.Scale > 0f ? particle.Scale : 1f));
            _emitter.EmitParticle(new Transform3D(basis, origin), velocity, Colors.White, Colors.White, EmitFlags);
            _emitted++;
        }
    }

    private static uint Next(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return state;
    }

    private static float Unit(ref uint state) => (Next(ref state) >> 8) * (1f / (1 << 24));

    /// <summary>Process material of the debris row: gravity, shade spread, rigid bounce on the ground (collision size from the emitter).</summary>
    private static ParticleProcessMaterial Material(in ParticleLookView look)
    {
        ParticleProcessMaterial material = new()
        {
            Gravity = new Vector3(0f, look.GravityMps2, 0f),
            DampingMin = look.DampingMin, DampingMax = look.DampingMax,
            ScaleMin = look.ScaleMin, ScaleMax = look.ScaleMax,
            LifetimeRandomness = look.LifetimeRandomness01,
            Color = new Color(look.ColorLinear.X, look.ColorLinear.Y, look.ColorLinear.Z),
            CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid,
            CollisionBounce = look.Bounce,
            CollisionFriction = look.Friction,
            CollisionUseScale = true
        };
        if (look.ShadeMin != look.ShadeMax || look.ShadeMin != 1f)
        {
            material.ColorInitialRamp = new GradientTexture1D
            {
                Gradient = new Gradient
                {
                    Offsets = [0f, 1f],
                    Colors = [new Color(look.ShadeMin, look.ShadeMin, look.ShadeMin), new Color(look.ShadeMax, look.ShadeMax, look.ShadeMax)]
                }
            };
        }
        return material;
    }
}
