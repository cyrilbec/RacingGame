using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Vehicle;

/// <summary>
/// Draws the tire emissions of each wheel (rubber smoke, steam, water spray, dust, debris) from the published cumulative
/// masses only: the solver decides what is emitted and where, this class turns the mass difference between two images into
/// particles (<see cref="EmissionParticleBudget"/>). It queries no surface and tests no slip. The only per-surface data is the colour table.
/// </summary>
internal sealed class VehicleTireEmissions : IVehicleVisualExtension
{
    // Mass per particle (kg), initial values to tune in game (see docs/plans/13-fumee-pneus/contrat-publication.md).
    private const double RubberSmokeParticleKg = 0.00015, SteamParticleKg = 0.002, WaterSprayParticleKg = 0.2,
        SoilDustParticleKg = 0.002, SoilDebrisParticleKg = 0.03;
    private const uint EmitFlags = (uint)(GpuParticles3D.EmitFlags.Position | GpuParticles3D.EmitFlags.Velocity | GpuParticles3D.EmitFlags.Color);

    private sealed class Wheel
    {
        public Node3D? Hub;
        public GpuParticles3D? Smoke, Spray, Dust, Debris;
        public readonly EmissionParticleBudget SmokeBudget = new(), SteamBudget = new(), SprayBudget = new(), DustBudget = new(), DebrisBudget = new();
        public int Emitted;
    }

    private readonly Wheel[] _wheels = [new(), new(), new(), new()];
    private readonly float _frontWheelRadius, _rearWheelRadius;
    private readonly Random _random = new(1847);
    private readonly QuadMesh _puffMesh;
    private readonly BoxMesh _debrisMesh;

    private VehicleTireEmissions(float frontWheelRadiusMeters, float wheelRadiusMeters)
    {
        _frontWheelRadius = frontWheelRadiusMeters;
        _rearWheelRadius = wheelRadiusMeters;
        _puffMesh = new QuadMesh
        {
            Size = new Vector2(1.0f, 1.0f),
            Material = new StandardMaterial3D
            {
                AlbedoTexture = CreatePuffTexture(),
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
        _debrisMesh = new BoxMesh
        {
            Size = new Vector3(0.025f, 0.025f, 0.025f),
            Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true }
        };
    }

    public static VehicleTireEmissions Create(float frontWheelRadiusMeters, float wheelRadiusMeters) => new(frontWheelRadiusMeters, wheelRadiusMeters);

    /// <summary>Verification API: number of wheels with their four emitters.</summary>
    public int EquippedWheels => _wheels.Count(wheel => wheel.Smoke is not null && wheel.Spray is not null && wheel.Dust is not null && wheel.Debris is not null);

    /// <summary>Verification API: particles emitted by this wheel since the last reset.</summary>
    public int EmittedCount(int wheel) => (uint)wheel < _wheels.Length ? _wheels[wheel].Emitted : 0;

    public void AttachWheel(int index, Node3D group, Node3D steering, string wheelName)
    {
        Wheel wheel = _wheels[index];
        wheel.Hub = steering;
        wheel.Smoke = AddEmitter(steering, "TireSmoke", _puffMesh, SmokeMaterial(), 220, 1.8);
        wheel.Spray = AddEmitter(steering, "TireSpray", _puffMesh, SprayMaterial(), 220, 0.9);
        wheel.Dust = AddEmitter(steering, "TireDust", _puffMesh, DustMaterial(), 220, 1.55);
        wheel.Debris = AddEmitter(steering, "TireDebris", _debrisMesh, DebrisMaterial(), 160, 0.9);
    }

    public void Reset()
    {
        foreach (Wheel wheel in _wheels)
        {
            wheel.SmokeBudget.Reset();
            wheel.SteamBudget.Reset();
            wheel.SprayBudget.Reset();
            wheel.DustBudget.Reset();
            wheel.DebrisBudget.Reset();
            wheel.Emitted = 0;
        }
    }

    public void Present(in VehiclePresentContext context) => Advance(in context.View.Tyres);

    /// <summary>One presented frame: emits the difference of the counters since the previous one. Nothing when the host publishes no emissions.</summary>
    internal void Advance(in TyresView tyres)
    {
        if ((tyres.Presence & (1 << 7)) == 0) return;
        for (int wheel = 0; wheel < _wheels.Length; wheel++) Emit(_wheels[wheel], wheel < 2 ? _frontWheelRadius : _rearWheelRadius, in tyres.Emissions[wheel]);
    }

    private void Emit(Wheel wheel, float wheelRadius, in TireEmissionView emission)
    {
        if (wheel.Hub is null) return;
        // Budgets are always read, contact or not, so a counter never accumulates a hidden difference.
        int smoke = wheel.SmokeBudget.Take(emission.RubberSmokeKg, RubberSmokeParticleKg);
        int steam = wheel.SteamBudget.Take(emission.SteamKg, SteamParticleKg);
        int spray = wheel.SprayBudget.Take(emission.WaterSprayKg, WaterSprayParticleKg);
        int dust = wheel.DustBudget.Take(emission.SoilDustKg, SoilDustParticleKg);
        int debris = wheel.DebrisBudget.Take(emission.SoilDebrisKg, SoilDebrisParticleKg);
        if (smoke + steam + spray + dust + debris == 0) return;

        Vector3 origin = wheel.Hub.GlobalPosition + Vector3.Down * wheelRadius;
        Vector3 velocity = new(emission.EjectionVelocity.X, emission.EjectionVelocity.Y, emission.EjectionVelocity.Z);
        if (!velocity.IsFinite()) velocity = Vector3.Up;
        Color soil = SoilColor(emission.Surface);
        Spawn(wheel, wheel.Smoke, smoke, origin, velocity, new Color(0.78f, 0.78f, 0.80f, 0.9f), 0.35f);
        Spawn(wheel, wheel.Smoke, steam, origin, velocity * 0.5f + Vector3.Up * 0.6f, new Color(1f, 1f, 1f, 0.55f), 0.25f);
        Spawn(wheel, wheel.Spray, spray, origin, velocity, new Color(0.92f, 0.96f, 1f, 0.45f), 0.6f);
        Spawn(wheel, wheel.Dust, dust, origin, velocity, soil, 0.5f);
        Spawn(wheel, wheel.Debris, debris, origin, velocity, soil.Darkened(0.35f), 0.4f);
    }

    private void Spawn(Wheel wheel, GpuParticles3D? emitter, int count, Vector3 origin, Vector3 velocity, Color color, float spread)
    {
        if (emitter is null) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 jitter = new(Jitter(), Jitter() * 0.6f, Jitter());
            emitter.EmitParticle(new Transform3D(Basis.Identity, origin + jitter * 0.04f), velocity + jitter * spread * (1f + velocity.Length() * 0.2f),
                color, Colors.White, EmitFlags);
        }
        wheel.Emitted += count;
    }

