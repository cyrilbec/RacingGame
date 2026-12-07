using Godot;
using RacingGame.Host;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>Caméra libre d'inspection : partie moteur seulement (capture du curseur). Toute la logique est dans
/// l'hôte (<see cref="IHostCommands"/>), sans dépendance Godot.</summary>
public partial class ChaseCamera
{
    private Transform3D _lastPose = Transform3D.Identity;

    /// <summary>Vrai tant que la caméra libre remplace la vue courante.</summary>
    public bool FreeCameraActive => _published.FreeActive != 0;

    /// <summary>Vrai pendant un glisser (clic droit ou milieu), souris capturée.</summary>
    public bool FreeCameraDragging => _commands.FreeCameraDragging;

    /// <summary>Vue intérieure réellement affichée (jamais en caméra libre) : écouteur audio, écran du tableau de bord, rétroviseurs.</summary>
    /// <remarks>Les plans de rejeu à l'extérieur (télévision, poursuite : <c>ReplayShot</c> 1 et 2) l'excluent même si la vue de l'hôte est intérieure.</remarks>
    public bool ShowsInterior => _published.FreeActive == 0 && _published.ViewIndex == 2 && _published.ReplayShot is 0 or 3;

    public float FreeCameraDistance => _published.FreeDistanceMeters;
    public float FreeCameraElevationDegrees => _published.FreeElevationDegrees;
    public bool FreeCameraFlying => _published.FreeFlying != 0;
    public Vector3 FreeCameraPivot => new(_published.FreePivot.X, _published.FreePivot.Y, _published.FreePivot.Z);

    /// <summary>Bascule la caméra libre. Entrée : pose de la caméra courante, sans saut. Sortie : retour à la vue précédente.</summary>
    public void ToggleFreeCamera()
    {
        Send(FreeCameraOp.ToggleFree);
    }

    /// <summary>Capture de la souris pendant un glisser décidé par l'hôte ; sans effet hors caméra libre.</summary>
    internal void SendFreeInput() => RefreshMouseMode();

    /// <summary>Replace la caméra libre sur la pose 3/4 avant par défaut.</summary>
    public void ResetFreeCamera() => Send(FreeCameraOp.Reset);

    /// <summary>Souris capturée seulement pendant un glisser ; rendue au relâchement, à l'ouverture d'un panneau et à la sortie.</summary>
    private void RefreshMouseMode() =>
        Input.MouseMode = FreeCameraDragging ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;

    public override void _ExitTree()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    // Accès de vérification (tools/godot/verify_free_camera.gd) : mêmes chemins que la souris, sans événement. Sans Tick entre deux appels,
    // l'état publié est relu sur l'hôte (SyncPublished).
    private void SyncPublished() => _published = _commands.CameraState;

    public void DebugFreeLook(float yawDegrees, float elevationDegrees)
    {
        Send(FreeCameraOp.AddAngles, Mathf.DegToRad(yawDegrees), -Mathf.DegToRad(elevationDegrees));
        SyncPublished();
    }
    public void DebugFreeZoom(float notches)
    {
        Send(FreeCameraOp.Zoom, notches);
        SyncPublished();
    }
    public float DebugGroundHeight(Vector3 position) => _commands.GroundHeight(ToNumerics(position));
    public Transform3D FreeCameraCarPose => _lastPose;
    public void DebugFreeFly(Vector3 axes, float seconds, int steps)
    {
        for (int i = 0; i < steps; i++)
            _commands.SetFreeCamera(new FreeCameraCommand(FlyAxes: ToNumerics(axes), Op: FreeCameraOp.Fly, A: seconds / steps));
        SyncPublished();
    }
    public void DebugFreeSnap()
    {
        Send(FreeCameraOp.Snap);
        SyncPublished();
    }
    public void DebugFreeMode(bool fly)
    {
        Send(FreeCameraOp.SetMode, fly ? 1f : 0f);
        SyncPublished();
    }
    public void DebugFreePresent(Transform3D pose, double delta)
    {
        _lastPose = pose;
        Quaternion q = pose.Basis.Orthonormalized().GetRotationQuaternion();
        RacingGame.Host.CameraView view = _commands.PresentFree(ToNumerics(pose.Origin), new NQuaternion(q.X, q.Y, q.Z, q.W), delta);
        GlobalTransform = new Transform3D(new Basis(new Quaternion(view.Pose.Rotation.X, view.Pose.Rotation.Y, view.Pose.Rotation.Z, view.Pose.Rotation.W)),
            new Vector3(view.Pose.Position.X, view.Pose.Position.Y, view.Pose.Position.Z));
        Fov = view.FovDegrees;
        _published = view;
    }

    private static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);
}
