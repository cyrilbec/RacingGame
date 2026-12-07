using Godot;
using RacingGame.Client.Godot.Track;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Draws the tire emissions of the player's wheels from the particles the host publishes (<see cref="ParticleSpawnView"/>: position, velocity,
/// scale, seed): this class places nothing of its own, it emits each particle in the emitter of its kind and builds the process materials
/// from the host's appearance table (<see cref="ParticleLookView"/>).
/// Rubber smoke and steam are puffs (water spray: SprayView). Soil (sand, gravel, dirt, grass) is thrown as a veil of fine grains,
/// dense sheets near the tire, a few clods and a lit dust cloud; grains land on the ground (height field that follows the
/// car, track layer only) and lift small puffs. The ruts and the crushed grass are textures of the host (<see cref="GroundFieldTextures"/>);
/// grass has its own debris (VehicleTireEmissions.Grass.cs).
/// The colour of a ParticleProcessMaterial overrides the one given to EmitParticle: the soil tint is therefore set on each
/// wheel's process materials, from the measured track textures (<see cref="SoilPalette"/>), when the surface or the flags of a particle change.
/// </summary>
internal sealed partial class VehicleTireEmissions : IVehicleVisualExtension
{
    private const uint EmitFlags = (uint)(GpuParticles3D.EmitFlags.Position | GpuParticles3D.EmitFlags.Velocity | GpuParticles3D.EmitFlags.Color);
    private const uint ClodFlags = EmitFlags | (uint)GpuParticles3D.EmitFlags.RotationScale;
    private const byte FlagGrass = 1, FlagMud = 2;

    private static bool IsSoil(HostSurfaceKind surface) =>
        surface is HostSurfaceKind.Sand or HostSurfaceKind.Gravel or HostSurfaceKind.Dirt or HostSurfaceKind.Grass;

    private sealed class Wheel
    {
        public Node3D? Hub;
        public GpuParticles3D? Smoke, Steam, Dust, Grains, Sheets, Clods, Impacts, Turf, Shreds;
        public ParticleProcessMaterial? DustProcess, GrainProcess, SheetProcess, ClodProcess, ImpactProcess, TurfProcess, ShredProcess;
        public int Surface = -1;
        public bool Muddy, Grassy;
        public int Emitted;
    }

    private readonly Wheel[] _wheels = [new(), new(), new(), new()];
    private readonly ParticleLookView[] _looks = new ParticleLookView[ParticleKinds.Count];
    private readonly QuadMesh _puffMesh, _litPuffMesh, _grainMesh, _sheetMesh;
    private readonly SphereMesh _clodMesh;
    private GpuParticlesCollisionHeightField3D? _landing;

    private VehicleTireEmissions(ReadOnlySpan<ParticleLookView> looks)
    {
        looks[..Math.Min(looks.Length, _looks.Length)].CopyTo(_looks);
        ImageTexture puff = CreatePuffTexture();
        _puffMesh = new QuadMesh
        {
            Size = new Vector2(1.0f, 1.0f),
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
        // Soil dust is lit (it darkens in shadow) and lets the sun through.
        _litPuffMesh = new QuadMesh
        {
            Size = new Vector2(1.0f, 1.0f),
            Material = new StandardMaterial3D
            {
                AlbedoTexture = puff,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                BillboardKeepScale = true,
                VertexColorUseAsAlbedo = true,
                ProximityFadeEnabled = Assembly.RenderSettingsApply.SoftFade,
                ProximityFadeDistance = 0.5f,
                DiffuseMode = BaseMaterial3D.DiffuseModeEnum.LambertWrap,
                BacklightEnabled = true,
                Backlight = new Color(0.45f, 0.4f, 0.33f),
                Roughness = 1f,
                MetallicSpecular = 0f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps
            }
        };
        Shader grain = GD.Load<Shader>("res://Vehicle/SoilGrain.gdshader");
        ShaderMaterial grainDraw = new() { Shader = grain };
        grainDraw.SetShaderParameter("opacity_gain", 3f);
        _grainMesh = new QuadMesh { Size = Vector2.One, Material = grainDraw };
        ShaderMaterial sheetDraw = new() { Shader = grain };
        sheetDraw.SetShaderParameter("use_speckle", true);
        sheetDraw.SetShaderParameter("speckle", CreateSpeckleTexture());
        sheetDraw.SetShaderParameter("base_width", 0.12f);
        sheetDraw.SetShaderParameter("streak_length", 0.28f);
        _sheetMesh = new QuadMesh { Size = Vector2.One, Material = sheetDraw };
        _clodMesh = new SphereMesh
        {
            Radius = 0.0035f, Height = 0.005f, RadialSegments = 6, Rings = 3,
            Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1f }
        };
    }

