using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;
using Godot;
using RacingGame.Host.Presentation;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Plush hung by a string from the interior mirror. The model's `Keychain` marker is the attachment point (under the stem of the
/// central mirror, from the bounds of its mesh); vehicle.json gives the plush GLB (`visual.keychain.model`, origin at its
/// loop) and the meshes the contact volumes come from (`visual.nodes.centerMirror` and `windshield`). the host moves it (<c>FrameView.Keychain</c>, from the contact volumes this class measures on the model); this class only draws the result: a thin string
/// (slightly curved when slack) and the plush turned along the string, twisted and squashed by contacts. It is purely visual
/// and stays on layer 1, so the mirror cameras (which hide layer 2) still see it.
/// </summary>
internal sealed class VehicleKeychain : IVehicleVisualExtension
{
    private const int StringSegments = 6;
    private const float StringRadiusMeters = 0.0004f;

    private readonly Node3D _root = new() { Name = "KeychainRoot" };
    private readonly Node3D _plush;
    private readonly Node3D[] _segments = new Node3D[StringSegments];
    private readonly float _loopToCenterMeters;

    /// <summary>Contact volumes (mirror box, windshield plane) relative to the pivot, in model axes: sent to the host with the anchors.</summary>
    public KeychainContactsCommand Contacts { get; }

    private NVector3 _position = -NVector3.UnitY;
    private float _twist, _squash, _length;

    private VehicleKeychain(KeychainContactsCommand contacts, Node3D plush, float loopToCenter)
    {
        Contacts = contacts;
        _plush = plush;
        _loopToCenterMeters = loopToCenter;
    }

