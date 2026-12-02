using Godot;
using RacingGame.Client.Track;
using RacingGame.Host;

namespace RacingGame.Client.Vehicle;

/// <summary>
/// Draws the tire emissions of each wheel from the published cumulative masses only: the solver decides what is emitted
/// and where, this class turns the mass difference between two images into particles (<see cref="EmissionParticleBudget"/>).
/// Rubber smoke, steam and water spray are puffs. Soil (sand, gravel, dirt, grass) is thrown as a veil of fine grains,
/// dense sheets near the tire, a few clods and a lit dust cloud; grains land on the ground (height field that follows the
/// car, track layer only) and lift small puffs. On soft soils the wheels dig ruts in <see cref="SoilRutField"/>.
/// The colour of a ParticleProcessMaterial overrides the one given to EmitParticle: the soil tint is therefore set on each
/// wheel's process materials, from the measured track textures (<see cref="SoilPalette"/>).
/// </summary>
internal sealed class VehicleTireEmissions : IVehicleVisualExtension
{
    // Mass per particle (kg) of the rubber and water emitters (see docs/plans/13-fumee-pneus/contrat-publication.md).
    private const double RubberSmokeParticleKg = 0.00015, SteamParticleKg = 0.002, WaterSprayParticleKg = 0.2, SoilDustParticleKg = 0.002;
    private const uint EmitFlags = (uint)(GpuParticles3D.EmitFlags.Position | GpuParticles3D.EmitFlags.Velocity | GpuParticles3D.EmitFlags.Color);
    private const uint ClodFlags = EmitFlags | (uint)GpuParticles3D.EmitFlags.RotationScale;
    private const float TreadHalfWidth = 0.13f, RutHalfWidth = 0.16f, VerificationStep = 1f / 60f;

    /// <summary>How a soil breaks up: debris mass per grain, sheet and clod, clod size and rut depth (m, 0 = no rut).</summary>
    private readonly record struct SoilStyle(double GrainKg, double SheetKg, double ClodKg, float ClodScale, float RutDepth);

    private static SoilStyle StyleOf(HostSurfaceKind surface) => surface switch
    {
        HostSurfaceKind.Sand => new(0.0012, 0.03, 0.12, 1f, 0.035f),
        HostSurfaceKind.Gravel => new(0.006, 0.08, 0.03, 2.4f, 0.02f),
        HostSurfaceKind.Dirt => new(0.0015, 0.04, 0.08, 1.3f, 0.03f),
        _ => new(0.004, 0.06, 0.06, 1.6f, 0f)
    };

    private static bool IsSoil(HostSurfaceKind surface) =>
        surface is HostSurfaceKind.Sand or HostSurfaceKind.Gravel or HostSurfaceKind.Dirt or HostSurfaceKind.Grass;

    private sealed class Wheel
    {
        public Node3D? Hub;
        public GpuParticles3D? Smoke, Spray, Dust, Grains, Sheets, Clods, Impacts;
        public ParticleProcessMaterial? DustProcess, GrainProcess, SheetProcess, ClodProcess, ImpactProcess;
        public readonly EmissionParticleBudget SmokeBudget = new(), SteamBudget = new(), SprayBudget = new(), DustBudget = new(),
            GrainBudget = new(), SheetBudget = new(), ClodBudget = new();
        public int Surface = -1;
        public double LastDebrisKg = double.NaN;
        public Vector3 LastContact;
        public bool HasLastContact;
        public int Emitted;
    }

    private readonly Wheel[] _wheels = [new(), new(), new(), new()];
    private readonly float _frontWheelRadius, _rearWheelRadius;
    private readonly Random _random = new(1847);
    private readonly QuadMesh _puffMesh, _litPuffMesh, _grainMesh, _sheetMesh;
    private readonly SphereMesh _clodMesh;
    private GpuParticlesCollisionHeightField3D? _landing;

