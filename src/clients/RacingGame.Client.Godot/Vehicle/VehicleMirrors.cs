using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Working mirrors for a vehicle model. Every mesh under the nodes named by <c>visual.nodes.centerMirror</c> (interior mirror)
/// and <c>visual.nodes.sideMirrors</c> (door mirrors) gets a <see cref="SubViewport"/>. A mirror has a role (<see cref="MirrorRole"/>:
/// centre or door) and a rendering (<see cref="MirrorRendering"/>: reflection or camera screen), which are independent.
/// A reflection renders the scene from the viewer's eye reflected across the mirror plane, then projects the image back onto
/// the mirror quad with that camera's view-projection. The door mirrors are always reflections, aimed from the resting eye and
/// turned by the user's adjustments. The central mirror follows <c>visual.centerMirrorMode</c>: <c>"mirror"</c> (default) is a
/// reflection that keeps the orientation of its mesh (no adjustment; its camera looks along the mirror normal with an off-axis
/// frustum whose near plane is the glass plane, so the housing is clipped), <c>"camera"</c> is a screen showing a rear camera (not a
/// reflection of the eye, image not flipped). A mirror is only rendered while <see cref="Present"/> is called with
/// <c>active: true</c>; otherwise the model's own material is kept. The mirror quads sit on <see cref="MirrorLayer"/>, which
/// the mirror cameras do not render, so a mirror never sees itself.
/// </summary>
internal sealed partial class VehicleMirrors : Node3D
{
    /// <summary>Visual layer 2: the mirror quads are hidden from the mirror cameras so they never see themselves.</summary>
    private const uint MirrorLayer = 1u << 1;
    // La matrice de projection passe en quatre vec4 (ses colonnes) : un mat4 est un Variant alloué (Projection hors du Variant en ligne),
    // dont le Disposer, le WeakReference et le noeud de suivi du wrapper Godot coûtaient quelques Ko/s au fil principal à chaque redessin.
    private static readonly StringName MirrorViewProjection0 = "mirror_view_projection_0", MirrorViewProjection1 = "mirror_view_projection_1",
        MirrorViewProjection2 = "mirror_view_projection_2", MirrorViewProjection3 = "mirror_view_projection_3", ScreenCenter = "screen_center",
        AxisU = "axis_u", AxisV = "axis_v", ScreenTexture = "screen_texture", MirrorTexture = "mirror_texture";
    // Les brins d'herbe (invisibles à l'échelle d'un rétroviseur) ne sont pas redessinés par les caméras des miroirs ; avec MirrorContent = 1,
    // les maillages de moins de SmallSceneryMeters (calque StageMaterials.SmallSceneryLayer) non plus. Calculé une fois.
    private static uint MirrorCameraCullMask() => 0xFFFFFu & ~MirrorLayer & ~Track.GrassBlades.RenderLayer
        & (RenderSettingsApply.Decided(HostRenderSetting.MirrorContent) == 1 ? ~Track.StageMaterials.SmallSceneryLayer : uint.MaxValue);
    private const int TextureHeight = 320;
    private const int MaxTextureWidth = 1024;
    private const float MinEyeDistanceMeters = 0.02f;
    /// <summary>Enlargement of the interior mirror's frustum around the quad's bounds (the texture is clamped at its edges).</summary>
    private const float CenterMargin = 1.06f;
    /// <summary>The interior mirror's near plane sits this far beyond the glass plane, in metres.</summary>
    private const float CenterNearBiasMeters = 0.002f;

