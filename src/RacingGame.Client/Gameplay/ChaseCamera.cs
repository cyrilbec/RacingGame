using Godot;
using RacingGame.Controls;
using RacingGame.Physics.Contracts;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Gameplay;

/// <summary>Cycles between a smoothed chase view, a car-mounted hood view and, when the vehicle has an
/// interior, a driver-eye view whose vertical FOV and seat offset come from the control profile.</summary>
public partial class ChaseCamera : Camera3D
{
    public enum CameraView { Chase, Hood, Interior }

    private const float BaseFov = 72f;
    /// <summary>Head rotation of the side looks, in radians (80°: the side window and the exterior mirror).</summary>
    private static readonly float LookSideRadians = Mathf.DegToRad(80f);
    private static readonly Basis HoodTilt = new(Vector3.Right, Mathf.DegToRad(-6f));
    private static readonly Basis InteriorTilt = new(Vector3.Right, Mathf.DegToRad(-4f));
    private CameraView _view;
    private bool _interiorAvailable;
    private bool _chaseInitialized;
    private float _interiorFovDegrees = 49f;
    private SeatAdjustment _seat;

    /// <summary>Active view index: 0 chase, 1 hood, 2 interior.</summary>
    public int ViewIndex => (int)_view;
    public CameraView View => _view;

    /// <summary>Vertical FOV of the interior view, in degrees. Applied at once when that view is active.</summary>
    public float InteriorFovDegrees
    {
        get => _interiorFovDegrees;
        set
        {
            _interiorFovDegrees = float.IsFinite(value) ? value : VehicleUserSettings.DefaultInteriorFovDegrees;
            if (_view == CameraView.Interior) Fov = _interiorFovDegrees;
        }
    }

    /// <summary>Seat offset applied to the interior view only.</summary>
    public SeatAdjustment Seat { get => _seat; set => _seat = value.Clamped(); }

    public override void _Ready()
    {
        Current = true;
        // Keep the default Height mode: Fov is then the vertical FOV, the unit used by Le Mans Ultimate.
        KeepAspect = KeepAspectEnum.Height;
        Fov = BaseFov;
    }

    public void ToggleView()
    {
        // Pendant la caméra libre, la touche de caméra la quitte (retour à la vue précédente) sans faire tourner le cycle.
        if (_free.Active)
        {
            ToggleFreeCamera();
            return;
        }
        _view = _view switch
        {
            CameraView.Chase => CameraView.Hood,
            CameraView.Hood => _interiorAvailable ? CameraView.Interior : CameraView.Chase,
            _ => CameraView.Chase
        };
        Fov = _view == CameraView.Interior ? _interiorFovDegrees : BaseFov;
        ResetPresentation();
    }

    internal void ResetPresentation()
    {
        _chaseInitialized = false;
        if (_free.Active) _freeRecenter = true;
    }

    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind. Left and right turn the head in the
    /// interior and hood views; behind switches to a camera at the rear of the car in every view.</summary>
    public int LookDirection { get; set; }

    /// <summary>Head yaw in radians, positive to the left; smoothed towards the held look command.</summary>
    public float LookYawRadians => _lookYaw;

    /// <summary>True while the rear-of-car camera is shown.</summary>
    public bool IsLookingBack => _lookBack;

    /// <summary>Door mirror centres in the vehicle frame. When set, the side looks aim at the mirrors; otherwise they turn by 80°.</summary>
    internal (Vector3 Left, Vector3 Right)? SideMirrors { get; set; }

    /// <summary>Head displacement (vehicle frame) and rotation (pitch down, yaw, roll left) of the interior view, set before each <see cref="Present"/>.</summary>
    internal Vector3 HeadOffset { get; set; }
    internal Vector3 HeadAngles { get; set; }

    private float _lookYaw;
    private float _lookPitch;
    private bool _lookBack;

