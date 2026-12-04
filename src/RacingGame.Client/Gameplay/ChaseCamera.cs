using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Gameplay;

/// <summary>Nœud <see cref="Camera3D"/> de la caméra de vue : lit les nœuds du véhicule et les entrées de la caméra libre, et
/// applique la pose de <see cref="FrameView"/> calculée par l'hôte (cycle des vues, poursuite, regard, FOV) ; il lui envoie ses
/// entrées par <see cref="HostCommands"/>, sans calcul de pose ici.</summary>
public partial class ChaseCamera : Camera3D
{
    public enum CameraView { Chase, Hood, Interior }

    private readonly HostCommands _commands;
    private RacingGame.Host.CameraView _published;

    /// <param name="commands">Entrées de l'hôte (<c>GameHost.Commands</c>) : le nœud en pilote le cycle des vues et la caméra libre.</param>
    public ChaseCamera(HostCommands commands) => _commands = commands;

    /// <summary>Active view index of the last published frame: 0 chase, 1 hood, 2 interior.</summary>
    public int ViewIndex => _published.ViewIndex;
    public CameraView View => (CameraView)_published.ViewIndex;

    /// <summary>Vertical FOV of the interior view, in degrees (write only; the host applies it at once when that view is active).</summary>
    public float InteriorFovDegrees
    {
        set => Send(FreeCameraOp.InteriorFov, value);
    }

    /// <summary>Vertical FOV of the hood view, in degrees (write only; the host applies it at once when that view is active).</summary>
    public float HoodFovDegrees
    {
        set => Send(FreeCameraOp.HoodFov, value);
    }

    /// <summary>Seat offset (m) of the interior view, from the last published frame.</summary>
    public float SeatForwardMeters => _published.SeatForwardMeters;
    public float SeatUpMeters => _published.SeatUpMeters;

    /// <summary>FOV vertical de la vue de poursuite (72°), tant que l'hôte n'a pas publié de pose.</summary>
    private const float BaseFov = 72f;

    private void Send(FreeCameraOp op, float a = 0f, float b = 0f) =>
        _commands.SetFreeCamera(new FreeCameraCommand(Op: op, A: a, B: b));

    public override void _Ready()
    {
        Current = true;
        // Keep the default Height mode: Fov is then the vertical FOV, the unit used by Le Mans Ultimate.
        KeepAspect = KeepAspectEnum.Height;
        Fov = BaseFov;
    }

    public void ToggleView()
    {
        bool wasFree = FreeCameraActive;
        Send(FreeCameraOp.ToggleView);
        if (wasFree) EndDrag();
    }

    /// <summary>True while the rear-of-car camera is shown.</summary>
    public bool IsLookingBack => _published.LookingBack != 0;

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
}