    private VehicleTireEmissions(float frontWheelRadiusMeters, float wheelRadiusMeters)
    {
        _frontWheelRadius = frontWheelRadiusMeters;
        _rearWheelRadius = wheelRadiusMeters;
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
                ProximityFadeEnabled = true,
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
                ProximityFadeEnabled = true,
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

    public static VehicleTireEmissions Create(float frontWheelRadiusMeters, float wheelRadiusMeters) => new(frontWheelRadiusMeters, wheelRadiusMeters);

    /// <summary>Verification API: number of wheels with all their emitters.</summary>
    public int EquippedWheels => _wheels.Count(wheel => wheel.Smoke is not null && wheel.Spray is not null && wheel.Dust is not null
        && wheel.Grains is not null && wheel.Sheets is not null && wheel.Clods is not null && wheel.Impacts is not null);

    /// <summary>Verification API: particles emitted by this wheel since the last reset.</summary>
    public int EmittedCount(int wheel) => (uint)wheel < _wheels.Length ? _wheels[wheel].Emitted : 0;

    public void AttachWheel(int index, Node3D group, Node3D steering, string wheelName)
    {
        Wheel wheel = _wheels[index];
        wheel.Hub = steering;
        wheel.Smoke = AddEmitter(steering, "TireSmoke", _puffMesh, SmokeMaterial(), 220, 1.8);
        wheel.Spray = AddEmitter(steering, "TireSpray", _puffMesh, SprayMaterial(), 220, 0.9);
        wheel.Dust = AddEmitter(steering, "TireDust", _litPuffMesh, wheel.DustProcess = DustMaterial(), 400, 4.0);
        wheel.Impacts = AddEmitter(steering, "TireImpacts", _litPuffMesh, wheel.ImpactProcess = ImpactMaterial(), 600, 1.4);
        wheel.Grains = AddEmitter(steering, "TireGrains", _grainMesh, wheel.GrainProcess = GrainMaterial(), 12000, 1.8);
        wheel.Grains.SubEmitter = new NodePath("../TireImpacts");
        wheel.Grains.CollisionBaseSize = 0.002f;
        wheel.Sheets = AddEmitter(steering, "TireSheets", _sheetMesh, wheel.SheetProcess = SheetMaterial(), 1500, 0.8);
        wheel.Clods = AddEmitter(steering, "TireClods", _clodMesh, wheel.ClodProcess = ClodMaterial(), 1500, 3.0);
        if (_landing is null)
        {
            _landing = new GpuParticlesCollisionHeightField3D
            {
                Name = "SoilLanding",
                TopLevel = true,
                Size = new Vector3(24f, 8f, 24f),
                Resolution = GpuParticlesCollisionHeightField3D.ResolutionEnum.Resolution512,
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
            wheel.SmokeBudget.Reset();
            wheel.SteamBudget.Reset();
            wheel.SprayBudget.Reset();
            wheel.DustBudget.Reset();
            wheel.GrainBudget.Reset();
            wheel.SheetBudget.Reset();
            wheel.ClodBudget.Reset();
            wheel.LastDebrisKg = double.NaN;
            wheel.HasLastContact = false;
            wheel.Emitted = 0;
        }
        SoilRutField.Instance.Clear();
    }

    public void Present(in VehiclePresentContext context) => Advance(in context.View.Tyres, context.DeltaSeconds);

    /// <summary>One presented frame (verification: a 60 Hz step).</summary>
    internal void Advance(in TyresView tyres) => Advance(in tyres, VerificationStep);

    /// <summary>One presented frame: emits the difference of the counters since the previous one. Nothing when the host publishes no emissions.</summary>
    private void Advance(in TyresView tyres, float deltaSeconds)
    {
        if ((tyres.Presence & (1 << 7)) == 0) return;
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
        SoilRutField ruts = SoilRutField.Instance;
        ruts.Recentre(center);
        for (int wheel = 0; wheel < _wheels.Length; wheel++)
            Emit(_wheels[wheel], wheel < 2 ? _frontWheelRadius : _rearWheelRadius, in tyres.Emissions[wheel], deltaSeconds, ruts);
        ruts.Flush();
    }

    private void Emit(Wheel wheel, float wheelRadius, in TireEmissionView emission, float deltaSeconds, SoilRutField ruts)
    {
        if (wheel.Hub is null) return;
        HostSurfaceKind surface = (HostSurfaceKind)emission.Surface;
        SoilStyle style = StyleOf(surface);
        // Budgets are always read, contact or not, so a counter never accumulates a hidden difference.
        int smoke = wheel.SmokeBudget.Take(emission.RubberSmokeKg, RubberSmokeParticleKg);
        int steam = wheel.SteamBudget.Take(emission.SteamKg, SteamParticleKg);
        int spray = wheel.SprayBudget.Take(emission.WaterSprayKg, WaterSprayParticleKg);
        int dust = wheel.DustBudget.Take(emission.SoilDustKg, SoilDustParticleKg);
        int grains = wheel.GrainBudget.Take(emission.SoilDebrisKg, style.GrainKg, 160);
        int sheets = wheel.SheetBudget.Take(emission.SoilDebrisKg, style.SheetKg, 24);
        int clods = wheel.ClodBudget.Take(emission.SoilDebrisKg, style.ClodKg, 24);
        bool digging = IsSoil(surface) && double.IsFinite(wheel.LastDebrisKg) && emission.SoilDebrisKg > wheel.LastDebrisKg;
        wheel.LastDebrisKg = emission.SoilDebrisKg;

        Vector3 contact = wheel.Hub.GlobalPosition + Vector3.Down * wheelRadius;
        Vector3 velocity = new(emission.EjectionVelocity.X, emission.EjectionVelocity.Y, emission.EjectionVelocity.Z);
        if (!velocity.IsFinite()) velocity = Vector3.Up;
        Vector3 horizontal = new(velocity.X, 0f, velocity.Z);
        float slip = horizontal.Length();
        Vector3 backward = wheel.Hub.GlobalBasis.Z with { Y = 0f };
        Vector3 dir = slip > 0.3f ? horizontal / slip : backward.LengthSquared() > 1e-6f ? backward.Normalized() : Vector3.Back;
        Vector3 side = Vector3.Up.Cross(dir).Normalized();

        if (digging && style.RutDepth > 0f)
        {
            Vector3 from = wheel.HasLastContact && wheel.LastContact.DistanceTo(contact) < 2f ? wheel.LastContact : contact;
            ruts.Stamp(from, contact, -dir, RutHalfWidth, style.RutDepth + 0.025f * Math.Clamp(slip / 10f, 0f, 1f),
                slip * deltaSeconds * 0.004f, 1f - Math.Clamp(slip / 3f, 0f, 1f));
            wheel.LastContact = contact;
            wheel.HasLastContact = true;
        }
        else if (!IsSoil(surface)) wheel.HasLastContact = false;

        if (smoke + steam + spray + dust + grains + sheets + clods == 0) return;
        if (IsSoil(surface) && wheel.Surface != emission.Surface) SetSoilTint(wheel, SoilPalette.For(surface));
        wheel.Surface = emission.Surface;

        Spawn(wheel, wheel.Smoke, smoke, contact, velocity, 0.35f);
        Spawn(wheel, wheel.Smoke, steam, contact, velocity * 0.5f + Vector3.Up * 0.6f, 0.25f);
        Spawn(wheel, wheel.Spray, spray, contact, velocity, 0.6f);
        float speed = MathF.Max(slip, 1.5f);
        for (int i = 0; i < grains; i++)
        {
            Vector3 origin = contact + dir * Range(0.05f, 0.3f) + side * Range(-TreadHalfWidth - 0.03f, TreadHalfWidth + 0.03f)
                + Vector3.Up * (Range(0f, 1f) * Range(0f, 1f) * 0.35f);
            Vector3 v = Throw(dir, speed, 0.35f, 1.1f, 4f, 42f) + new Vector3(Gauss(), Gauss() * 0.5f, Gauss()) * 0.35f;
            wheel.Grains!.EmitParticle(new Transform3D(Basis.Identity, origin), v, Colors.White, Colors.White, EmitFlags);
        }
        for (int i = 0; i < sheets; i++)
        {
            Vector3 origin = contact + dir * Range(0.1f, 0.3f) + side * Range(-TreadHalfWidth, TreadHalfWidth) + Vector3.Up * Range(0.02f, 0.25f);
            wheel.Sheets!.EmitParticle(new Transform3D(Basis.Identity, origin), Throw(dir, speed, 0.45f, 0.95f, 8f, 38f),
                Colors.White, Colors.White, EmitFlags);
        }
        for (int i = 0; i < clods; i++)
        {
            Vector3 origin = contact + dir * 0.18f + side * Range(-TreadHalfWidth, TreadHalfWidth) + Vector3.Up * 0.03f;
            Vector3 axis = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f));
            axis = axis.LengthSquared() > 1e-4f ? axis.Normalized() : Vector3.Up;
            Basis spin = new Basis(axis, Range(0f, Mathf.Tau)).Scaled(Vector3.One * style.ClodScale * Range(0.6f, 2.2f));
            wheel.Clods!.EmitParticle(new Transform3D(spin, origin), Throw(dir, speed, 0.3f, 0.8f, 15f, 45f), Colors.White, Colors.White, ClodFlags);
        }
        for (int i = 0; i < dust; i++)
        {
            Vector3 origin = contact + dir * 0.3f + side * Range(-0.2f, 0.2f) + Vector3.Up * 0.15f;
            Vector3 v = dir * speed * Range(0.1f, 0.35f) + Vector3.Up * Range(0.3f, 1f) + side * Range(-0.5f, 0.5f);
            wheel.Dust!.EmitParticle(new Transform3D(Basis.Identity, origin), v, Colors.White, Colors.White, EmitFlags);
        }
        wheel.Emitted += grains + sheets + clods + dust;
    }

