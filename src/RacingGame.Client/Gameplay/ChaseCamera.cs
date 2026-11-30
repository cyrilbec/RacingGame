using Godot;
using RacingGame.Frontend;
using RacingGame.Host;

namespace RacingGame.Client.Gameplay;

/// <summary>Nœud <see cref="Camera3D"/> de la caméra de vue : lit les nœuds du véhicule et les entrées de la caméra libre, et
/// écrit la pose de <see cref="FrameView"/> calculée par <see cref="CameraRig"/> dans <c>GameHost</c> (cycle des vues, poursuite,
/// regard, FOV), sans calcul de pose ici.</summary>
public partial class ChaseCamera : Camera3D
{
    public enum CameraView { Chase, Hood, Interior }

    private readonly CameraRig _rig;
    private RacingGame.Host.CameraView _published;

    /// <param name="rig">Caméra de l'hôte (<c>GameHost.Camera</c>) : le nœud en pilote le cycle des vues et la caméra libre.</param>
    public ChaseCamera(CameraRig rig) => _rig = rig;

    /// <summary>Active view index of the last published frame: 0 chase, 1 hood, 2 interior.</summary>
    public int ViewIndex => _published.ViewIndex;
    public CameraView View => (CameraView)_published.ViewIndex;

    /// <summary>Vertical FOV of the interior view, in degrees (write only; the host applies it at once when that view is active).</summary>
    public float InteriorFovDegrees
    {
        set => _rig.InteriorFovDegrees = value;
    }

    /// <summary>Seat offset (m) of the interior view, from the last published frame.</summary>
    public float SeatForwardMeters => _published.SeatForwardMeters;
    public float SeatUpMeters => _published.SeatUpMeters;

    public override void _Ready()
    {
        Current = true;
        // Keep the default Height mode: Fov is then the vertical FOV, the unit used by Le Mans Ultimate.
        KeepAspect = KeepAspectEnum.Height;
        Fov = CameraRig.BaseFov;
    }

    public void ToggleView()
    {
        bool wasFree = FreeCameraActive;
        _rig.ToggleView();
        if (wasFree) EndDrag();
    }

    internal void ResetPresentation() => _rig.ResetPresentation();

    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind. Left and right turn the head in the
    /// interior and hood views; behind switches to a camera at the rear of the car in every view.</summary>
    public int LookDirection { get => _rig.LookDirection; set => _rig.LookDirection = value; }

    /// <summary>True while the rear-of-car camera is shown.</summary>
    public bool IsLookingBack => _published.LookingBack != 0;

    /// <summary>Door mirror centres in the vehicle frame. When set, the side looks aim at the mirrors; otherwise they turn by 80°.</summary>
    internal (Vector3 Left, Vector3 Right)? SideMirrors { get; set; }

    /// <summary>Head displacement (vehicle frame) and rotation (pitch down, yaw, roll left) of the interior view, set before each <see cref="Present"/>.</summary>
    internal Vector3 HeadOffset { get; set; }
    internal Vector3 HeadAngles { get; set; }

    /// <summary>Règle les entrées de la caméra qui viennent du modèle (tête, rétroviseurs) avant le prochain <c>GameHost.Tick</c>.</summary>
    internal void PrepareRig()
    {
        _rig.SideMirrorsIso = SideMirrors is { } mirrors
            ? (CoordinateConverter.ToIsoPosition(mirrors.Left), CoordinateConverter.ToIsoPosition(mirrors.Right))
            : null;
        _rig.HeadOffsetIso = CoordinateConverter.ToIsoPosition(HeadOffset);
        _rig.HeadPitchDownRadians = HeadAngles.X;
        _rig.HeadRollLeftRadians = HeadAngles.Z;
    }

    /// <summary>Écrit sur le nœud la pose et le FOV de l'image, déjà en repère Godot ; <paramref name="car"/> sert la caméra libre (vérification).</summary>
    internal void Apply(in FrameView view, in Transform3D car)
    {
        _lastPose = car;
        _published = view.Camera;
        System.Numerics.Quaternion q = view.Camera.Pose.Rotation;
        System.Numerics.Vector3 p = view.Camera.Pose.Position;
        GlobalTransform = new Transform3D(new Basis(new Quaternion(q.X, q.Y, q.Z, q.W)), new Vector3(p.X, p.Y, p.Z));
        Fov = view.Camera.FovDegrees;
    }

    /// <summary>Écrit la pose ISO sur le nœud : conversion de repère et FOV (chemin de vérification de la caméra libre).</summary>
    private void Write(in CameraPose pose)
    {
        GlobalTransform = new Transform3D(new Basis(CoordinateConverter.ToGodotRotation(pose.RotationIso)),
            CoordinateConverter.ToGodotPosition(pose.PositionIso));
        Fov = pose.FovDegrees;
    }
}