    public static VehicleTireEmissions Create(ReadOnlySpan<ParticleLookView> looks) => new(looks);

    /// <summary>Verification API: number of wheels with all their emitters.</summary>
    public int EquippedWheels => _wheels.Count(wheel => wheel.Smoke is not null && wheel.Steam is not null && wheel.Dust is not null
        && wheel.Grains is not null && wheel.Sheets is not null && wheel.Clods is not null && wheel.Impacts is not null
        && wheel.Turf is not null && wheel.Shreds is not null);

    /// <summary>Verification API: particles emitted by this wheel since the last reset.</summary>
    public int EmittedCount(int wheel) => (uint)wheel < _wheels.Length ? _wheels[wheel].Emitted : 0;

    public void AttachWheel(int index, Node3D group, Node3D steering, string wheelName)
    {
        Wheel wheel = _wheels[index];
        wheel.Hub = steering;
        wheel.Smoke = AddEmitter(steering, "TireSmoke", _puffMesh, ParticleKind.Smoke, out _);
        wheel.Steam = AddEmitter(steering, "TireSteam", _puffMesh, ParticleKind.Steam, out _);
        wheel.Dust = AddEmitter(steering, "TireDust", _litPuffMesh, ParticleKind.Dust, out wheel.DustProcess);
        wheel.Impacts = AddEmitter(steering, "TireImpacts", _litPuffMesh, ParticleKind.Impact, out wheel.ImpactProcess);
        wheel.Grains = AddEmitter(steering, "TireGrains", _grainMesh, ParticleKind.Grain, out wheel.GrainProcess);
        wheel.Grains.SubEmitter = new NodePath("../TireImpacts");
        wheel.Grains.CollisionBaseSize = 0.002f;
        wheel.Sheets = AddEmitter(steering, "TireSheets", _sheetMesh, ParticleKind.Sheet, out wheel.SheetProcess);
        wheel.Clods = AddEmitter(steering, "TireClods", _clodMesh, ParticleKind.Clod, out wheel.ClodProcess);
        AttachGrass(wheel, steering);
        if (_landing is null && Assembly.RenderSettingsApply.LandingResolution is { } landingResolution)
        {
            _landing = new GpuParticlesCollisionHeightField3D
            {
                Name = "SoilLanding",
                TopLevel = true,
                Size = new Vector3(24f, 8f, 24f),
                Resolution = landingResolution,
                UpdateMode = GpuParticlesCollisionHeightField3D.UpdateModeEnum.Always,
                CullMask = StageMaterials.GroundLayer
            };
            steering.AddChild(_landing);
        }
    }

    public void Reset()
    {
        foreach (Wheel wheel in _wheels)
        {
            wheel.Emitted = 0;
        }
    }

    public void Present(in VehiclePresentContext context) => Advance(context.ParticleSpawns);