    private static void SetSoilTint(Wheel wheel, Color soil)
    {
        wheel.GrainProcess!.Color = soil;
        wheel.SheetProcess!.Color = soil.Darkened(0.05f);
        wheel.ClodProcess!.Color = soil.Darkened(0.3f);
        wheel.DustProcess!.Color = soil.Lightened(0.2f);
        wheel.ImpactProcess!.Color = soil.Lightened(0.15f);
    }

    private void Spawn(Wheel wheel, GpuParticles3D? emitter, int count, Vector3 origin, Vector3 velocity, float spread)
    {
        if (emitter is null) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 jitter = new(Jitter(), Jitter() * 0.6f, Jitter());
            emitter.EmitParticle(new Transform3D(Basis.Identity, origin + jitter * 0.04f), velocity + jitter * spread * (1f + velocity.Length() * 0.2f),
                Colors.White, Colors.White, EmitFlags);
        }
        wheel.Emitted += count;
    }

    /// <summary>Throw velocity: along the slip direction, at a random elevation (degrees) and a small random azimuth.</summary>
    private Vector3 Throw(Vector3 dir, float speed, float minScale, float maxScale, float minElevation, float maxElevation)
    {
        float elevation = Mathf.DegToRad(Range(minElevation, maxElevation));
        float s = speed * Range(minScale, maxScale);
        Vector3 h = dir.Rotated(Vector3.Up, Range(-0.3f, 0.3f));
        return h * MathF.Cos(elevation) * s + Vector3.Up * MathF.Sin(elevation) * s;
    }

    private float Jitter() => (float)(_random.NextDouble() * 2.0 - 1.0);
    private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

    private float Gauss()
    {
        double u = 1.0 - _random.NextDouble(), v = _random.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * v));
    }

    private static GpuParticles3D AddEmitter(Node3D parent, string name, Mesh mesh, ParticleProcessMaterial process, int amount, double lifetime)
    {
        GpuParticles3D emitter = new()
        {
            Name = name,
            Amount = amount,
            Lifetime = lifetime,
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

    private static CurveTexture Expansion(float start, float mid, float end)
    {
        Curve curve = new() { MaxValue = 4f };
        curve.AddPoint(new Vector2(0f, start));
        curve.AddPoint(new Vector2(0.35f, mid));
        curve.AddPoint(new Vector2(1f, end));
        return new CurveTexture { Curve = curve };
    }

    private static GradientTexture1D Fade(float peak)
    {
        Gradient opacity = new()
        {
            Offsets = [0f, 0.10f, 0.35f, 0.7f, 1f],
            Colors = [new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, peak), new Color(1f, 1f, 1f, peak * 0.7f),
                new Color(1f, 1f, 1f, peak * 0.27f), new Color(1f, 1f, 1f, 0f)]
        };
        return new GradientTexture1D { Gradient = opacity };
    }

    private static GradientTexture1D Shades(float low, float high) => new()
    {
        Gradient = new Gradient { Offsets = [0f, 1f], Colors = [new Color(low, low, low), new Color(high, high, high)] }
    };

    private static ParticleProcessMaterial SmokeMaterial() => new()
    {
        Gravity = new Vector3(0f, 0.7f, 0f), DampingMin = 0.8f, DampingMax = 1.6f,
        ScaleMin = 0.5f, ScaleMax = 0.9f, ScaleCurve = Expansion(0.4f, 1.6f, 3.2f), ColorRamp = Fade(0.8f),
        AngleMin = -180f, AngleMax = 180f, AngularVelocityMin = -20f, AngularVelocityMax = 20f, LifetimeRandomness = 0.3f
    };

    private static ParticleProcessMaterial SprayMaterial() => new()
    {
        Gravity = new Vector3(0f, -4f, 0f), DampingMin = 0.5f, DampingMax = 1.2f, Color = new Color(0.92f, 0.96f, 1f),
        ScaleMin = 0.35f, ScaleMax = 0.7f, ScaleCurve = Expansion(0.5f, 1.2f, 1.8f), ColorRamp = Fade(0.45f),
        AngleMin = -180f, AngleMax = 180f, LifetimeRandomness = 0.3f
    };

    private static ParticleProcessMaterial DustMaterial() => new()
    {
        Gravity = new Vector3(0f, 0.15f, 0f), DampingMin = 1.2f, DampingMax = 2.4f,
        ScaleMin = 0.35f, ScaleMax = 0.8f, ScaleCurve = Expansion(0.25f, 1.5f, 3.6f), ColorRamp = Fade(0.28f),
        AngleMin = -180f, AngleMax = 180f, AngularVelocityMin = -15f, AngularVelocityMax = 15f, LifetimeRandomness = 0.3f
    };

    private static ParticleProcessMaterial ImpactMaterial() => new()
    {
        Gravity = new Vector3(0f, 0.1f, 0f), DampingMin = 0.5f, DampingMax = 1f,
        ScaleMin = 0.12f, ScaleMax = 0.3f, ScaleCurve = Expansion(0.4f, 1f, 2f), ColorRamp = Fade(0.06f),
        AngleMin = -180f, AngleMax = 180f
    };

    private static ParticleProcessMaterial GrainMaterial() => new()
    {
        Gravity = new Vector3(0f, -9.81f, 0f), DampingMin = 0.5f, DampingMax = 4f, ParticleFlagAlignY = true,
        ScaleMin = 0.5f, ScaleMax = 1.8f, LifetimeRandomness = 0.3f, ColorInitialRamp = Shades(0.7f, 1.2f),
        CollisionMode = ParticleProcessMaterial.CollisionModeEnum.HideOnContact,
        SubEmitterMode = ParticleProcessMaterial.SubEmitterModeEnum.AtCollision, SubEmitterAmountAtCollision = 1
    };

    private static ParticleProcessMaterial SheetMaterial() => new()
    {
        Gravity = new Vector3(0f, -9.81f, 0f), DampingMin = 1f, DampingMax = 3f, ParticleFlagAlignY = true,
        ScaleMin = 0.6f, ScaleMax = 1.5f, ScaleCurve = Expansion(0.5f, 1f, 1.5f), ColorRamp = Fade(0.85f),
        ColorInitialRamp = Shades(0.8f, 1.1f), LifetimeRandomness = 0.3f,
        CollisionMode = ParticleProcessMaterial.CollisionModeEnum.HideOnContact
    };

    private static ParticleProcessMaterial ClodMaterial()
    {
        Curve shrink = new();
        shrink.AddPoint(new Vector2(0f, 1f));
        shrink.AddPoint(new Vector2(0.85f, 1f));
        shrink.AddPoint(new Vector2(1f, 0f));
        return new ParticleProcessMaterial
        {
            Gravity = new Vector3(0f, -9.81f, 0f), ScaleCurve = new CurveTexture { Curve = shrink }, ColorInitialRamp = Shades(0.75f, 1.15f),
            CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid, CollisionBounce = 0.12f, CollisionFriction = 0.9f,
            CollisionUseScale = true
        };
    }

    private static ImageTexture CreatePuffTexture()
    {
        const int size = 128;
        using Image image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        using FastNoiseLite noise = new() { Seed = 1847, Frequency = 0.038f };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 uv = new Vector2(x, y) * (2f / (size - 1)) - Vector2.One;
                float radius = uv.Length();
                float swirls = noise.GetNoise2D(x, y);
                float detail = noise.GetNoise2D(x * 2.8f + 41f, y * 2.8f);
                float silhouette = 1f - Mathf.SmoothStep(0.22f, 0.89f, radius - swirls * 0.44f);
                float edges = 1f - Mathf.SmoothStep(0.78f, 1f, radius);
                float density = Mathf.Clamp(0.67f + swirls * 0.62f + detail * 0.23f, 0f, 1f);
                float tone = 0.90f + swirls * 0.12f;
                image.SetPixel(x, y, new Color(tone, tone, tone, silhouette * edges * density));
            }
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Clump of grains for the sheets: blurred dots in an elliptic envelope, denser at the centre.</summary>
    private static ImageTexture CreateSpeckleTexture()
    {
        const int size = 128;
        float[] density = new float[size * size];
        Random random = new(77);
        for (int n = 0; n < 2600; n++)
        {
            double u1 = 1.0 - random.NextDouble(), u2 = random.NextDouble(), r = Math.Sqrt(-2.0 * Math.Log(u1));
            float ux = (float)(r * Math.Cos(2.0 * Math.PI * u2)) * 0.33f, uy = (float)(r * Math.Sin(2.0 * Math.PI * u2)) * 0.36f;
            if (MathF.Abs(ux) > 0.95f || MathF.Abs(uy) > 0.95f) continue;
            int cx = (int)((ux * 0.5f + 0.5f) * (size - 1)), cy = (int)((uy * 0.5f + 0.5f) * (size - 1));
            float a = 0.25f + (float)random.NextDouble() * 0.45f;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = Math.Clamp(cx + dx, 0, size - 1), y = Math.Clamp(cy + dy, 0, size - 1);
                density[y * size + x] += a * (dx == 0 && dy == 0 ? 1f : 0.35f);
            }
        }
        using Image image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 uv = new Vector2(x, y) * (2f / (size - 1)) - Vector2.One;
            float envelope = 1f - Mathf.SmoothStep(0.55f, 1f, uv.Length());
            float v = Math.Clamp(density[y * size + x], 0f, 1f) * envelope;
            image.SetPixel(x, y, new Color(1f, 1f, 1f, v * 0.8f + 0.12f * envelope * envelope));
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