    private static readonly Shader MirrorShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode unshaded, cull_disabled, shadows_disabled;
            uniform sampler2D mirror_texture : source_color, filter_linear;
            uniform vec4 mirror_view_projection_0;
            uniform vec4 mirror_view_projection_1;
            uniform vec4 mirror_view_projection_2;
            uniform vec4 mirror_view_projection_3;
            varying vec3 world_position;
            void vertex() { world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
            void fragment() {
                mat4 mirror_view_projection = mat4(mirror_view_projection_0, mirror_view_projection_1, mirror_view_projection_2, mirror_view_projection_3);
                vec4 clip = mirror_view_projection * vec4(world_position, 1.0);
                vec2 ndc = clip.xy / clip.w;
                vec2 uv = vec2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5);
                ALBEDO = texture(mirror_texture, clamp(uv, vec2(0.0), vec2(1.0))).rgb;
            }
            """
    };

    /// <summary>The interior camera screen: shows a rear-facing camera, not a reflection of the viewer's eye.</summary>
    private static readonly Shader ScreenShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode unshaded, cull_disabled, shadows_disabled;
            uniform sampler2D screen_texture : source_color, filter_linear;
            uniform vec3 screen_center;
            uniform vec3 axis_u;
            uniform vec3 axis_v;
            varying vec3 world_position;
            void vertex() { world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
            void fragment() {
                vec3 d = world_position - screen_center;
                // axis_u points to the viewer's right, axis_v up, both scaled to half the screen size. A rear camera
                // image is shown as in a mirror: the car's right-hand side stays on the viewer's right.
                vec2 s = vec2(dot(d, axis_u), dot(d, axis_v));
                vec2 uv = vec2(0.5 - s.x * 0.5, 0.5 - s.y * 0.5);
                ALBEDO = texture(screen_texture, clamp(uv, vec2(0.0), vec2(1.0))).rgb;
            }
            """
    };

    private const int ScreenWidth = 768;
    private const int ScreenHeight = 128;
    private const float ScreenCameraFovDegrees = 28f;

    /// <summary>Where the mirror is: the interior mirror or a door mirror.</summary>
    private enum MirrorRole { Center, Door, Screen }

    /// <summary>How the mirror is drawn: a planar reflection of the viewer's eye, or the image of a rear camera.</summary>
    private enum MirrorRendering { Reflection, Screen }

    private sealed class Mirror
    {
        public MirrorRole Role;
        public MirrorRendering Rendering;
        public bool IsScreen => Rendering == MirrorRendering.Screen;
        public Vector3 LocalU, LocalV;
        public float HalfU, HalfV;
        public required MeshInstance3D Mesh;
        public required SubViewport Viewport;
        public required Camera3D Camera;
        public required ShaderMaterial Material;
        public required Vector3 LocalCenter;
        public required Vector3 LocalNormal;
        public required Vector3[] LocalCorners;
        public Material? OriginalOverride;
        public bool Sized;
        public bool Active;
    }

    private readonly List<Mirror> _mirrors = [];
    private readonly bool _rotate = RenderSettingsApply.Value(HostRenderSetting.GodotMirrorRefresh) != 1;
    private readonly int _resolutionPercent = RenderSettingsApply.Decided(HostRenderSetting.GodotMirrorResolution);

    /// <summary>Number of mirrors found in the model.</summary>
    public int Count => _mirrors.Count;

    /// <summary>How the central mirror is drawn: <c>"mirror"</c> (reflection), <c>"camera"</c> (rear-camera screen), or null without a central mirror.</summary>
    public string? CenterKind => _mirrors.FirstOrDefault(mirror => mirror.Role == MirrorRole.Center) is { } center
        ? center.IsScreen ? "camera" : "mirror" : null;

    /// <summary>Images présentées avec <c>active</c> vrai (preuve du planning).</summary>
    public int PresentedFrames;

    /// <summary>Nombre de fois qu'un viewport de miroir est mis à <c>Once</c> (preuve du planning).</summary>
    public int RedrawRequests;

    /// <summary>True while the mirrors are rendered.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Builds the mirror rig for a model (paths from the model root), or returns null when none of the declared nodes holds a mesh.</summary>
    /// <param name="centerIsCamera">True: the central mirror is a rear-camera screen; false: a real reflection (<c>visual.centerMirrorMode</c>).</param>
    public static VehicleMirrors? Create(Node3D model, string? centerMirror, IReadOnlyList<string>? sideMirrors, bool centerIsCamera = false,
        string? rearCameraScreen = null)
    {
        VehicleMirrors rig = new() { Name = "Mirrors" };
        uint cullMask = MirrorCameraCullMask();
        int distance = RenderSettingsApply.Value(HostRenderSetting.GodotMirrorDistance);
        if (distance == HostRenderSettingValues.Auto) distance = 4000;
        // The glTF import nests the mesh: a Node3D holds a MeshInstance3D ("Object_N"); the declared node may be either.
        List<(Node Holder, MirrorRole Role)> holders = [];
        if (centerMirror is not null && model.GetNodeOrNull(centerMirror) is { } center) holders.Add((center, MirrorRole.Center));
        foreach (string path in sideMirrors ?? [])
            if (model.GetNodeOrNull(path) is { } side) holders.Add((side, MirrorRole.Door));
        // A dashboard screen fed by the rear camera; the interior mirror stays whatever centerMirrorMode says.
        if (rearCameraScreen is not null && model.GetNodeOrNull(rearCameraScreen) is { } screenNode) holders.Add((screenNode, MirrorRole.Screen));
        IEnumerable<(Node Node, MirrorRole Role)> meshes = holders.SelectMany(entry =>
            entry.Holder.FindChildren("*", nameof(MeshInstance3D), true, false).Prepend(entry.Holder).Select(node => (node, entry.Role)));
        foreach ((Node node, MirrorRole role) in meshes)
        {
            bool isScreen = role == MirrorRole.Screen || role == MirrorRole.Center && centerIsCamera;
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            Aabb bounds = mesh.GetAabb();
            if (!(bounds.Size.LengthSquared() > 1e-8f)) continue;

            PlaneFit fit = FitPlane(mesh);
            // A dedicated screen keeps the aspect ratio of its glass, so the image is not stretched.
            Vector2I screenSize = role == MirrorRole.Screen && fit.HalfV > 1e-5f
                ? new Vector2I(Math.Clamp((int)MathF.Round(TextureHeight * fit.HalfU / fit.HalfV), 64, MaxTextureWidth), TextureHeight)
                : new Vector2I(ScreenWidth, ScreenHeight);
            SubViewport viewport = new()
            {
                Name = $"{instance.Name}_View",
                Size = rig.ScaleResolution(isScreen ? screenSize : new Vector2I(TextureHeight, TextureHeight)),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
                Msaa3D = Viewport.Msaa.Disabled,
                GuiDisableInput = true,
                HandleInputLocally = false
            };
            Camera3D camera = new() { Name = "Camera", CullMask = cullMask, Far = distance, Current = true };
            viewport.AddChild(camera);
            ShaderMaterial material = new() { Shader = isScreen ? ScreenShader : MirrorShader };
            material.SetShaderParameter(isScreen ? ScreenTexture : MirrorTexture, viewport.GetTexture());
            rig.AddChild(viewport);

            Vector3[] corners = new Vector3[8];
            for (int i = 0; i < 8; i++) corners[i] = bounds.GetEndpoint(i);
            instance.Layers = MirrorLayer;
            instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            rig.AddMirror(new Mirror
            {
                Mesh = instance, Viewport = viewport, Camera = camera, Material = material,
                LocalCenter = fit.Center, LocalNormal = fit.Normal, LocalCorners = corners,
                Role = role, Rendering = isScreen ? MirrorRendering.Screen : MirrorRendering.Reflection, LocalU = fit.U, LocalV = fit.V, HalfU = fit.HalfU, HalfV = fit.HalfV,
                OriginalOverride = instance.MaterialOverride
            });
        }
        if (rig._mirrors.Count == 0)
        {
            rig.Free();
            return null;
        }
        return rig;
    }

    private void AddMirror(Mirror mirror) => _mirrors.Add(mirror);

    private Vector2I ScaleResolution(Vector2I size) => new(
        (int)MathF.Round(size.X * _resolutionPercent / 100f), (int)MathF.Round(size.Y * _resolutionPercent / 100f));

    internal void ConfigureEnvironment(WeatherLook look)
    {
        look.MirrorEnvironment = RenderSettingsApply.CreateMirrorEnvironment(look.Environment);
        foreach (Mirror mirror in _mirrors) mirror.Camera.Environment = look.MirrorEnvironment;
    }

    /// <summary>Updates the mirrors for the viewer's eye (world space) and switches their rendering on or off.</summary>
    /// <param name="screenCamera">World transform of the rear camera that feeds the interior screen (looks backwards); only used when the
    /// central mirror is a camera screen.</param>
    /// <param name="aimEye">World position of the driver's resting eye (seat included, no head motion) the default aim is
    /// computed from; null uses the live eye.</param>
    public void Present(Vector3 eye, bool active, Transform3D screenCamera, Vector3? aimEye = null)
    {
        IsActive = active;
        if (active) PresentedFrames++;
        if (!active || !_rotate)
        {
            foreach (Mirror mirror in _mirrors)
            {
                bool render = active && (mirror.IsScreen ? UpdateScreen(mirror, eye, screenCamera) : Update(mirror, eye, aimEye ?? eye));
                if (render == mirror.Active) continue;
                mirror.Active = render;
                mirror.Viewport.RenderTargetUpdateMode = !render ? SubViewport.UpdateMode.Disabled : SubViewport.UpdateMode.Always;
                mirror.Mesh.MaterialOverride = render ? mirror.Material : mirror.OriginalOverride;
            }
            return;
        }

        // Cadence décidée par l'hôte : un seul miroir redessiné par image due (chaque rendu de miroir refait les cascades d'ombre
        // du soleil). Texture, caméra et projection restent celles du dernier redessin entre deux images dues. Un miroir inactif
        // est réévalué à chaque image jusqu'à son activation.
        bool due = RenderScheduleState.MirrorsDue, refreshed = false;
        int count = _mirrors.Count;
        for (int k = 0; k < count; k++)
        {
            int index = (_turn + k) % count;
            Mirror mirror = _mirrors[index];
            if (mirror.Active && (!due || refreshed)) continue;
            bool render = mirror.IsScreen ? UpdateScreen(mirror, eye, screenCamera) : Update(mirror, eye, aimEye ?? eye);
            if (render != mirror.Active)
            {
                mirror.Active = render;
                mirror.Mesh.MaterialOverride = render ? mirror.Material : mirror.OriginalOverride;
                if (!render) mirror.Viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            }
            if (!render) continue;
            mirror.Viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            RedrawRequests++;
            if (!refreshed)
            {
                refreshed = true;
                _turn = (index + 1) % count;
            }
        }
    }

    private int _turn;

    /// <summary>Centres of the door mirrors in the vehicle frame (left = negative X), or null when the model has none.</summary>
    public (Vector3 Left, Vector3 Right)? SideMirrorCenters(Transform3D worldToVehicle)
    {
        Vector3? left = null, right = null;
        foreach (Mirror mirror in _mirrors)
        {
            if (mirror.Role != MirrorRole.Door) continue;
            Vector3 center = worldToVehicle * (mirror.Mesh.GlobalTransform * mirror.LocalCenter);
            if (center.X < 0f) left = center; else right = center;
        }
        return left is { } l && right is { } r ? (l, r) : null;
    }

    private static bool UpdateScreen(Mirror mirror, Vector3 eye, Transform3D cameraTransform)
    {
        Transform3D toWorld = mirror.Mesh.GlobalTransform;
        Vector3 center = toWorld * mirror.LocalCenter;
        Vector3 u = toWorld.Basis * mirror.LocalU, v = toWorld.Basis * mirror.LocalV;
        float halfU = u.Length() * mirror.HalfU, halfV = v.Length() * mirror.HalfV;
        Vector3 toScreen = center - eye;
        if (!(halfU > 1e-4f && halfV > 1e-4f) || toScreen.LengthSquared() < 1e-6f) return false;
        u = u.Normalized();
        v = v.Normalized();
        if (u.Dot(toScreen.Cross(Vector3.Up)) < 0f) u = -u;
        if (v.Dot(Vector3.Up) < 0f) v = -v;

        Camera3D camera = mirror.Camera;
        camera.KeepAspect = Camera3D.KeepAspectEnum.Height;
        camera.Fov = ScreenCameraFovDegrees;
        camera.Near = 0.05f;
        camera.GlobalTransform = cameraTransform;
        mirror.Material.SetShaderParameter(ScreenCenter, center);
        mirror.Material.SetShaderParameter(AxisU, u / halfU);
        mirror.Material.SetShaderParameter(AxisV, v / halfV);
        return true;
    }

    /// <summary>Turn of the left and right door mirrors from their default aim, in degrees.</summary>
    public (float Yaw, float Pitch) LeftAdjustment { get; set; }
    public (float Yaw, float Pitch) RightAdjustment { get; set; }
    /// <summary>Total turn of the interior mirror: the vehicle's fixed offset (<c>visual.centerMirrorYawDegrees</c> / <c>centerMirrorPitchDegrees</c>) plus the user's turn when set (summed by <c>VehicleView</c>).</summary>
    public (float Yaw, float Pitch) CenterAdjustment { get; set; }

    /// <summary>
    /// Default aim: the glass sends the ray from the resting eye straight back along the vehicle (for the interior mirror, the eye
    /// is first moved sideways onto the mirror's axis, see <see cref="Update"/>). Then the turn is applied
    /// about the vehicle's vertical and lateral axes. The glass is fixed to the car, so head motion does not move it.
    /// </summary>
    private Vector3 AimNormal(Vector3 center, Vector3 aimEye, Vector3 meshNormal, bool door)
    {
        Transform3D vehicle = GlobalTransform;
        Vector3 toMirror = center - aimEye;
        if (toMirror.LengthSquared() < 1e-6f) return meshNormal;
        Vector3 back = vehicle.Basis.Z.Normalized();
        Vector3 normal = back - toMirror.Normalized();
        if (normal.LengthSquared() < 1e-6f) return meshNormal;
        normal = normal.Normalized();
        (float yaw, float pitch) = !door ? CenterAdjustment : (vehicle.AffineInverse() * center).X < 0f ? LeftAdjustment : RightAdjustment;
        Basis turn = new Basis(vehicle.Basis.Y.Normalized(), Mathf.DegToRad(yaw))
            * new Basis(vehicle.Basis.X.Normalized(), -Mathf.DegToRad(pitch));
        return (turn * normal).Normalized();
    }

    private bool Update(Mirror mirror, Vector3 eye, Vector3 aimEye)
    {
        Transform3D toWorld = mirror.Mesh.GlobalTransform;
        Vector3 center = toWorld * mirror.LocalCenter;
        Vector3 meshNormal = (toWorld.Basis.Inverse().Transposed() * mirror.LocalNormal).Normalized();
        if (mirror.Role == MirrorRole.Center && mirror.Rendering == MirrorRendering.Reflection)
        {
            // Interior mirror: the view is taken from the middle of the car rather than from the driver's side. The eye is
            // moved sideways onto the mirror's lateral position (head motion still gives parallax), so the default aim
            // looks straight back, parallel to the car's sides.
            Vector3 side = GlobalTransform.Basis.X.Normalized();
            Vector3 shift = side * side.Dot(center - aimEye);
            eye += shift;
            aimEye += shift;
        }
        // Both are aimed straight back from the resting eye (moved onto the car's middle for the interior mirror); the turn is added to each reflection.
        Vector3 normal = mirror.Rendering == MirrorRendering.Screen ? meshNormal : AimNormal(center, aimEye, meshNormal, mirror.Role == MirrorRole.Door);
        float distance = normal.Dot(eye - center);
        if (distance < 0f)
        {
            normal = -normal;
            distance = -distance;
        }
        if (!normal.IsFinite() || distance < MinEyeDistanceMeters) return false;

        // The reflected eye lies behind the mirror and looks at it: its image, projected onto the quad, is the reflection.
        Vector3 reflectedEye = eye - 2f * distance * normal;
        return UpdateParallelFrustum(mirror, toWorld, reflectedEye, normal, distance);
    }

    /// <summary>
    /// Reflection camera for every mirror (interior and door): it looks straight along the mirror normal and its off-axis frustum is cut on the
    /// quad, with the near plane on the glass plane. The housing, mount and anything else on the viewer's side of the glass are
    /// clipped exactly, which a camera aimed at the glass centre cannot do (its near plane is perpendicular to the line of
    /// sight, not to the glass; a door mirror's shell then fills the image). Those parts are merged into the cockpit meshes, so they cannot be moved to <see cref="MirrorLayer"/>.
    /// </summary>
    private bool UpdateParallelFrustum(Mirror mirror, Transform3D toWorld, Vector3 reflectedEye, Vector3 normal, float distance)
    {
        Basis cameraBasis = Basis.LookingAt(normal, Vector3.Up);
        Transform3D cameraTransform = new(cameraBasis, reflectedEye);
        Basis inverse = cameraBasis.Inverse();

        // Rays from the reflected eye through the quad's bounds, cut by the glass plane (at the depth `distance`).
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (Vector3 corner in mirror.LocalCorners)
        {
            Vector3 view = inverse * (toWorld * corner - reflectedEye);
            float depth = -view.Z;
            if (depth <= 0.01f) return false;
            float scale = distance / depth;
            minX = MathF.Min(minX, view.X * scale); maxX = MathF.Max(maxX, view.X * scale);
            minY = MathF.Min(minY, view.Y * scale); maxY = MathF.Max(maxY, view.Y * scale);
        }
        float width = (maxX - minX) * CenterMargin, height = (maxY - minY) * CenterMargin;
        if (!(width > 1e-4f && height > 1e-4f)) return false;

        if (!mirror.Sized)
        {
            mirror.Viewport.Size = ScaleResolution(new Vector2I(Math.Clamp((int)MathF.Round(TextureHeight * width / height), 64, MaxTextureWidth), TextureHeight));
            mirror.Sized = true;
        }
        float aspect = (float)mirror.Viewport.Size.X / mirror.Viewport.Size.Y;
        float near = distance + CenterNearBiasMeters;
        float toNear = near / distance;
        Camera3D camera = mirror.Camera;
        camera.KeepAspect = Camera3D.KeepAspectEnum.Height;
        camera.SetFrustum(MathF.Max(height, width / aspect) * toNear,
            new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f) * toNear, near, camera.Far);
        camera.GlobalTransform = cameraTransform;

        Projection viewProjection = camera.GetCameraProjection() * new Projection(cameraTransform.AffineInverse());
        mirror.Material.SetShaderParameter(MirrorViewProjection0, viewProjection.X);
        mirror.Material.SetShaderParameter(MirrorViewProjection1, viewProjection.Y);
        mirror.Material.SetShaderParameter(MirrorViewProjection2, viewProjection.Z);
        mirror.Material.SetShaderParameter(MirrorViewProjection3, viewProjection.W);
        return true;
    }

    private readonly record struct PlaneFit(Vector3 Center, Vector3 U, Vector3 V, Vector3 Normal, float HalfU, float HalfV);

    /// <summary>Principal axes of the glass: long axis U, short axis V and the normal (direction of least spread).
    /// Averaging the mesh normals does not work, because a thin solid has opposite faces that cancel out.</summary>
    private static PlaneFit FitPlane(Mesh mesh)
    {
        PlaneFit fallback = new(Vector3.Zero, Vector3.Right, Vector3.Up, Vector3.Back, 0f, 0f);
        List<Vector3> points = [];
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            var arrays = mesh.SurfaceGetArrays(surface);
            if (arrays.Count <= (int)Mesh.ArrayType.Vertex ||
                arrays[(int)Mesh.ArrayType.Vertex].VariantType != Variant.Type.PackedVector3Array) continue;
            points.AddRange(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array());
        }
        if (points.Count < 3) return fallback with { Center = mesh.GetAabb().GetCenter() };
        Vector3 mean = Vector3.Zero;
        foreach (Vector3 point in points) mean += point;
        mean /= points.Count;

        double[,] covariance = new double[3, 3];
        foreach (Vector3 point in points)
        {
            Vector3 d = point - mean;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++) covariance[r, c] += d[r] * d[c];
        }
        Vector3 first = DominantAxis(covariance, Vector3.Right);
        double lambda = Multiply(covariance, first).Dot(first);
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++) covariance[r, c] -= lambda * first[r] * first[c];
        // A generic seed: one that is orthogonal to the dominant axis can sit exactly on the thin axis and never converge.
        Vector3 seed = new Vector3(0.31f, 0.79f, 0.53f);
        seed -= first * seed.Dot(first);
        Vector3 second = DominantAxis(covariance, seed);
        Vector3 normal = first.Cross(second);
        if (!(normal.LengthSquared() > 1e-8f)) return fallback with { Center = mean };
        normal = normal.Normalized();

        float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue;
        foreach (Vector3 point in points)
        {
            float a = (point - mean).Dot(first), b = (point - mean).Dot(second);
            minU = MathF.Min(minU, a); maxU = MathF.Max(maxU, a);
            minV = MathF.Min(minV, b); maxV = MathF.Max(maxV, b);
        }
        Vector3 center = mean + first * ((minU + maxU) * 0.5f) + second * ((minV + maxV) * 0.5f);
        return new PlaneFit(center, first, second, normal, (maxU - minU) * 0.5f, (maxV - minV) * 0.5f);
    }

    private static Vector3 Multiply(double[,] m, Vector3 v) => new(
        (float)(m[0, 0] * v.X + m[0, 1] * v.Y + m[0, 2] * v.Z),
        (float)(m[1, 0] * v.X + m[1, 1] * v.Y + m[1, 2] * v.Z),
        (float)(m[2, 0] * v.X + m[2, 1] * v.Y + m[2, 2] * v.Z));

    private static Vector3 DominantAxis(double[,] covariance, Vector3 seed)
    {
        Vector3 v = seed.Normalized();
        for (int i = 0; i < 40; i++)
        {
            Vector3 next = Multiply(covariance, v);
            if (next.LengthSquared() < 1e-20f) break;
            v = next.Normalized();
        }
        return v;
    }
}