    /// <summary>One presented frame: emits each particle of the player's wheels in the emitter of its kind. Nothing when the host publishes none.</summary>
    internal void Advance(ReadOnlySpan<ParticleSpawnView> particles)
    {
        if (particles.IsEmpty) return;
        Vector3 center = Vector3.Zero;
        int hubs = 0;
        foreach (Wheel wheel in _wheels)
        {
            if (wheel.Hub is null || !wheel.Hub.IsInsideTree()) continue;
            center += wheel.Hub.GlobalPosition;
            hubs++;
        }
        if (hubs == 0) return;
        center /= hubs;
        if (_landing is not null) _landing.GlobalPosition = center + Vector3.Up * 2f;
        foreach (ref readonly ParticleSpawnView particle in particles)
        {
            if (particle.Car != 0 || particle.Wheel >= _wheels.Length) continue;
            Emit(_wheels[particle.Wheel], in particle);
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

    private void Emit(Wheel wheel, in ParticleSpawnView particle)
    {
        if (wheel.Hub is null) return;
        ParticleKind kind = (ParticleKind)particle.Kind;
        GpuParticles3D? emitter = kind switch
        {
            ParticleKind.Smoke => wheel.Smoke, ParticleKind.Steam => wheel.Steam, ParticleKind.Dust => wheel.Dust,
            ParticleKind.Grain => wheel.Grains, ParticleKind.Sheet => wheel.Sheets, ParticleKind.Clod => wheel.Clods,
            ParticleKind.Turf => wheel.Turf, ParticleKind.Shred => wheel.Shreds, _ => null
        };
        if (emitter is null) return;
        if (kind is not (ParticleKind.Smoke or ParticleKind.Steam))
        {
            HostSurfaceKind surface = (HostSurfaceKind)particle.Surface;
            bool grassy = (particle.Flags & FlagGrass) != 0, muddy = (particle.Flags & FlagMud) != 0;
            if (IsSoil(surface) && (wheel.Surface != particle.Surface || wheel.Muddy != muddy || wheel.Grassy != grassy))
            {
                if (grassy) SetGrassTint(wheel, muddy);
                else SetSoilTint(wheel, SoilPalette.For(surface));
                wheel.Surface = particle.Surface;
                wheel.Muddy = muddy;
                wheel.Grassy = grassy;
            }
        }
        Vector3 origin = new(particle.Position.X, particle.Position.Y, particle.Position.Z);
        Vector3 velocity = new(particle.Velocity.X, particle.Velocity.Y, particle.Velocity.Z);
        if (!origin.IsFinite() || !velocity.IsFinite()) return;
        Basis basis = Basis.Identity;
        uint flags = EmitFlags;
        if (kind is ParticleKind.Clod or ParticleKind.Turf)
        {
            uint state = particle.Seed | 1u;
            Vector3 axis = new(Unit(ref state) * 2f - 1f, Unit(ref state) * 2f - 1f, Unit(ref state) * 2f - 1f);
            axis = axis.LengthSquared() > 1e-4f ? axis.Normalized() : Vector3.Up;
            basis = new Basis(axis, Unit(ref state) * Mathf.Tau).Scaled(Vector3.One * (particle.Scale > 0f ? particle.Scale : 1f));
            flags = ClodFlags;
        }
        emitter.EmitParticle(new Transform3D(basis, origin), velocity, Colors.White, Colors.White, flags);
        wheel.Emitted++;
    }

    private static void SetSoilTint(Wheel wheel, Color soil)
    {
        wheel.GrainProcess!.Color = soil;
        wheel.SheetProcess!.Color = soil.Darkened(0.05f);
        wheel.ClodProcess!.Color = soil.Darkened(0.3f);
        wheel.DustProcess!.Color = soil.Lightened(0.2f);
        wheel.ImpactProcess!.Color = soil.Lightened(0.15f);
    }

    /// <summary>Emitter of a kind: amount and lifetime from the appearance table, process material built from the same row.</summary>
    private GpuParticles3D AddEmitter(Node3D parent, string name, Mesh mesh, ParticleKind kind, out ParticleProcessMaterial process)
    {
        ref readonly ParticleLookView look = ref _looks[(int)kind];
        process = Material(in look);
        GpuParticles3D emitter = new()
        {
            Name = name,
            Amount = Math.Max(look.CapacityPerEmitter, 1),
            Lifetime = Math.Max(look.LifetimeSeconds, 0.1f),
            LocalCoords = false,
            Emitting = false,
            DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-48f, -8f, -48f), new Vector3(96f, 18f, 96f)),
            ProcessMaterial = process,
            DrawPass1 = mesh
        };
        parent.AddChild(emitter);
        return emitter;
    }

