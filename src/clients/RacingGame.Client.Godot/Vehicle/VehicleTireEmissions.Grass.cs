using Godot;
using RacingGame.Client.Godot.Track;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Herbe : passage des roues dans <see cref="GrassDamageField"/> (brins couchés, arrachés quand la roue patine), mottes de
/// terre et de gazon qui rebondissent, lambeaux de brins qui tournoient et retombent lentement, peu de poussière au sec,
/// gerbes de boue quand le sol hors piste est très mouillé.
/// </summary>
internal sealed partial class VehicleTireEmissions
{
    private const string DebrisShaderPath = "res://Vehicle/GrassDebris.gdshader";
    private const float MuddyWetness = 0.35f, GrassHalfWidth = 0.15f, GrassSlipSeconds = 0.25f;
    /// <summary>Au sec, la poussière de l'herbe est trois fois moins dense que celle des sols nus.</summary>
    private const double GrassDustParticleKg = SoilDustParticleKg * 3.0;

    private static readonly Color Earth = new(0.30f, 0.22f, 0.14f), Mud = new(0.19f, 0.14f, 0.09f);

    private ShaderMaterial? _turfDraw;
    private SphereMesh? _turfMesh;
    private QuadMesh? _shredMesh;

    private void AttachGrass(Wheel wheel, Node3D steering)
    {
        if (_turfMesh is null || _shredMesh is null)
        {
            Shader shader = GD.Load<Shader>(DebrisShaderPath);
            _turfDraw = new ShaderMaterial { Shader = shader };
            _turfMesh = new SphereMesh { Radius = 0.011f, Height = 0.013f, RadialSegments = 7, Rings = 4, Material = _turfDraw };
            ShaderMaterial shredDraw = new() { Shader = shader };
            shredDraw.SetShaderParameter("shred", true);
            _shredMesh = new QuadMesh { Size = new Vector2(0.01f, 0.07f), Material = shredDraw };
        }
        wheel.Turf = AddEmitter(steering, "TireTurf", _turfMesh, wheel.TurfProcess = TurfMaterial(), 400, 3.0);
        wheel.Turf.DrawOrder = GpuParticles3D.DrawOrderEnum.Index;
        wheel.Shreds = AddEmitter(steering, "TireShreds", _shredMesh, wheel.ShredProcess = ShredMaterial(), 3000, 2.4);
        wheel.Shreds.DrawOrder = GpuParticles3D.DrawOrderEnum.Index;
    }

    /// <summary>Un passage sur l'herbe : couchée dans le sens du déplacement, arrachée selon la vitesse de glissement.</summary>
    private static void DamageGrass(GrassDamageField grass, Wheel wheel, Vector3 from, Vector3 contact, float slip, float deltaSeconds)
    {
        Vector3 travel = (contact - from) with { Y = 0f };
        if (travel.LengthSquared() < 1e-5f) travel = -wheel.Hub!.GlobalBasis.Z with { Y = 0f };
        // Glissement lissé : les pulsations de l'ABS laisseraient sinon une file de taches isolées.
        wheel.GrassSlip += (slip - wheel.GrassSlip) * (1f - MathF.Exp(-deltaSeconds / GrassSlipSeconds));
        slip = wheel.GrassSlip;
        float soft = 1f + 0.5f * WeatherLook.OffRoadWetness;
        float tear = Math.Clamp((slip - 2f) / 6f * soft, 0f, 1f) * 0.85f;
        float dig = Math.Clamp((slip - 1.5f) / 8f * soft, 0f, 1f) * deltaSeconds * 1.5f;
        grass.Stamp(from, contact, travel, GrassHalfWidth, 0.92f, tear, dig);
    }

    /// <summary>Vitesse de lancer sur l'herbe : même sans patinage, un pneu rapide arrache et soulève (la composante
    /// verticale de l'éjection publiée croît avec la vitesse de la bande).</summary>
    private static float GrassThrowSpeed(float speed, Vector3 ejection) => MathF.Max(speed, Math.Clamp(ejection.Y * 0.7f, 0f, 5f));

    private void EmitShreds(Wheel wheel, int count, Vector3 contact, Vector3 dir, Vector3 side, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 origin = contact + dir * Range(0.02f, 0.35f) + side * Range(-TreadHalfWidth, TreadHalfWidth) + Vector3.Up * Range(0.02f, 0.15f);
            Vector3 v = Throw(dir, speed, 0.3f, 1f, 20f, 68f) + new Vector3(Gauss(), Gauss() * 0.5f, Gauss()) * 0.5f;
            wheel.Shreds!.EmitParticle(new Transform3D(Basis.Identity, origin), v, Colors.White, Colors.White, EmitFlags);
        }
    }

    /// <summary>Teintes des projections d'herbe d'une roue : terre ou boue, gazon et brins à la teinte du circuit.</summary>
    private void SetGrassTint(Wheel wheel, bool muddy)
    {
        Color turf = SoilPalette.For(HostSurfaceKind.Grass);
        Color soil = muddy ? Mud : Earth;
        Color blade = new(turf.R, MathF.Min(turf.G * 1.2f, 1f), turf.B * 0.75f);
        wheel.GrainProcess!.Color = soil;
        wheel.SheetProcess!.Color = soil.Darkened(0.1f);
        wheel.TurfProcess!.Color = soil;
        wheel.TurfProcess.CollisionBounce = muddy ? 0.08f : 0.42f;
        wheel.ShredProcess!.Color = blade;
        wheel.DustProcess!.Color = soil.Lightened(0.35f);
        // Les bouffées à l'impact des grains sont de la poussière : discrètes sur l'herbe, absentes dans la boue.
        wheel.ImpactProcess!.Color = soil.Lightened(0.3f) with { A = muddy ? 0f : 0.4f };
        _turfDraw?.SetShaderParameter("turf_color", turf.Darkened(0.25f));
    }

    private static CurveTexture ShrinkAtEnd()
    {
        Curve shrink = new();
        shrink.AddPoint(new Vector2(0f, 1f));
        shrink.AddPoint(new Vector2(0.85f, 1f));
        shrink.AddPoint(new Vector2(1f, 0f));
        return new CurveTexture { Curve = shrink };
    }

    private static ParticleProcessMaterial TurfMaterial() => new()
    {
        Gravity = new Vector3(0f, -9.81f, 0f), DampingMin = 0.1f, DampingMax = 0.8f,
        ScaleCurve = ShrinkAtEnd(), ColorInitialRamp = Shades(0.7f, 1.15f), LifetimeRandomness = 0.2f,
        CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid, CollisionBounce = 0.42f, CollisionFriction = 0.6f,
        CollisionUseScale = true
    };

    // Traînée forte mais inférieure à la pesanteur : le lambeau perd vite son élan puis descend en flottant.
    private static ParticleProcessMaterial ShredMaterial() => new()
    {
        Gravity = new Vector3(0f, -9.81f, 0f), DampingMin = 7.2f, DampingMax = 9f,
        ScaleMin = 0.6f, ScaleMax = 1.5f, ScaleCurve = ShrinkAtEnd(), ColorInitialRamp = Shades(0.75f, 1.25f), LifetimeRandomness = 0.3f,
        CollisionMode = ParticleProcessMaterial.CollisionModeEnum.HideOnContact
    };
}
