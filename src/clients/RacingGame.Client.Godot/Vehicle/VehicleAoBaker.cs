using System.Diagnostics;
using System.Runtime.InteropServices;
using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Offline tool (plan 36, contrat-ao.md), driven by <c>tools/godot/bake_vehicle_ao.gd</c> with a display: renders the car alone from 128 directions
/// (orthographic depth maps), accumulates a visibility volume and a contact-shadow mask, and saves <c>ao.res</c> next to the manifest.
/// </summary>
public partial class VehicleAoBaker : Node
{
    private const int GridX = 64, GridY = 32, GridZ = 128;
    private const int Directions = 128;
    private const int MapSize = 512;
    private const float BoundsMargin = 0.10f;
    private const float CameraDistance = 15f;
    private const float Tolerance = 0.02f;
    /// <summary>Visible fraction of the sphere that counts as fully open: a vertical panel above the ground sees a quarter of it.</summary>
    private const float OpenFraction = 0.25f;
    private const int GroundWidth = 256, GroundHeight = 512;
    private const float GroundMargin = 0.4f, ContactHeight = 0.6f, BlurRadius = 0.25f;
    private const string DepthShader = """
        shader_type spatial;
        render_mode unshaded, cull_disabled;
        uniform float depth_min;
        uniform float depth_span;
        void fragment() { ALBEDO = vec3((-VERTEX.z - depth_min) / depth_span, 0.0, 0.0); }
        """;

    [Signal] public delegate void FinishedEventHandler(bool ok, string message);

    private SubViewport _viewport = null!;
    private Camera3D _camera = null!;
    private MeshInstance3D _ground = null!;
    private ShaderMaterial _depthMaterial = null!;
    private float _depthMin, _depthSpan, _mapExtent;
    private Vector3 _center;

    /// <summary>Bakes <paramref name="manifestPath"/> (res://vehicles/&lt;id&gt;/vehicle.json); emits <see cref="Finished"/> when done.</summary>
    public async void Bake(string manifestPath)
    {
        try
        {
            string message = await BakeAsync(manifestPath);
            EmitSignal(SignalName.Finished, true, message);
        }
        catch (Exception exception)
        {
            EmitSignal(SignalName.Finished, false, exception.ToString());
        }
    }