    /// <summary>Size factor over the normalised lifetime: <c>start</c> at 0, <c>mid</c> at <c>midT</c>, <c>end</c> at 1.</summary>
    private static CurveTexture Expansion(float start, float midT, float mid, float end)
    {
        Curve curve = new() { MaxValue = MathF.Max(4f, MathF.Max(start, MathF.Max(mid, end))) };
        curve.AddPoint(new Vector2(0f, start));
        curve.AddPoint(new Vector2(midT, mid));
        curve.AddPoint(new Vector2(1f, end));
        return new CurveTexture { Curve = curve };
    }

    /// <summary>Opacity ramp of <see cref="ParticleLookView.Fade"/> 0 (puff) or 1 (spray); null for 2 (opaque).</summary>
    private static GradientTexture1D? Fade(byte fade, float peak)
    {
        if (fade >= 2) return null;
        Color Alpha(float a) => new(1f, 1f, 1f, a);
        Gradient opacity = fade == 0
            ? new Gradient { Offsets = [0f, 0.10f, 0.35f, 0.7f, 1f], Colors = [Alpha(0f), Alpha(peak), Alpha(peak * 0.7f), Alpha(peak * 0.27f), Alpha(0f)] }
            : new Gradient { Offsets = [0f, 0.10f, 0.40f, 1f], Colors = [Alpha(0f), Alpha(peak), Alpha(peak * 0.6f), Alpha(0f)] };
        return new GradientTexture1D { Gradient = opacity };
    }

    private static GradientTexture1D Shades(float low, float high) => new()
    {
        Gradient = new Gradient { Offsets = [0f, 1f], Colors = [new Color(low, low, low), new Color(high, high, high)] }
    };

    /// <summary>Process material of an appearance row: gravity, damping, scale, size and opacity curves, shade, spin, collision.</summary>
    private static ParticleProcessMaterial Material(in ParticleLookView look)
    {
        ParticleProcessMaterial material = new()
        {
            Gravity = new Vector3(0f, look.GravityMps2, 0f),
            DampingMin = look.DampingMin, DampingMax = look.DampingMax,
            ScaleMin = look.ScaleMin, ScaleMax = look.ScaleMax,
            ScaleCurve = Expansion(look.SizeStart, look.SizeMidT, look.SizeMid, look.SizeEnd),
            ColorRamp = Fade(look.Fade, look.OpacityPeak),
            LifetimeRandomness = look.LifetimeRandomness01,
            Color = new Color(look.ColorLinear.X, look.ColorLinear.Y, look.ColorLinear.Z)
        };
        if (look.Shape == 0)
        {
            material.AngleMin = -180f;
            material.AngleMax = 180f;
            material.AngularVelocityMin = -look.SpinDegPerSecondMax;
            material.AngularVelocityMax = look.SpinDegPerSecondMax;
        }
        else if (look.Shape == 1) material.ParticleFlagAlignY = true;
        if (look.ShadeMin != look.ShadeMax || look.ShadeMin != 1f) material.ColorInitialRamp = Shades(look.ShadeMin, look.ShadeMax);
        switch (look.Collision)
        {
            case 1:
                material.CollisionMode = ParticleProcessMaterial.CollisionModeEnum.HideOnContact;
                break;
            case 2:
                material.CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid;
                material.CollisionBounce = look.Bounce;
                material.CollisionFriction = look.Friction;
                material.CollisionUseScale = true;
                break;
        }
        if (look.Kind == (byte)ParticleKind.Grain)
        {
            material.SubEmitterMode = ParticleProcessMaterial.SubEmitterModeEnum.AtCollision;
            material.SubEmitterAmountAtCollision = 1;
        }
        return material;
    }
}
