using Godot;
using RacingGame.Controls;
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

    /// <param name="rig">Caméra de l'hôte (<c>GameHost.Camera</c>) : le nœud en pilote le cycle des vues et la caméra libre.</param>
    public ChaseCamera(CameraRig rig) => _rig = rig;

    /// <summary>Active view index: 0 chase, 1 hood, 2 interior.</summary>
    public int ViewIndex => _rig.ViewIndex;
    public CameraView View => (CameraView)_rig.ViewIndex;

    /// <summary>Vertical FOV of the interior view, in degrees. Applied at once when that view is active.</summary>
    public float InteriorFovDegrees
    {
        get => _rig.InteriorFovDegrees;
        set
        {
            _rig.InteriorFovDegrees = value;
            if (_rig.View == CameraRig.CameraView.Interior) Fov = _rig.FovDegrees;
        }
    }

    /// <summary>Seat offset applied to the interior view only.</summary>
    public SeatAdjustment Seat { get => _rig.Seat; set => _rig.Seat = value; }

    public override void _Ready()
    {
        Current = true;
        // Keep the default Height mode: Fov is then the vertical FOV, the unit used by Le Mans Ultimate.
        KeepAspect = KeepAspectEnum.Height;
        Fov = CameraRig.BaseFov;
    }

    public void ToggleView()
    {
        bool wasFree = _rig.FreeActive;
        _rig.ToggleView();
        if (wasFree) EndDrag();
        Fov = _rig.FovDegrees;
    }

    internal void ResetPresentation() => _rig.ResetPresentation();

    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind. Left and right turn the head in the
    /// interior and hood views; behind switches to a camera at the rear of the car in every view.</summary>
    public int LookDirection { get => _rig.LookDirection; set => _rig.LookDirection = value; }

    /// <summary>Head yaw in radians, positive to the left; smoothed towards the held look command.</summary>
    public float LookYawRadians => _rig.LookYawRadians;

    /// <summary>True while the rear-of-car camera is shown.</summary>
    public bool IsLookingBack => _rig.IsLookingBack;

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
