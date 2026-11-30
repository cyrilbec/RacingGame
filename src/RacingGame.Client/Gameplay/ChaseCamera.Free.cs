using Godot;
using RacingGame.Host;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Gameplay;

/// <summary>Caméra libre d'inspection : partie moteur seulement (souris, clavier, capture du curseur). Toute la logique est dans
/// l'hôte (<see cref="HostCommands"/>), sans dépendance Godot.</summary>
public partial class ChaseCamera
{
    private Transform3D _lastPose = Transform3D.Identity;
    private bool _lookDrag, _panDrag;

    /// <summary>Vrai tant que la caméra libre remplace la vue courante.</summary>
    public bool FreeCameraActive => _published.FreeActive != 0;

    /// <summary>Vrai pendant un glisser (clic droit ou milieu), souris capturée.</summary>
    public bool FreeCameraDragging => _lookDrag || _panDrag;

    /// <summary>Vue intérieure réellement affichée (jamais en caméra libre) : écouteur audio, écran du tableau de bord, rétroviseurs.</summary>
    public bool ShowsInterior => _published.FreeActive == 0 && _published.ViewIndex == 2;

    /// <summary>Renvoie vrai quand un panneau d'interface a le focus : la caméra libre ignore alors les entrées.</summary>
    internal Func<bool>? InputBlocked { get; set; }

    public float FreeCameraDistance => _published.FreeDistanceMeters;
    public float FreeCameraElevationDegrees => _published.FreeElevationDegrees;
    public bool FreeCameraFlying => _published.FreeFlying != 0;
    public Vector3 FreeCameraPivot => new(_published.FreePivot.X, _published.FreePivot.Y, _published.FreePivot.Z);

    /// <summary>Bascule la caméra libre. Entrée : pose de la caméra courante, sans saut. Sortie : retour à la vue précédente.</summary>
    public void ToggleFreeCamera()
    {
        bool wasFree = FreeCameraActive;
        Send(FreeCameraOp.ToggleFree);
        if (wasFree) EndDrag();
    }

    /// <summary>Lit les commandes de la caméra libre (souris, touches) ; sans effet hors caméra libre.</summary>
    internal void SendFreeInput()
    {
        FreeCameraCommand input = ReadFreeInput();
        _commands.SetFreeCamera(in input);
    }

    private FreeCameraCommand ReadFreeInput()
    {
        if (!FreeCameraActive)
        {
            // The host toggles views itself (control actions): release a drag left over from the free camera.
            if (_lookDrag || _panDrag) EndDrag();
            return default;
        }
        bool blocked = InputBlocked?.Invoke() == true;
        if (blocked) EndDrag();
        if (!_lookDrag || blocked || !FreeCameraFlying) return default;
        return new FreeCameraCommand(true, ReadFlyAxes(), Input.IsKeyPressed(Key.Shift), Input.IsKeyPressed(Key.Alt));
    }

    /// <summary>Axes de déplacement selon les touches physiques (identiques en AZERTY et QWERTY) : W/A/S/D, E monte, Q descend.</summary>
    private static NVector3 ReadFlyAxes() => new(
        (Input.IsPhysicalKeyPressed(Key.D) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.A) ? 1f : 0f),
        (Input.IsPhysicalKeyPressed(Key.E) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.Q) ? 1f : 0f),
        (Input.IsPhysicalKeyPressed(Key.W) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.S) ? 1f : 0f));

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!FreeCameraActive) return;
        if (InputBlocked?.Invoke() == true)
        {
            EndDrag();
            return;
        }
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right:
                SetDrag(ref _lookDrag, right.Pressed);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } middle:
                SetDrag(ref _panDrag, middle.Pressed && !FreeCameraFlying);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                float notches = (wheel.ButtonIndex == MouseButton.WheelUp ? 1f : -1f) * Math.Max(1f, wheel.Factor);
                if (wheel.CtrlPressed) Send(FreeCameraOp.AdjustFov, -notches);
                else if (_lookDrag && FreeCameraFlying) Send(FreeCameraOp.AdjustFlySpeed, notches);
                else if (!FreeCameraFlying) Send(FreeCameraOp.Zoom, notches);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseMotion motion when _lookDrag:
                Send(FreeCameraOp.Look, motion.Relative.X, motion.Relative.Y);
                break;
            case InputEventMouseMotion motion when _panDrag:
                Send(FreeCameraOp.Pan, motion.Relative.X, motion.Relative.Y);
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Tab }:
                Send(FreeCameraOp.ToggleMode);
                SyncPublished();
                if (FreeCameraFlying) SetDrag(ref _panDrag, false);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.End }:
                Send(FreeCameraOp.ToggleCarFrame);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Home }:
                ResetFreeCamera();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    /// <summary>Replace la caméra libre sur la pose 3/4 avant par défaut.</summary>
    public void ResetFreeCamera() => Send(FreeCameraOp.Reset);

    private void SetDrag(ref bool flag, bool pressed)
    {
        flag = pressed;
        RefreshMouseMode();
    }

    private void EndDrag()
    {
        _lookDrag = _panDrag = false;
        RefreshMouseMode();
    }

    /// <summary>Capture de la souris seulement pendant un glisser ; rendue au relâchement, à l'ouverture d'un panneau et à la sortie.</summary>
    private void RefreshMouseMode() =>
        Input.MouseMode = _lookDrag || _panDrag ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;

    public override void _ExitTree()
    {
        _lookDrag = _panDrag = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    // Accès de vérification (tools/verify_free_camera.gd) : mêmes chemins que la souris, sans événement. Sans Tick entre deux appels,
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
