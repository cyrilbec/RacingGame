using Godot;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Track;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Gameplay;

/// <summary>Caméra libre d'inspection : partie moteur seulement (souris, clavier, capture du curseur). Toute la logique est dans
/// <see cref="CameraRig"/>, qui délègue à <c>FreeCameraRig</c>, sans dépendance Godot.</summary>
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

    private ITrackQuery? _track;

    /// <summary>Piste interrogée pour empêcher la caméra libre de passer sous la surface (garde au sol de <see cref="RacingGame.Controls.FreeCameraSettings"/>).</summary>
    internal ITrackQuery? Track
    {
        get => _track;
        set
        {
            _track = value;
            _rig.GroundHeightIso = value is null ? null : GroundHeightIsoAt;
        }
    }

    private float? GroundHeightIsoAt(NVector3 iso) =>
        _track is not null && _track.TryQuery(in iso, out TrackSurfaceSample sample) ? sample.HeightMeters : null;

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
        _rig.ToggleFreeCamera();
        if (wasFree) EndDrag();
    }

    /// <summary>Lit les commandes de la caméra libre (souris, touches) ; sans effet hors caméra libre.</summary>
    internal FreeCameraInput ReadFreeInput()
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
        return new FreeCameraInput(true, ReadFlyAxes(), Input.IsKeyPressed(Key.Shift), Input.IsKeyPressed(Key.Alt));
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
                if (wheel.CtrlPressed) _rig.FreeAdjustFov(-notches);
                else if (_lookDrag && FreeCameraFlying) _rig.FreeAdjustFlySpeed(notches);
                else if (!FreeCameraFlying) _rig.FreeZoom(notches);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseMotion motion when _lookDrag:
                _rig.FreeLook(motion.Relative.X, motion.Relative.Y);
                break;
            case InputEventMouseMotion motion when _panDrag:
                _rig.FreePan(motion.Relative.X, motion.Relative.Y);
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Tab }:
                if (_rig.FreeToggleMode()) SetDrag(ref _panDrag, false);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.End }:
                _rig.FreeToggleCarFrame();
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Home }:
                ResetFreeCamera();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    /// <summary>Replace la caméra libre sur la pose 3/4 avant par défaut.</summary>
    public void ResetFreeCamera() => _rig.ResetFreeCamera();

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
    // l'état publié est rafraîchi par le même remplissage que l'hôte (SyncPublished).
    private static readonly EngineCoordinates Coordinates = new(EngineAxes.Godot);

    private void SyncPublished() => FrameViewBuilder.FillCamera(_rig, Coordinates, ref _published);

    public void DebugFreeLook(float yawDegrees, float elevationDegrees)
    {
        _rig.FreeAddAngles(Mathf.DegToRad(yawDegrees), -Mathf.DegToRad(elevationDegrees));
        SyncPublished();
    }
    public void DebugFreeZoom(float notches)
    {
        _rig.FreeZoom(notches);
        SyncPublished();
    }
    public float DebugGroundHeight(Vector3 position) => GroundHeightIsoAt(CoordinateConverter.ToIsoPosition(position)) ?? float.NaN;
    public Transform3D FreeCameraCarPose => _lastPose;
    public void DebugFreeFly(Vector3 axes, float seconds, int steps)
    {
        for (int i = 0; i < steps; i++) _rig.FreeFly(new NVector3(axes.X, axes.Y, axes.Z), false, false, seconds / steps);
        SyncPublished();
    }
    public void DebugFreeSnap()
    {
        _rig.FreeSnap();
        SyncPublished();
    }
    public void DebugFreeMode(bool fly)
    {
        _rig.FreeSetMode(fly);
        SyncPublished();
    }
    public void DebugFreePresent(Transform3D pose, double delta)
    {
        _lastPose = pose;
        Quaternion q = pose.Basis.Orthonormalized().GetRotationQuaternion();
        Write(_rig.PresentFree(CoordinateConverter.ToIsoPosition(pose.Origin),
            CameraRig.IsoFromGodot(new NQuaternion(q.X, q.Y, q.Z, q.W)), delta));
        SyncPublished();
    }
}