    private async Task<string> BakeAsync(string manifestPath)
    {
        Stopwatch clock = Stopwatch.StartNew();
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(global::Godot.FileAccess.GetFileAsString(manifestPath));
        System.Text.Json.JsonElement visual = document.RootElement.GetProperty("visual");
        float rearRadius = visual.GetProperty("importedWheelRadiusMeters").GetSingle();
        float frontRadius = visual.TryGetProperty("importedFrontWheelRadiusMeters", out System.Text.Json.JsonElement front) ? front.GetSingle() : rearRadius;
        Node3D model = VehiclePackageLoader.LoadScene(manifestPath, visual.GetProperty("scene").GetString() ?? "model.tscn").Instantiate<Node3D>();
        model.Transform = Transform3D.Identity;

        Setup(model);
        await Frames(6);

        // Bounds of every visible mesh (model frame = world frame here), enlarged by the margin; ground under the wheels.
        Aabb bounds = default;
        bool any = false;
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: not null } mesh || !mesh.IsVisibleInTree()) continue;
            mesh.MaterialOverride = _depthMaterial;
            Aabb box = mesh.GlobalTransform * mesh.GetAabb();
            bounds = any ? bounds.Merge(box) : box;
            any = true;
        }
        if (!any) throw new InvalidDataException("The model has no visible mesh.");
        bounds = bounds.Grow(BoundsMargin);
        float groundY = float.MaxValue;
        string[] wheelNames = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];
        for (int i = 0; i < 4; i++)
            groundY = Mathf.Min(groundY, (model.GetNode<Node3D>(wheelNames[i]).Position.Y - (i < 2 ? frontRadius : rearRadius)));

        _center = bounds.GetCenter();
        float diagonal = bounds.Size.Length();
        _mapExtent = diagonal;
        _depthMin = CameraDistance - diagonal * 0.5f - 0.5f;
        _depthSpan = diagonal + 1f;
        _depthMaterial.SetShaderParameter("depth_min", _depthMin);
        _depthMaterial.SetShaderParameter("depth_span", _depthSpan);
        _camera.Size = diagonal;
        _ground.Position = new Vector3(_center.X, groundY, _center.Z);

        // Self-check of the depth encoding: the corner of the top view only sees the ground.
        _ground.Visible = true;
        float[] top = await Render(Vector3.Up);
        float expected = CameraDistance + _center.Y - groundY;
        float measured = Decode(top[0]);
        if (MathF.Abs(measured - expected) > 0.02f)
            throw new InvalidOperationException($"Depth encoding is wrong: ground seen at {measured:F4} m, expected {expected:F4} m.");

        // Volume.
        int count = GridX * GridY * GridZ;
        int[] visible = new int[count];
        Vector3 voxel = bounds.Size / new Vector3(GridX, GridY, GridZ);
        for (int k = 0; k < Directions; k++)
        {
            float y = 1f - 2f * (k + 0.5f) / Directions;
            float ring = MathF.Sqrt(1f - y * y);
            float angle = k * 2.39996f;
            Vector3 direction = new(ring * MathF.Cos(angle), y, ring * MathF.Sin(angle));
            float[] map = await Render(direction);
            Transform3D cam = _camera.GlobalTransform;
            Accumulate(visible, map, cam, bounds.Position, voxel);
        }
        byte[] volume = Finish(visible);

        // Contact shadow: lowest geometry above the ground, seen from below, without the ground plane.
        _ground.Visible = false;
        float[] below = await Render(Vector3.Down);
        Transform3D lowCam = _camera.GlobalTransform;
        Vector2 groundSize = new(bounds.Size.X + GroundMargin, bounds.Size.Z + GroundMargin);
        Vector3 groundCenter = new(_center.X, groundY, _center.Z);
        float[] mask = new float[GroundWidth * GroundHeight];
        for (int row = 0; row < GroundHeight; row++)
            for (int column = 0; column < GroundWidth; column++)
            {
                Vector3 p = new(groundCenter.X + ((column + 0.5f) / GroundWidth - 0.5f) * groundSize.X, groundY,
                    groundCenter.Z + ((row + 0.5f) / GroundHeight - 0.5f) * groundSize.Y);
                if (!Project(lowCam, p, out int pixel, out _)) continue;
                float encoded = below[pixel];
                if (encoded >= 0.999f) continue;
                float height = lowCam.Origin.Y + Decode(encoded) - groundY;
                if (height < ContactHeight) mask[row * GroundWidth + column] = 1f - Mathf.Max(height, 0f) / ContactHeight;
            }
        Blur(mask, GroundWidth, GroundHeight, BlurRadius / (groundSize.X / GroundWidth), BlurRadius / (groundSize.Y / GroundHeight));
        byte[] groundBytes = new byte[mask.Length];
        for (int i = 0; i < mask.Length; i++) groundBytes[i] = (byte)Mathf.RoundToInt(Mathf.Clamp(mask[i], 0f, 1f) * 255f);

        // Resource.
        global::Godot.Collections.Array<Image> slices = [];
        for (int z = 0; z < GridZ; z++)
        {
            byte[] slice = new byte[GridX * GridY];
            for (int yy = 0; yy < GridY; yy++)
                for (int x = 0; x < GridX; x++) slice[yy * GridX + x] = volume[(z * GridY + yy) * GridX + x];
            slices.Add(Image.CreateFromData(GridX, GridY, false, Image.Format.R8, slice));
        }
        ImageTexture3D texture3D = new();
        texture3D.Create(Image.Format.R8, GridX, GridY, GridZ, false, slices);
        VehicleAoBake bake = new()
        {
            Volume = texture3D,
            BoundsMin = bounds.Position,
            BoundsSize = bounds.Size,
            Ground = ImageTexture.CreateFromImage(Image.CreateFromData(GroundWidth, GroundHeight, false, Image.Format.R8, groundBytes)),
            GroundSize = groundSize,
            GroundCenter = groundCenter
        };
        string output = manifestPath.GetBaseDir().PathJoin("ao.res");
        Error error = ResourceSaver.Save(bake, output);
        if (error != Error.Ok) throw new IOException($"Cannot save '{output}': {error}.");
        long size = (long)global::Godot.FileAccess.GetFileAsBytes(output).Length;
        return $"{output} : {size / 1024} Ko, grille {GridX}x{GridY}x{GridZ}, sol {groundY:F3} m, {clock.Elapsed.TotalSeconds:F1} s";
    }

    private void Setup(Node3D model)
    {
        _viewport = new SubViewport
        {
            Size = new Vector2I(MapSize, MapSize),
            UseHdr2D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Msaa3D = Viewport.Msaa.Disabled,
            ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled,
            World3D = new World3D
            {
                Environment = new global::Godot.Environment
                {
                    BackgroundMode = global::Godot.Environment.BGMode.Color,
                    BackgroundColor = new Color(1f, 0f, 0f),
                    AmbientLightSource = global::Godot.Environment.AmbientSource.Disabled,
                    TonemapMode = global::Godot.Environment.ToneMapper.Linear
                }
            }
        };
        _camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Near = 0.05f, Far = 60f, Current = true };
        _ground = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(20f, 20f) } };
        _depthMaterial = new ShaderMaterial { Shader = new Shader { Code = DepthShader } };
        _ground.MaterialOverride = _depthMaterial;
        _viewport.AddChild(_camera);
        _viewport.AddChild(_ground);
        _viewport.AddChild(model);
        AddChild(_viewport);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    /// <summary>Renders the depth map seen from <c>centre + direction * 15</c>; returns the red channel (encoded depth) of the 512 x 512 image.</summary>
    private async Task<float[]> Render(Vector3 direction)
    {
        Vector3 up = MathF.Abs(direction.Y) > 0.99f ? Vector3.Forward : Vector3.Up;
        _camera.LookAtFromPosition(_center + direction * CameraDistance, _center, up);
        await Frames(2);
        Image image = _viewport.GetTexture().GetImage();
        image.Convert(Image.Format.Rgbaf);
        ReadOnlySpan<float> data = MemoryMarshal.Cast<byte, float>(image.GetData());
        float[] red = new float[MapSize * MapSize];
        for (int i = 0; i < red.Length; i++) red[i] = data[i * 4];
        return red;
    }

    private float Decode(float encoded) => _depthMin + encoded * _depthSpan;

    /// <summary>Pixel index of the world point <paramref name="p"/> in the map of <paramref name="cam"/>, and its depth along the view.</summary>
    private bool Project(in Transform3D cam, Vector3 p, out int pixel, out float depth)
    {
        Vector3 relative = p - cam.Origin;
        float u = relative.Dot(cam.Basis.X), v = relative.Dot(cam.Basis.Y);
        depth = -relative.Dot(cam.Basis.Z);
        int column = (int)MathF.Floor((u / _mapExtent + 0.5f) * MapSize), row = (int)MathF.Floor((0.5f - v / _mapExtent) * MapSize);
        pixel = row * MapSize + column;
        return column >= 0 && column < MapSize && row >= 0 && row < MapSize;
    }

    private void Accumulate(int[] visible, float[] map, in Transform3D cam, Vector3 origin, Vector3 voxel)
    {
        int index = 0;
        for (int z = 0; z < GridZ; z++)
            for (int y = 0; y < GridY; y++)
                for (int x = 0; x < GridX; x++, index++)
                {
                    Vector3 p = origin + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * voxel;
                    if (!Project(cam, p, out int pixel, out float depth)) { visible[index]++; continue; }
                    if (depth < Decode(map[pixel]) + Tolerance) visible[index]++;
                }
    }

    /// <summary>Visibility to bytes, interior voxels (almost never visible) replaced once by the mean of their lit neighbours.</summary>
    private static byte[] Finish(int[] visible)
    {
        float[] value = new float[visible.Length];
        for (int i = 0; i < value.Length; i++) value[i] = Mathf.Min(1f, visible[i] / (Directions * OpenFraction));
        float[] filled = (float[])value.Clone();
        for (int z = 0; z < GridZ; z++)
            for (int y = 0; y < GridY; y++)
                for (int x = 0; x < GridX; x++)
                {
                    int i = (z * GridY + y) * GridX + x;
                    if (visible[i] >= Directions * 0.02f) continue;
                    float sum = 0f;
                    int neighbours = 0;
                    void Add(int nx, int ny, int nz)
                    {
                        if ((uint)nx >= GridX || (uint)ny >= GridY || (uint)nz >= GridZ) return;
                        int n = (nz * GridY + ny) * GridX + nx;
                        if (visible[n] < Directions * 0.02f) return;
                        sum += value[n];
                        neighbours++;
                    }
                    Add(x - 1, y, z); Add(x + 1, y, z); Add(x, y - 1, z); Add(x, y + 1, z); Add(x, y, z - 1); Add(x, y, z + 1);
                    if (neighbours > 0) filled[i] = sum / neighbours;
                }
        byte[] bytes = new byte[filled.Length];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)Mathf.RoundToInt(filled[i] * 255f);
        return bytes;
    }

    /// <summary>Separable Gaussian blur (radius in texels per axis, sigma = radius / 2).</summary>
    private static void Blur(float[] data, int width, int height, float radiusX, float radiusY)
    {
        float[] temp = new float[data.Length];
        Pass(data, temp, width, height, radiusX, horizontal: true);
        Pass(temp, data, width, height, radiusY, horizontal: false);
    }

    private static void Pass(float[] source, float[] target, int width, int height, float radius, bool horizontal)
    {
        int half = Mathf.CeilToInt(radius);
        float sigma = radius * 0.5f;
        float[] kernel = new float[2 * half + 1];
        float total = 0f;
        for (int i = -half; i <= half; i++) total += kernel[i + half] = MathF.Exp(-i * i / (2f * sigma * sigma));
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float sum = 0f;
                for (int i = -half; i <= half; i++)
                {
                    int sx = horizontal ? x + i : x, sy = horizontal ? y : y + i;
                    if ((uint)sx < (uint)width && (uint)sy < (uint)height) sum += source[sy * width + sx] * kernel[i + half];
                }
                target[y * width + x] = sum / total;
            }
    }
}
