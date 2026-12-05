using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Rain falling around the camera: GPU particles drawn as streaks in a box of <see cref="BoxMeters"/> centred on the camera, their number
/// proportional to the intensity (<see cref="MaxParticles"/> at 100), tilted by the velocity of the air relative to the camera (the fall
/// speed minus the camera's own velocity). The emitter follows the camera without turning; the particles live in its frame, so they cross
/// the box at the relative velocity. No drop is drawn inside the box of the car body (cabin, bodywork).
/// </summary>
internal sealed partial class RainParticles : Node3D
{
    internal const float BoxMeters = 30f;
    internal const int DefaultMaxParticles = 20000;
    private const float FallSpeedMps = 9f, MinLifetimeSeconds = 0.12f, MaxLifetimeSeconds = 3.5f, StreakSecondsOfMotion = 1f / 40f;
    private const float MinStreakMeters = 0.3f, MaxStreakMeters = 2.2f;

    private const string StreakShader = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_never, unshaded, shadows_disabled, skip_vertex_transform, cull_disabled;
        uniform vec3 rain_direction = vec3(0.0, -1.0, 0.0);
        uniform float streak_length = 0.5;
        uniform float streak_width = 0.010;
        uniform vec4 streak_color : source_color = vec4(0.78, 0.84, 0.92, 0.32);
        uniform mat4 car_from_world = mat4(1.0);
        uniform vec3 reject_center = vec3(0.0);
        uniform vec3 reject_half = vec3(0.0);
        uniform int roof_count = 0;
        uniform vec4 roof_axis[16];                       // centre X, centre Z, direction X, direction Z
        uniform vec4 roof_size[16];                       // demi-longueur, demi-largeur, biais, hauteur de la sous-face
        varying float inside;
        void vertex() {
        	vec3 world_center = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
        	vec3 car_center = (car_from_world * vec4(world_center, 1.0)).xyz - reject_center;
        	inside = all(lessThan(abs(car_center), reject_half)) ? 1.0 : 0.0;
        	for (int i = 0; i < roof_count; i++) {
        		vec2 offset = world_center.xz - roof_axis[i].xy;
        		float side = dot(offset, vec2(roof_axis[i].w, -roof_axis[i].z));
        		float along = dot(offset, roof_axis[i].zw) - roof_size[i].z * side;
        		if (abs(along) < roof_size[i].x && abs(side) < roof_size[i].y && world_center.y < roof_size[i].w) {
        			inside = 1.0;
        		}
        	}
        	vec3 center = (VIEW_MATRIX * vec4(world_center, 1.0)).xyz;
        	vec3 axis = normalize((VIEW_MATRIX * vec4(rain_direction, 0.0)).xyz);
        	vec3 side = cross(axis, normalize(center));
        	side = length(side) > 1e-4 ? normalize(side) : vec3(1.0, 0.0, 0.0);
        	VERTEX = center + side * VERTEX.x * streak_width + axis * VERTEX.y * streak_length;
        }
        void fragment() {
        	if (inside > 0.5) {
        		discard;
        	}
        	float across = 1.0 - abs(UV.x * 2.0 - 1.0);
        	float along = smoothstep(0.0, 0.35, UV.y) * smoothstep(1.0, 0.65, UV.y);
        	ALBEDO = streak_color.rgb;
        	ALPHA = streak_color.a * across * along;
        }
        """;

    private static readonly StringName UniformDirection = "rain_direction", UniformLength = "streak_length", UniformCarFromWorld = "car_from_world",
        UniformCenter = "reject_center", UniformHalf = "reject_half";

    private readonly GpuParticles3D _particles;
    private readonly ParticleProcessMaterial _process;
    private readonly ShaderMaterial _material;
    private float _intensity;
    private Vector3 _lastRelative = Vector3.Inf;

    /// <summary>Number of particles at intensity 100; the count drawn is proportional to the intensity.</summary>
    internal int MaxParticles { get; }
    internal int ActiveParticles => (int)MathF.Round(MaxParticles * _particles.AmountRatio);
    internal bool Raining => _particles.Emitting;
    internal float Intensity01 => _intensity;
    internal Vector3 StreakDirection => (Vector3)_material.GetShaderParameter(UniformDirection);

    internal RainParticles(int maxParticles = DefaultMaxParticles)
    {
        Name = "RainParticles";
        MaxParticles = Math.Clamp(maxParticles, 100, 200000);
        _material = new ShaderMaterial { Shader = new Shader { Code = StreakShader } };
        _process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = Vector3.One * (BoxMeters * 0.5f),
            Gravity = Vector3.Zero,
            Direction = Vector3.Down,
            Spread = 0f,
            InitialVelocityMin = FallSpeedMps,
            InitialVelocityMax = FallSpeedMps
        };
        _particles = new GpuParticles3D
        {
            Name = "Streaks",
            Amount = MaxParticles,
            AmountRatio = 0f,
            Lifetime = BoxMeters / FallSpeedMps,
            Preprocess = BoxMeters / FallSpeedMps,
            LocalCoords = true,
            Emitting = false,
            Visible = false,
            ProcessMaterial = _process,
            DrawPass1 = new QuadMesh { Size = Vector2.One, Material = _material },
            VisibilityAabb = new Aabb(Vector3.One * (-BoxMeters), Vector3.One * (BoxMeters * 2f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_particles);
        ShelterUnderpasses();
    }

    /// <summary>Aucune goutte sous les ouvrages du circuit chargé (<see cref="WorldEnvironmentBuilder.Underpasses"/>).</summary>
    private void ShelterUnderpasses()
    {
        var passes = WorldEnvironmentBuilder.Underpasses;
        var axes = new Vector4[WorldEnvironmentBuilder.MaxUnderpasses];
        var sizes = new Vector4[WorldEnvironmentBuilder.MaxUnderpasses];
        for (int i = 0; i < passes.Count; i++)
        {
            var pass = passes[i];
            axes[i] = new Vector4(pass.Center.X, pass.Center.Z, pass.Forward.X, pass.Forward.Z);
            sizes[i] = new Vector4(0.5f * pass.Length, 0.5f * pass.Width, pass.Skew, pass.Center.Y + pass.Ceiling);
        }
        _material.SetShaderParameter("roof_count", passes.Count);
        _material.SetShaderParameter("roof_axis", axes);
        _material.SetShaderParameter("roof_size", sizes);
    }

    /// <summary>
    /// Places the box on the camera and sets the count and the tilt.
    /// </summary>
    /// <param name="intensity01">Rain intensity, 0 to 1 (0 hides everything and stops the emitter).</param>
    /// <param name="cameraVelocity">Velocity of the camera in the world (m/s).</param>
    internal void Present(Vector3 cameraPosition, Vector3 cameraVelocity, float intensity01, Transform3D carFromWorld, Vector3 rejectCenter, Vector3 rejectHalf)
    {
        _intensity = float.IsFinite(intensity01) ? Math.Clamp(intensity01, 0f, 1f) : 0f;
        bool raining = _intensity > 0.001f;
        if (_particles.Emitting != raining)
        {
            _particles.Emitting = raining;
            _particles.Visible = raining;
        }
        if (!raining) return;
        GlobalPosition = cameraPosition;
        _particles.AmountRatio = _intensity;
        Vector3 relative = new Vector3(0f, -FallSpeedMps, 0f) - cameraVelocity;
        float speed = MathF.Max(relative.Length(), 1e-3f);
        if (!_lastRelative.IsFinite() || (relative - _lastRelative).LengthSquared() > 0.04f * 0.04f * speed * speed)
        {
            _lastRelative = relative;
            Vector3 direction = relative / speed;
            _process.Direction = direction;
            _process.InitialVelocityMin = _process.InitialVelocityMax = speed;
            _particles.Lifetime = Math.Clamp(BoxMeters / speed, MinLifetimeSeconds, MaxLifetimeSeconds);
            _material.SetShaderParameter(UniformDirection, direction);
            _material.SetShaderParameter(UniformLength, Math.Clamp(speed * StreakSecondsOfMotion, MinStreakMeters, MaxStreakMeters));
        }
        _material.SetShaderParameter(UniformCarFromWorld, new Projection(carFromWorld));
        _material.SetShaderParameter(UniformCenter, rejectCenter);
        _material.SetShaderParameter(UniformHalf, rejectHalf);
    }
}