    private float Jitter() => (float)(_random.NextDouble() * 2.0 - 1.0);

    /// <summary>The only per-surface data of the client: the colour of the dust and debris thrown by each surface.</summary>
    private static Color SoilColor(int surface) => (HostSurfaceKind)surface switch
    {
        HostSurfaceKind.Dirt => new Color(0.69f, 0.58f, 0.45f, 0.8f),
        HostSurfaceKind.Gravel => new Color(0.62f, 0.58f, 0.52f, 0.8f),
        HostSurfaceKind.Sand => new Color(0.80f, 0.72f, 0.52f, 0.8f),
        HostSurfaceKind.Grass => new Color(0.46f, 0.43f, 0.30f, 0.7f),
        HostSurfaceKind.TarmacWet => new Color(0.45f, 0.45f, 0.47f, 0.6f),
        _ => new Color(0.60f, 0.60f, 0.60f, 0.6f)
    };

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

    private static ParticleProcessMaterial SmokeMaterial() => new()
    {
        Gravity = new Vector3(0f, 0.7f, 0f), DampingMin = 0.8f, DampingMax = 1.6f,
        ScaleMin = 0.5f, ScaleMax = 0.9f, ScaleCurve = Expansion(0.4f, 1.6f, 3.2f), ColorRamp = Fade(0.8f),
        AngleMin = -180f, AngleMax = 180f, AngularVelocityMin = -20f, AngularVelocityMax = 20f, LifetimeRandomness = 0.3f
    };

    private static ParticleProcessMaterial SprayMaterial() => new()
    {
        Gravity = new Vector3(0f, -4f, 0f), DampingMin = 0.5f, DampingMax = 1.2f,
        ScaleMin = 0.35f, ScaleMax = 0.7f, ScaleCurve = Expansion(0.5f, 1.2f, 1.8f), ColorRamp = Fade(0.7f),
        AngleMin = -180f, AngleMax = 180f, LifetimeRandomness = 0.3f
    };

    private static ParticleProcessMaterial DustMaterial() => new()
    {
        Gravity = new Vector3(0f, 0.5f, 0f), DampingMin = 0.3f, DampingMax = 0.85f,
        ScaleMin = 0.72f, ScaleMax = 1.35f, ScaleCurve = Expansion(0.24f, 0.85f, 1.55f), ColorRamp = Fade(0.55f),
        AngleMin = -180f, AngleMax = 180f, AngularVelocityMin = -26f, AngularVelocityMax = 26f, LifetimeRandomness = 0.28f
    };

    private static ParticleProcessMaterial DebrisMaterial() => new()
    {
        Gravity = new Vector3(0f, -9.81f, 0f), ScaleMin = 0.6f, ScaleMax = 1.4f,
        AngleMin = -180f, AngleMax = 180f, LifetimeRandomness = 0.3f
    };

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
}