    internal void Present(in VehicleState state, in Transform3D pose, Vector3 hoodPosition, Vector3? interiorPosition,
        Vector3 rearPosition, double delta)
    {
        _lastPose = pose;
        _hasPose = true;
        if (_free.Active)
        {
            // La caméra libre ignore LookLeft/LookRight/LookBack.
            PresentFree(in pose, delta);
            return;
        }
        float lookDt = (float)Math.Clamp(delta, 0.0, 0.1);
        float targetYaw = LookDirection switch { 1 => LookSideRadians, 2 => -LookSideRadians, _ => 0f };
        float targetPitch = 0f;
        if (LookDirection is 1 or 2 && SideMirrors is { } mirrors)
        {
            // Aim from the eye of the current view at the centre of the mirror on that side.
            Vector3 eye = (_view == CameraView.Interior ? interiorPosition : null) is { } seat
                ? seat + new Vector3(0f, _seat.UpMeters, -_seat.ForwardMeters) : hoodPosition;
            Vector3 toMirror = (LookDirection == 1 ? mirrors.Left : mirrors.Right) - eye;
            float horizontal = MathF.Sqrt(toMirror.X * toMirror.X + toMirror.Z * toMirror.Z);
            if (horizontal > 0.05f)
            {
                targetYaw = MathF.Atan2(-toMirror.X, -toMirror.Z);
                targetPitch = MathF.Atan2(toMirror.Y, horizontal);
            }
        }
        float lookWeight = 1f - MathF.Exp(-14f * lookDt);
        _lookYaw = Mathf.Lerp(_lookYaw, targetYaw, lookWeight);
        _lookPitch = Mathf.Lerp(_lookPitch, targetPitch, lookWeight);
        bool lookBack = LookDirection == 3;
        if (lookBack != _lookBack)
        {
            _lookBack = lookBack;
            Fov = BaseFov;
            ResetPresentation();
        }
        if (_lookBack)
        {
            GlobalTransform = pose * new Transform3D(new Basis(Vector3.Up, Mathf.Pi) * HoodTilt, rearPosition);
            return;
        }

        _interiorAvailable = interiorPosition.HasValue;
        if (_view == CameraView.Interior && !interiorPosition.HasValue)
        {
            _view = CameraView.Chase;
            Fov = BaseFov;
            ResetPresentation();
        }
        if (_view == CameraView.Interior)
        {
            Basis tilt = new Basis(Vector3.Up, _lookYaw) * new Basis(Vector3.Right, _lookPitch) * InteriorTilt * new Basis(Vector3.Right, Mathf.DegToRad(_seat.PitchDegrees))
                * new Basis(Vector3.Right, -HeadAngles.X) * new Basis(Vector3.Back, HeadAngles.Z);
            GlobalTransform = pose * new Transform3D(tilt, interiorPosition!.Value + new Vector3(0f, _seat.UpMeters, -_seat.ForwardMeters) + HeadOffset);
            Fov = _interiorFovDegrees;
            return;
        }

        if (_view == CameraView.Hood)
        {
            GlobalTransform = pose * new Transform3D(new Basis(Vector3.Up, _lookYaw) * new Basis(Vector3.Right, _lookPitch) * HoodTilt, hoodPosition);
            Fov = BaseFov;
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        float speed = state.LinearVelocityMps.Length();
        float lateralVelocity = -NVector3.Transform(state.LinearVelocityMps, NQuaternion.Inverse(state.Orientation)).Y;
        float driftOffset = Math.Clamp(lateralVelocity * 0.11f, -1.25f, 1.25f);

        Vector3 localOffset = new(driftOffset, 2.45f + Math.Clamp(speed * 0.012f, 0f, 0.45f), 6.8f + Math.Clamp(speed * 0.035f, 0f, 1.8f));
        Vector3 desiredPosition = pose * localOffset;
        Vector3 focus = pose * new Vector3(0f, 0.55f, -0.45f);
        float desiredFov = BaseFov + Math.Clamp(speed / 42f, 0f, 1f) * 11f;
        if (!_chaseInitialized)
        {
            GlobalPosition = desiredPosition;
            Fov = desiredFov;
            _chaseInitialized = true;
        }
        else
        {
            float positionWeight = 1f - MathF.Exp(-5.0f * dt);
            GlobalPosition = GlobalPosition.Lerp(desiredPosition, positionWeight);
            Fov = Mathf.Lerp(Fov, desiredFov, 1f - MathF.Exp(-2.5f * dt));
        }
        LookAt(focus, Vector3.Up);
    }
}
