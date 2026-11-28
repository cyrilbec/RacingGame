using Godot;
using RacingGame.Controls;
using RacingGame.Physics.Track;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Gameplay;

/// <summary>Caméra libre d'inspection. Elle vit dans <see cref="ChaseCamera"/> pour partager l'unique caméra courante, son FOV et
/// la pose de départ ; toute la logique (orbite, vol, bornes, repères) est dans <see cref="FreeCameraRig"/>, sans dépendance Godot.</summary>
public partial class ChaseCamera
{
    private readonly FreeCameraRig _free = new();
    private float _preFreeFov = BaseFov;
    private bool _freeRecenter;
    private bool _hasPose;
    private Transform3D _lastPose = Transform3D.Identity;
    private bool _lookDrag, _panDrag;
    private int _listenerResetFrames;

    /// <summary>Vrai tant que la caméra libre remplace la vue courante.</summary>
    public bool FreeCameraActive => _free.Active;

    /// <summary>Vrai pendant un glisser (clic droit ou milieu), souris capturée.</summary>
    public bool FreeCameraDragging => _lookDrag || _panDrag;

    /// <summary>Vue intérieure réellement affichée (jamais en caméra libre) : écouteur audio, écran du tableau de bord, rétroviseurs.</summary>
    public bool ShowsInterior => !_free.Active && _view == CameraView.Interior;

    private ITrackQuery? _track;

    /// <summary>Piste interrogée pour empêcher la caméra libre de passer sous la surface (garde au sol de <see cref="FreeCameraSettings"/>).</summary>
    internal ITrackQuery? Track
    {
        get => _track;
        set
        {
            _track = value;
            _free.GroundHeight = value is null ? null : GroundHeightAt;
        }
    }

    private float? GroundHeightAt(NVector3 position)
    {
        if (_track is null) return null;
        System.Numerics.Vector3 iso = CoordinateConverter.ToIsoPosition(ToGodot(position));
        return _track.TryQuery(in iso, out TrackSurfaceSample sample) ? sample.HeightMeters : null;
    }

    /// <summary>Renvoie vrai quand un panneau d'interface a le focus : la caméra libre ignore alors les entrées.</summary>
    internal Func<bool>? InputBlocked { get; set; }

    /// <summary>Texte à afficher dans le HUD (« Caméra libre · Orbite »).</summary>
    internal event Action<string>? FreeCameraNotice;

    /// <summary>Vrai pendant quelques images après une discontinuité de pose : l'écouteur audio doit remettre sa vitesse à zéro.</summary>
    internal bool ConsumeListenerReset()
    {
        if (_listenerResetFrames <= 0) return false;
        _listenerResetFrames--;
        return true;
    }

    public string FreeCameraDescription => _free.Mode == FreeCameraMode.Orbit
        ? "Caméra libre · Orbite"
        : $"Caméra libre · Vol ({(_free.CarFrame ? "voiture" : "monde")})";

    public float FreeCameraDistance => _free.DistanceMeters;
    public float FreeCameraElevationDegrees => _free.ElevationDegrees;
    public bool FreeCameraFlying => _free.Mode == FreeCameraMode.Fly;
    public Vector3 FreeCameraPivot => ToGodot(_free.Pivot(ToNumerics(_lastPose.Origin), ToNumerics(_lastPose.Basis)));

    /// <summary>Bascule la caméra libre. Entrée : pose de la caméra courante, sans saut. Sortie : retour à la vue précédente.</summary>
    public void ToggleFreeCamera()
    {
        if (_free.Active)
        {
            ExitFreeCamera();
            return;
        }
        if (!_hasPose) return;
        _preFreeFov = Fov;
        _free.Enter(ToNumerics(_lastPose.Origin), ToNumerics(_lastPose.Basis), ToNumerics(GlobalPosition),
            ToNumerics(GlobalBasis.Orthonormalized()), Fov);
        _lookBack = false;
        _lookYaw = _lookPitch = 0f;
        _listenerResetFrames = 3;
        FreeCameraNotice?.Invoke(FreeCameraDescription);
    }

    private void ExitFreeCamera()
    {
        _free.Exit();
        EndDrag();
        Fov = _preFreeFov;
        _chaseInitialized = false;
        _listenerResetFrames = 3;
        FreeCameraNotice?.Invoke("Caméra libre désactivée");
    }

