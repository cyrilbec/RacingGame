using Godot;

namespace RacingGame.Client.Vehicle;

/// <summary>Shares the dust mesh and particle settings across a car's four wheels.</summary>
internal sealed class WheelDust
{
    private readonly QuadMesh _mesh = new()
    {
        Size = new Vector2(1.35f, 1.10f),
        Material = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.69f, 0.58f, 0.45f),
            AlbedoTexture = CreateDustTexture(),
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

    private readonly ParticleProcessMaterial _process = CreateProcessMaterial();

    public GpuParticles3D AddEmitter(Node3D hub, float wheelRadius)
    {
        GpuParticles3D emitter = new()
        {
            Name = "Dust",
            Amount = 120,
            AmountRatio = 0f,
            Lifetime = 1.55,
            LocalCoords = false,
            Emitting = false,
            DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-48f, -8f, -48f), new Vector3(96f, 18f, 96f)),
            ProcessMaterial = _process,
            DrawPass1 = _mesh,
            Position = new Vector3(0f, -wheelRadius + 0.09f, 0.18f)
        };
        hub.AddChild(emitter);
        return emitter;
    }

    public static void UpdateEmission(GpuParticles3D emitter, float slipRatio, float speed, float surfaceWeight)
    {
        float slip = float.IsFinite(slipRatio) ? MathF.Abs(slipRatio) : 0f;
        float intensity = Math.Clamp((slip - 0.015f) * 3f, 0f, 1f) * Math.Clamp(speed / 8f, 0f, 1f) * surfaceWeight;
        emitter.AmountRatio = intensity;
        emitter.Emitting = intensity > 0.025f;
    }

    private static ParticleProcessMaterial CreateProcessMaterial()
    {
        Curve expansion = new() { MaxValue = 2f };
        expansion.AddPoint(new Vector2(0f, 0.24f));
        expansion.AddPoint(new Vector2(0.35f, 0.85f));
        expansion.AddPoint(new Vector2(1f, 1.55f));

        Gradient opacity = new()
        {
            Offsets = [0f, 0.10f, 0.32f, 0.7f, 1f],
            Colors = [new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.48f),
                new Color(1f, 1f, 1f, 0.34f), new Color(1f, 1f, 1f, 0.13f), new Color(1f, 1f, 1f, 0f)]
        };

        return new ParticleProcessMaterial
        {
            Direction = new Vector3(0f, 0.32f, 1f),
            Spread = 33f,
            InitialVelocityMin = 0.9f,
            InitialVelocityMax = 2.8f,
            Gravity = new Vector3(0f, 0.50f, 0f),
            DampingMin = 0.30f,
            DampingMax = 0.85f,
            ScaleMin = 0.72f,
            ScaleMax = 1.35f,
            ScaleCurve = new CurveTexture { Curve = expansion },
            ColorRamp = new GradientTexture1D { Gradient = opacity },
            AngleMin = -180f,
            AngleMax = 180f,
            AngularVelocityMin = -26f,
            AngularVelocityMax = 26f,
            LifetimeRandomness = 0.28f,
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(0.11f, 0.035f, 0.10f)
        };
    }

    private static ImageTexture CreateDustTexture()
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