    /// <summary>Null when the model has no marker, <paramref name="modelPath"/> (res://) is not declared, or the plush model cannot be loaded.</summary>
    public static VehicleKeychain? Create(Node3D model, KeychainPendulumSettings settings, string? modelPath, string? mirrorPath, string? windshieldPath)
    {
        if (modelPath is null || model.FindChild("Keychain", true, false) is not Node3D marker)
            return null;
        string path = modelPath;
        if (ResourceLoader.Load(path, nameof(PackedScene)) is not PackedScene scene)
        {
            GD.PushWarning($"Keychain model not loaded (missing or not imported): {path}");
            return null;
        }
        Node3D? plush = scene.Instantiate() as Node3D;
        if (plush is null) return null;

        Transform3D worldToModel = model.GlobalTransform.AffineInverse();
        Vector3 pivot = (worldToModel * marker.GlobalTransform).Origin;
        NVector3? boxMin = null, boxMax = null, glassPoint = null, glassNormal = null;
        if (Bounds(model, mirrorPath, worldToModel) is { } mirror)
        {
            boxMin = ToNumerics(mirror.Position - pivot);
            boxMax = ToNumerics(mirror.End - pivot);
        }
        if (Bounds(model, windshieldPath, worldToModel) is { } glass && glass.Size.Y > 1e-3f && glass.Size.Z > 1e-3f)
        {
            // The glass runs from its low front edge to its high rear edge: the cabin is below and behind that diagonal.
            Vector3 normal = new(0f, -glass.Size.Z, glass.Size.Y);
            glassPoint = ToNumerics(glass.GetCenter() - pivot);
            glassNormal = ToNumerics(normal.Normalized());
        }

        // A surface coloured per vertex (fur): the glTF import leaves the material white and ignores COLOR_0 unless told to use it.
        foreach (Node node in plush.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: ArrayMesh furMesh } fur) continue;
            for (int surface = 0; surface < furMesh.GetSurfaceCount(); surface++)
            {
                if (!furMesh.SurfaceGetFormat(surface).HasFlag(Mesh.ArrayFormat.FormatColor) ||
                    furMesh.SurfaceGetMaterial(surface) is not BaseMaterial3D source) continue;
                BaseMaterial3D material = (BaseMaterial3D)source.Duplicate();
                material.VertexColorUseAsAlbedo = true;
                material.AlbedoColor = Colors.White;
                fur.SetSurfaceOverrideMaterial(surface, material);
            }
        }

        // The loop is the origin of the plush GLB; the centre of mass is taken at the middle of its bounds.
        float loopToCenter = 0f;
        Aabb plushBounds = default;
        bool first = true;
        foreach (Node node in plush.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            Aabb local = instance.Transform * mesh.GetAabb();
            plushBounds = first ? local : plushBounds.Merge(local);
            first = false;
        }
        if (!first) loopToCenter = MathF.Max(0f, -plushBounds.GetCenter().Y);
        if (loopToCenter >= settings.LengthMeters * 0.8f) loopToCenter = 0f;

        VehicleKeychain keychain = new(new KeychainContactsCommand(boxMin, boxMax, glassPoint, glassNormal), plush, loopToCenter);
        model.AddChild(keychain._root);
        keychain._root.Position = pivot;
        keychain._root.AddChild(plush);
        StandardMaterial3D thread = new()
        {
            AlbedoColor = new Color(0.86f, 0.82f, 0.7f), Roughness = 0.9f, ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel
        };
        CylinderMesh cylinder = new()
        {
            TopRadius = StringRadiusMeters, BottomRadius = StringRadiusMeters, Height = 1f, RadialSegments = 5, Rings = 1, CapTop = false, CapBottom = false,
            Material = thread
        };
        for (int i = 0; i < StringSegments; i++)
        {
            MeshInstance3D segment = new() { Mesh = cylinder, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            keychain._segments[i] = segment;
            keychain._root.AddChild(segment);
        }
        keychain._length = settings.LengthMeters;
        keychain.Present();
        return keychain;
    }

    /// <summary>Removes the plush and its string from the model at once.</summary>
    public void Free() => _root.Free();

    /// <summary>Not scaled by the view-motion intensity: the plush is a physical object, like the window net.</summary>
    void IVehicleVisualExtension.Present(in VehiclePresentContext context)
    {
        ref readonly KeychainView published = ref context.View.Keychain;
        _position = published.PositionMeters;
        _twist = published.TwistRad;
        _squash = published.Squash;
        if (published.LengthMeters > 0f) _length = published.LengthMeters;
        Present();
    }

    public void Reset()
    {
        _position = -NVector3.UnitY * _length;
        _twist = _squash = 0f;
        Present();
    }

    /// <summary>Places the string and the plush from the current state of the host.</summary>
    public void Present()
    {
        float distance = _position.Length();
        Vector3 n = ToGodot(distance > 1e-6f ? _position / distance : -NVector3.UnitY);
        float stringLength = MathF.Max(distance - _loopToCenterMeters, 1e-4f);
        Vector3 loop = n * stringLength;
        float slack = _length > 0f ? Math.Clamp(1f - distance / _length, 0f, 1f) : 0f;

        // Plush: its up axis (the loop) points to the pivot, turned about the string by the twist, squashed by contacts.
        (NVector3 e1, _) = ClientHost.Presentation.KeychainTwistFrame(ToNumerics(n));
        Vector3 up = -n;
        Vector3 x = new Basis(n, _twist) * ToGodot(e1);
        Vector3 z = x.Cross(up).Normalized();
        x = up.Cross(z).Normalized();
        float squash = _squash;
        Basis orientation = new Basis(x, up, z) * Basis.FromScale(new Vector3(1f + 0.4f * squash, 1f - squash, 1f + 0.4f * squash));
        _plush.Transform = new Transform3D(orientation, loop);

        // String: a quadratic curve that sags sideways in proportion to the slack, drawn with short straight pieces.
        Vector3 sag = (n.Cross(Vector3.Right).LengthSquared() > 1e-6f ? n.Cross(Vector3.Right).Normalized() : Vector3.Forward) * (0.35f * slack * stringLength);
        Vector3 previous = Vector3.Zero;
        for (int i = 0; i < StringSegments; i++)
        {
            float t = (i + 1f) / StringSegments;
            Vector3 point = loop * t + sag * (4f * t * (1f - t));
            Vector3 along = point - previous;
            float length = along.Length();
            Node3D segment = _segments[i];
            if (length < 1e-6f)
            {
                segment.Visible = false;
                continue;
            }
            segment.Visible = true;
            Vector3 axis = along / length;
            Vector3 side = MathF.Abs(axis.Y) > 0.99f ? Vector3.Right : Vector3.Up;
            Vector3 bx = side.Cross(axis).Normalized();
            Vector3 bz = bx.Cross(axis).Normalized();
            segment.Transform = new Transform3D(new Basis(bx, axis * length, bz), (previous + point) * 0.5f);
            previous = point;
        }
    }

    /// <summary>Bounds, in the model axes, of the meshes under the node at <paramref name="path"/>; null when it is not declared or missing.</summary>
    private static Aabb? Bounds(Node3D model, string? path, Transform3D worldToModel)
    {
        if (path is null || model.GetNodeOrNull<Node3D>(path) is not { } root) return null;
        Aabb bounds = default;
        bool first = true;
        foreach (Node node in root.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(root))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            Aabb box = (worldToModel * instance.GlobalTransform) * mesh.GetAabb();
            bounds = first ? box : bounds.Merge(box);
            first = false;
        }
        return first ? null : bounds;
    }

    private static Vector3 ToGodot(NVector3 v) => new(v.X, v.Y, v.Z);
    private static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);
}