    private void PresentFree(in Transform3D pose, double delta)
    {
        _lastPose = pose;
        _hasPose = true;
        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        bool blocked = InputBlocked?.Invoke() == true;
        if (blocked) EndDrag();
        NVector3 carPosition = ToNumerics(pose.Origin);
        NQuaternion carRotation = ToNumerics(pose.Basis);
        if (_freeRecenter)
        {
            _freeRecenter = false;
            _listenerResetFrames = 3;
            if (!_free.CarFrame && _free.Mode == FreeCameraMode.Fly) _free.Reset(carRotation);
        }
        if (_lookDrag && !blocked && _free.Mode == FreeCameraMode.Fly) _free.Fly(ReadFlyAxes(), Input.IsKeyPressed(Key.Shift),
            Input.IsKeyPressed(Key.Alt), dt);
        _free.Update(dt);
        _free.Evaluate(carPosition, carRotation, out NVector3 position, out NQuaternion rotation);
        GlobalTransform = new Transform3D(new Basis(new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W)), ToGodot(position));
        Fov = _free.FovDegrees;
    }

    /// <summary>Axes de déplacement selon les touches physiques (identiques en AZERTY et QWERTY) : W/A/S/D, E monte, Q descend.</summary>
    private static NVector3 ReadFlyAxes() => new(
        (Input.IsPhysicalKeyPressed(Key.D) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.A) ? 1f : 0f),
        (Input.IsPhysicalKeyPressed(Key.E) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.Q) ? 1f : 0f),
        (Input.IsPhysicalKeyPressed(Key.W) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(Key.S) ? 1f : 0f));

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_free.Active) return;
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
                SetDrag(ref _panDrag, middle.Pressed && _free.Mode == FreeCameraMode.Orbit);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                float notches = (wheel.ButtonIndex == MouseButton.WheelUp ? 1f : -1f) * Math.Max(1f, wheel.Factor);
                if (wheel.CtrlPressed) _free.AdjustFov(-notches);
                else if (_lookDrag && _free.Mode == FreeCameraMode.Fly) _free.AdjustFlySpeed(notches);
                else if (_free.Mode == FreeCameraMode.Orbit) _free.Zoom(notches);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventMouseMotion motion when _lookDrag:
                _free.Look(motion.Relative.X, motion.Relative.Y);
                break;
            case InputEventMouseMotion motion when _panDrag:
                _free.Pan(motion.Relative.X, motion.Relative.Y, ToNumerics(_lastPose.Basis));
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Tab }:
                _free.SetMode(_free.Mode == FreeCameraMode.Orbit ? FreeCameraMode.Fly : FreeCameraMode.Orbit,
                    ToNumerics(_lastPose.Origin), ToNumerics(_lastPose.Basis));
                if (_free.Mode == FreeCameraMode.Fly) SetDrag(ref _panDrag, false);
                FreeCameraNotice?.Invoke(FreeCameraDescription);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.End }:
                _free.SetCarFrame(!_free.CarFrame, ToNumerics(_lastPose.Origin), ToNumerics(_lastPose.Basis));
                FreeCameraNotice?.Invoke(FreeCameraDescription);
                GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Home }:
                ResetFreeCamera();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    /// <summary>Replace la caméra libre sur la pose 3/4 avant par défaut.</summary>
    public void ResetFreeCamera()
    {
        if (!_free.Active) return;
        _free.Reset(ToNumerics(_lastPose.Basis));
        _listenerResetFrames = 3;
        FreeCameraNotice?.Invoke(FreeCameraDescription);
    }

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

    // Accès de vérification (tools/verify_free_camera.gd) : mêmes chemins que la souris, sans événement.
    public void DebugFreeLook(float yawDegrees, float elevationDegrees) =>
        _free.AddAngles(Mathf.DegToRad(yawDegrees), -Mathf.DegToRad(elevationDegrees));
    public void DebugFreeZoom(float notches) => _free.Zoom(notches);
    public float DebugGroundHeight(Vector3 position) => GroundHeightAt(ToNumerics(position)) ?? float.NaN;
    public Transform3D FreeCameraCarPose => _lastPose;
    public void DebugFreeFly(Vector3 axes, float seconds, int steps)
    {
        for (int i = 0; i < steps; i++) _free.Fly(ToNumerics(axes), false, false, seconds / steps);
    }
    public void DebugFreeSnap() => _free.Snap();
    public void DebugFreeMode(bool fly) => _free.SetMode(fly ? FreeCameraMode.Fly : FreeCameraMode.Orbit,
        ToNumerics(_lastPose.Origin), ToNumerics(_lastPose.Basis));
    public void DebugFreePresent(Transform3D pose, double delta) => PresentFree(in pose, delta);

    private static NVector3 ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);
    private static Vector3 ToGodot(NVector3 v) => new(v.X, v.Y, v.Z);
    private static NQuaternion ToNumerics(Basis basis)
    {
        Quaternion q = basis.Orthonormalized().GetRotationQuaternion();
        return new NQuaternion(q.X, q.Y, q.Z, q.W);
    }
}
