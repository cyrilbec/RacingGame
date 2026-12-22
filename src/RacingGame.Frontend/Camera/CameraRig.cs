using System.Numerics;
using RacingGame.Controls;

namespace RacingGame.Frontend;

/// <summary>Pose de la caméra dans le repère ISO 8855 (+X avant, +Y gauche, +Z haut). La rotation est celle d'une caméra
/// qui regarde +X, +Z en haut. <see cref="FovDegrees"/> est le champ de vision vertical.</summary>
public readonly record struct CameraPose(Vector3 PositionIso, Quaternion RotationIso, float FovDegrees);

/// <summary>Entrées d'une image de la caméra de vue : pose de la caisse, vitesse monde, points d'ancrage dans le repère de la caisse
/// (ISO). <c>InteriorPositionIso</c> est nul quand le véhicule n'a pas d'habitacle.</summary>
public readonly record struct CameraFrame(Vector3 CarPositionIso, Quaternion CarRotationIso, Vector3 CarVelocityIso,
    Vector3 HoodPositionIso, Vector3? InteriorPositionIso, Vector3 RearPositionIso);

/// <summary>Commandes de la caméra libre pour une image : vol libre actif (clic droit maintenu, panneau fermé, mode vol),
/// axes de déplacement (x droite, y haut, z avant selon la visée) et modificateurs de vitesse.</summary>
public readonly record struct FreeCameraInput(bool Fly, Vector3 FlyAxes, bool Fast, bool Slow);

/// <summary>Logique de la caméra de vue sans moteur : cycle des vues, décalage de poursuite, lissage du regard, visée des
/// rétroviseurs, FOV. La caméra libre est déléguée à <see cref="FreeCameraRig"/> (repère Godot, converti aux bords).</summary>
public sealed class CameraRig
{
    public enum CameraView { Chase, Hood, Interior }

    public const float BaseFov = 72f;

    /// <summary>Head rotation of the side looks, in radians (80°: the side window and the exterior mirror).</summary>
    private static readonly float LookSideRadians = DegToRad(80f);

    // Axes locaux d'une caméra ou d'une caisse en ISO : la droite est -Y, le haut +Z, l'arrière -X.
    private static readonly Vector3 RightAxis = new(0f, -1f, 0f);
    private static readonly Vector3 UpAxis = Vector3.UnitZ;
    private static readonly Vector3 BackAxis = new(-1f, 0f, 0f);

    private static readonly Quaternion RearTilt = Rotation(RightAxis, DegToRad(-6f));
    private static readonly Quaternion InteriorTilt = Rotation(RightAxis, DegToRad(-4f));

    private static readonly EngineCoordinates Godot = new(EngineAxes.Godot);

    private readonly FreeCameraRig _free = new();
    private readonly Func<Vector3, float?> _freeGroundHeight;
    private Func<Vector3, float?>? _groundHeightIso;

    private CameraView _view;
    private bool _interiorAvailable;
    private bool _chaseInitialized;
    private Vector3 _chaseOffset;
    private float _interiorFovDegrees = VehicleUserSettings.DefaultInteriorFovDegrees;
    private SeatAdjustment _seat;
    private float _fov = BaseFov;
    private float _preFreeFov = BaseFov;
    private bool _freeRecenter;
    private bool _hasPose;
    private Vector3 _carPosition;
    private Quaternion _carRotation = Quaternion.Identity;
    private Vector3 _cameraPosition;
    private Quaternion _cameraRotation = Quaternion.Identity;
    private int _listenerResetFrames;
    private float _lookYaw, _lookPitch;
    private bool _lookBack;

    public CameraRig()
    {
        _freeGroundHeight = FreeGroundHeight;
    }

    /// <summary>Active view index: 0 chase, 1 hood, 2 interior.</summary>
    public int ViewIndex => (int)_view;
    public CameraView View => _view;

    /// <summary>Vertical FOV currently applied, in degrees.</summary>
    public float FovDegrees => _fov;

    /// <summary>Vertical FOV of the interior view, in degrees. Applied at once when that view is active.</summary>
    public float InteriorFovDegrees
    {
        get => _interiorFovDegrees;
        set
        {
            _interiorFovDegrees = float.IsFinite(value) ? value : VehicleUserSettings.DefaultInteriorFovDegrees;
            if (_view == CameraView.Interior) _fov = _interiorFovDegrees;
        }
    }

    private float _hoodFovDegrees = BaseFov;

    /// <summary>Downward tilt of the hood view, in degrees (default 6). Non-finite values give 6.</summary>
    public float HoodPitchDownDegrees
    {
        get => _hoodPitchDownDegrees;
        set => _hoodPitchDownDegrees = float.IsFinite(value) ? value : 6f;
    }
    private float _hoodPitchDownDegrees = 6f;

    /// <summary>Vertical FOV of the hood view, in degrees (default 72, bounded to [10, 100]; non-finite gives 72). Applied at once when that view is active.</summary>
    public float HoodFovDegrees
    {
        get => _hoodFovDegrees;
        set
        {
            _hoodFovDegrees = float.IsFinite(value) ? Math.Clamp(value, 10f, 100f) : BaseFov;
            if (_view == CameraView.Hood && !_lookBack) _fov = _hoodFovDegrees;
        }
    }

    /// <summary>Hood camera support offsets (frame average, set before each <see cref="Update"/>): pitch (nose down positive) and roll (right side down positive) in radians, heave in metres (up positive). Default 0.</summary>
    public float HoodMountPitchRad { get; set; }
    public float HoodMountRollRad { get; set; }
    public float HoodMountHeaveMeters { get; set; }

    /// <summary>Seat offset applied to the interior view only.</summary>
    public SeatAdjustment Seat { get => _seat; set => _seat = value.Clamped(); }

    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind. Left and right turn the head in the
    /// interior and hood views; behind switches to a camera at the rear of the car in every view.</summary>
    public int LookDirection { get; set; }

    /// <summary>Head yaw in radians, positive to the left; smoothed towards the held look command.</summary>
    public float LookYawRadians => _lookYaw;

    /// <summary>True while the rear-of-car camera is shown.</summary>
    public bool IsLookingBack => _lookBack;

    /// <summary>Door mirror centres in the vehicle frame (ISO). When set, the side looks aim at the mirrors; otherwise they turn by 80°.</summary>
    public (Vector3 Left, Vector3 Right)? SideMirrorsIso { get; set; }

    /// <summary>Head displacement (vehicle frame, ISO) and rotation (pitch down, roll left, radians) of the interior view,
    /// set before each <see cref="Update"/>.</summary>
    public Vector3 HeadOffsetIso { get; set; }
    public float HeadPitchDownRadians { get; set; }
    public float HeadRollLeftRadians { get; set; }

    /// <summary>
    /// Regard vers le virage et stabilisation de l'horizon (<see cref="ViewFeelDynamics"/>), fixés avant chaque <see cref="Update"/> ; nuls par défaut.
    /// Ils s'ajoutent au regard commandé et aux mouvements de tête, en vues habitacle et capot : lacet vers la gauche, tangage vers le bas, roulis vers la gauche.
    /// </summary>
    public float ViewFeelYawLeftRad { get; set; }
    public float ViewFeelPitchDownRad { get; set; }
    public float ViewFeelRollLeftRad { get; set; }

    /// <summary>Suivi de tête (<see cref="HeadTrackingFilter"/>), fixé avant chaque <see cref="Update"/> ; nul par défaut : décalage ISO de la tête (habitacle seulement) et rotation (habitacle et capot).</summary>
    public Vector3 TrackedHeadOffsetIso { get; set; }
    public float TrackedHeadYawLeftRad { get; set; }
    public float TrackedHeadPitchDownRad { get; set; }
    public float TrackedHeadRollLeftRad { get; set; }

    /// <summary>Secousse issue de <see cref="CameraMotion"/>, fixée avant chaque <see cref="Update"/> ; nulle par défaut. Sans effet en regard arrière et en caméra libre.</summary>
    public CameraShake Shake { get; set; }

    private Quaternion ShakePitched(Quaternion rotation) =>
        Shake.CockpitPitchDownRad == 0f ? rotation : rotation * Rotation(RightAxis, -Shake.CockpitPitchDownRad);

    /// <summary>Applique les réglages de cockpit qui concernent la caméra : FOV intérieur et siège.</summary>
    public void ApplySettings(VehicleUserSettings settings)
    {
        InteriorFovDegrees = settings.InteriorFovDegrees;
        Seat = settings.Seat;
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
        _fov = _view == CameraView.Interior ? _interiorFovDegrees : _view == CameraView.Hood ? HoodFovDegrees : BaseFov;
        ResetPresentation();
    }

    public void ResetPresentation()
    {
        _chaseInitialized = false;
        if (_free.Active) _freeRecenter = true;
    }

    /// <summary>Pose de la caméra pour l'image courante.</summary>
    public CameraPose Update(in CameraFrame frame, in FreeCameraInput freeInput, double delta)
    {
        _carPosition = frame.CarPositionIso;
        _carRotation = Quaternion.Normalize(frame.CarRotationIso);
        _hasPose = true;
        if (_free.Active)
        {
            // La caméra libre ignore LookLeft/LookRight/LookBack.
            return PresentFree(in freeInput, delta);
        }
        float lookDt = (float)Math.Clamp(delta, 0.0, 0.1);
        float targetYaw = LookDirection switch { 1 => LookSideRadians, 2 => -LookSideRadians, _ => 0f };
        float targetPitch = 0f;
        if (LookDirection is 1 or 2 && SideMirrorsIso is { } mirrors)
        {
            // Aim from the eye of the current view at the centre of the mirror on that side.
            Vector3 eye = (_view == CameraView.Interior ? frame.InteriorPositionIso : null) is { } seat
                ? seat + SeatOffset() : frame.HoodPositionIso;
            Vector3 toMirror = (LookDirection == 1 ? mirrors.Left : mirrors.Right) - eye;
            float horizontal = MathF.Sqrt(toMirror.Y * toMirror.Y + toMirror.X * toMirror.X);
            if (horizontal > 0.05f)
            {
                targetYaw = MathF.Atan2(toMirror.Y, toMirror.X);
                targetPitch = MathF.Atan2(toMirror.Z, horizontal);
            }
        }
        float lookWeight = 1f - MathF.Exp(-14f * lookDt);
        _lookYaw = Lerp(_lookYaw, targetYaw, lookWeight);
        _lookPitch = Lerp(_lookPitch, targetPitch, lookWeight);
        bool lookBack = LookDirection == 3;
        if (lookBack != _lookBack)
        {
            _lookBack = lookBack;
            _fov = BaseFov;
            ResetPresentation();
        }
        if (_lookBack)
            return Mounted(Rotation(UpAxis, MathF.PI) * RearTilt, frame.RearPositionIso, _fov);

        _interiorAvailable = frame.InteriorPositionIso.HasValue;
        if (_view == CameraView.Interior && !frame.InteriorPositionIso.HasValue)
        {
            _view = CameraView.Chase;
            _fov = BaseFov;
            ResetPresentation();
        }
        if (_view == CameraView.Interior)
        {
            Quaternion tilt = Rotation(UpAxis, _lookYaw + ViewFeelYawLeftRad + TrackedHeadYawLeftRad) * Rotation(RightAxis, _lookPitch) * InteriorTilt * Rotation(RightAxis, DegToRad(_seat.PitchDegrees))
                * Rotation(RightAxis, -(HeadPitchDownRadians + ViewFeelPitchDownRad + TrackedHeadPitchDownRad))
                * Rotation(BackAxis, HeadRollLeftRadians + ViewFeelRollLeftRad + TrackedHeadRollLeftRad);
            _fov = _interiorFovDegrees;
            return Mounted(ShakePitched(tilt), frame.InteriorPositionIso!.Value + SeatOffset() + HeadOffsetIso + TrackedHeadOffsetIso + Shake.CockpitOffsetIso, _fov);
        }

        if (_view == CameraView.Hood)
        {
            _fov = HoodFovDegrees;
            Quaternion hoodTilt = Rotation(UpAxis, _lookYaw + ViewFeelYawLeftRad + TrackedHeadYawLeftRad) * Rotation(RightAxis, _lookPitch)
                * Rotation(RightAxis, DegToRad(-HoodPitchDownDegrees) - (ViewFeelPitchDownRad + TrackedHeadPitchDownRad))
                * Rotation(RightAxis, -HoodMountPitchRad) * Rotation(BackAxis, -HoodMountRollRad + ViewFeelRollLeftRad + TrackedHeadRollLeftRad);
            return Mounted(ShakePitched(hoodTilt), frame.HoodPositionIso + new Vector3(0f, 0f, HoodMountHeaveMeters) + Shake.CockpitOffsetIso, _fov);
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        float speed = frame.CarVelocityIso.Length();
        float lateralVelocity = -Vector3.Transform(frame.CarVelocityIso, Quaternion.Inverse(frame.CarRotationIso)).Y;
        float driftOffset = Math.Clamp(lateralVelocity * 0.11f, -1.25f, 1.25f);

        Vector3 localOffset = new(-(5.2f + Math.Clamp(speed * 0.02f, 0f, 0.8f)), -driftOffset, 1.9f + Math.Clamp(speed * 0.008f, 0f, 0.3f));
        Vector3 desiredOffset = Vector3.Transform(localOffset, _carRotation);
        Vector3 focus = _carPosition + Vector3.Transform(new Vector3(0.45f, 0f, 0.55f), _carRotation);
        float desiredFov = BaseFov + Math.Clamp(speed / 42f, 0f, 1f) * 11f;
        // Le lissage porte sur le décalage par rapport à la voiture : lisser la position monde la laisserait distancer
        // d'environ vitesse / 5 mètres.
        if (!_chaseInitialized)
        {
            _chaseOffset = desiredOffset;
            _fov = desiredFov;
            _chaseInitialized = true;
        }
        else
        {
            float positionWeight = 1f - MathF.Exp(-5.0f * dt);
            _chaseOffset = Lerp(_chaseOffset, desiredOffset, positionWeight);
            _fov = Lerp(_fov, desiredFov, 1f - MathF.Exp(-2.5f * dt));
        }
        Vector3 position = _carPosition + _chaseOffset + Vector3.Transform(Shake.ChaseOffsetBody, _carRotation);
        return Store(position, LookAt(position, focus), _fov);
    }

    // ---- caméra libre -------------------------------------------------------------------------------------------

    /// <summary>Vrai tant que la caméra libre remplace la vue courante.</summary>
    public bool FreeActive => _free.Active;
    public bool FreeFlying => _free.Mode == FreeCameraMode.Fly;
    public float FreeDistanceMeters => _free.DistanceMeters;
    public float FreeElevationDegrees => _free.ElevationDegrees;

    public string FreeDescription => _free.Mode == FreeCameraMode.Orbit
        ? "Caméra libre · Orbite"
        : $"Caméra libre · Vol ({(_free.CarFrame ? "voiture" : "monde")})";

    /// <summary>Hauteur de la piste sous une position ISO (null sans échantillon) ; sans délégué, aucune contrainte.</summary>
    public Func<Vector3, float?>? GroundHeightIso
    {
        get => _groundHeightIso;
        set
        {
            _groundHeightIso = value;
            _free.GroundHeight = value is null ? null : _freeGroundHeight;
        }
    }

    /// <summary>Notice à afficher (« Caméra libre · Orbite »).</summary>
    public event Action<string>? FreeCameraNotice;

    /// <summary>Vrai pendant quelques images après une discontinuité de pose : l'écouteur audio doit remettre sa vitesse à zéro.</summary>
    public bool ConsumeListenerReset()
    {
        if (_listenerResetFrames <= 0) return false;
        _listenerResetFrames--;
        return true;
    }

    /// <summary>Pivot de l'orbite, en ISO, pour la dernière pose de la caisse.</summary>
    public Vector3 FreePivotIso => Godot.ToIsoPosition(_free.Pivot(Godot.Position(_carPosition), Godot.Rotation(_carRotation)));

    /// <summary>Bascule la caméra libre. Entrée : pose de la caméra courante, sans saut. Sortie : retour à la vue précédente.</summary>
    public void ToggleFreeCamera()
    {
        if (_free.Active)
        {
            _free.Exit();
            _fov = _preFreeFov;
            _chaseInitialized = false;
            _listenerResetFrames = 3;
            FreeCameraNotice?.Invoke("Caméra libre désactivée");
            return;
        }
        if (!_hasPose) return;
        _preFreeFov = _fov;
        _free.Enter(Godot.Position(_carPosition), Godot.Rotation(_carRotation), Godot.Position(_cameraPosition),
            Godot.Rotation(_cameraRotation), _fov);
        _lookBack = false;
        _lookYaw = _lookPitch = 0f;
        _listenerResetFrames = 3;
        FreeCameraNotice?.Invoke(FreeDescription);
    }

    /// <summary>Entre directement en vol détaché de la voiture (repère du monde), depuis n'importe quelle vue ; la quitte si elle y est déjà.</summary>
    public void ToggleFreeFlight()
    {
        if (_free.Active && FreeFlying && !_free.CarFrame)
        {
            ToggleFreeCamera();
            return;
        }
        if (!_free.Active) ToggleFreeCamera();
        if (!_free.Active) return;
        FreeSetMode(true);
        _free.SetCarFrame(false, Godot.Position(_carPosition), Godot.Rotation(_carRotation));
        FreeCameraNotice?.Invoke(FreeDescription);
    }

    /// <summary>Replace la caméra libre sur la pose 3/4 avant par défaut.</summary>
    public void ResetFreeCamera()
    {
        if (!_free.Active) return;
        _free.Reset(Godot.Rotation(_carRotation));
        _listenerResetFrames = 3;
        FreeCameraNotice?.Invoke(FreeDescription);
    }

    public void FreeLook(float dxPixels, float dyPixels) => _free.Look(dxPixels, dyPixels);
    public void FreePan(float dxPixels, float dyPixels) => _free.Pan(dxPixels, dyPixels, Godot.Rotation(_carRotation));
    public void FreeZoom(float notches) => _free.Zoom(notches);
    public void FreeAdjustFov(float notches) => _free.AdjustFov(notches);
    public void FreeAdjustFlySpeed(float notches) => _free.AdjustFlySpeed(notches);
    public void FreeAddAngles(float yawRadians, float pitchRadians) => _free.AddAngles(yawRadians, pitchRadians);
    public void FreeSnap() => _free.Snap();

    /// <summary>Vol libre hors image (vérification) : axes dans le repère de la caméra libre.</summary>
    public void FreeFly(Vector3 axes, bool fast, bool slow, float dt) => _free.Fly(axes, fast, slow, dt);

    public void FreeSetMode(bool fly) => _free.SetMode(fly ? FreeCameraMode.Fly : FreeCameraMode.Orbit,
        Godot.Position(_carPosition), Godot.Rotation(_carRotation));

    /// <summary>Tab : orbite et vol alternent. Renvoie vrai en vol (le glisser du milieu s'arrête).</summary>
    public bool FreeToggleMode()
    {
        FreeSetMode(_free.Mode == FreeCameraMode.Orbit);
        FreeCameraNotice?.Invoke(FreeDescription);
        return _free.Mode == FreeCameraMode.Fly;
    }

    public void FreeToggleCarFrame()
    {
        _free.SetCarFrame(!_free.CarFrame, Godot.Position(_carPosition), Godot.Rotation(_carRotation));
        FreeCameraNotice?.Invoke(FreeDescription);
    }

    /// <summary>Pose de la caméra libre pour une pose de caisse donnée (aussi utilisée par la vérification).</summary>
    public CameraPose PresentFree(Vector3 carPositionIso, Quaternion carRotationIso, double delta)
    {
        _carPosition = carPositionIso;
        _carRotation = Quaternion.Normalize(carRotationIso);
        _hasPose = true;
        return PresentFree(default, delta);
    }

    private CameraPose PresentFree(in FreeCameraInput input, double delta)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        Vector3 carPosition = Godot.Position(_carPosition);
        Quaternion carRotation = Godot.Rotation(_carRotation);
        if (_freeRecenter)
        {
            _freeRecenter = false;
            _listenerResetFrames = 3;
            if (!_free.CarFrame && _free.Mode == FreeCameraMode.Fly) _free.Reset(carRotation);
        }
        if (input.Fly && _free.Mode == FreeCameraMode.Fly) _free.Fly(input.FlyAxes, input.Fast, input.Slow, dt);
        _free.Update(dt);
        _free.Evaluate(carPosition, carRotation, out Vector3 position, out Quaternion rotation);
        _fov = _free.FovDegrees;
        return Store(Godot.ToIsoPosition(position), IsoFromGodot(rotation), _fov);
    }

    private float? FreeGroundHeight(Vector3 godotPosition) =>
        _groundHeightIso is null ? null : _groundHeightIso(Godot.ToIsoPosition(godotPosition));

    /// <summary>Rotation ISO équivalente à une rotation du repère Godot (inverse de <see cref="EngineCoordinates.Rotation"/>).</summary>
    public static Quaternion IsoFromGodot(Quaternion godot) => Godot.ToIsoRotation(godot);

    // ---- outils --------------------------------------------------------------------------------------------------

    /// <summary>Décalage du siège (avance, hauteur) dans le repère de la caisse.</summary>
    private Vector3 SeatOffset() => new(_seat.ForwardMeters, 0f, _seat.UpMeters);

    /// <summary>Caméra fixée à la caisse : pose = pose de la caisse * (rotation locale, position locale).</summary>
    private CameraPose Mounted(Quaternion localRotation, Vector3 localPosition, float fov) =>
        Store(_carPosition + Vector3.Transform(localPosition, _carRotation), _carRotation * localRotation, fov);

    private CameraPose Store(Vector3 position, Quaternion rotation, float fov)
    {
        _cameraPosition = position;
        _cameraRotation = rotation;
        return new CameraPose(position, rotation, fov);
    }

    /// <summary>Regarde <paramref name="target"/> avec +Z en haut (équivalent ISO de <c>Node3D.LookAt</c>).</summary>
    private static Quaternion LookAt(Vector3 from, Vector3 target)
    {
        Vector3 forward = Vector3.Normalize(target - from);
        Vector3 left = Vector3.Normalize(Vector3.Cross(UpAxis, forward));
        Vector3 up = Vector3.Cross(forward, left);
        Matrix4x4 basis = new(forward.X, forward.Y, forward.Z, 0f, left.X, left.Y, left.Z, 0f, up.X, up.Y, up.Z, 0f, 0f, 0f, 0f, 1f);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis));
    }

    private static Quaternion Rotation(Vector3 axis, float angle) => Quaternion.CreateFromAxisAngle(axis, angle);

    // Mêmes formules que Godot (Mathf.Lerp, Vector3.Lerp, Mathf.DegToRad) : from + (to - from) * weight.
    private static float Lerp(float from, float to, float weight) => from + (to - from) * weight;
    private static Vector3 Lerp(Vector3 from, Vector3 to, float weight) =>
        new(Lerp(from.X, to.X, weight), Lerp(from.Y, to.Y, weight), Lerp(from.Z, to.Z, weight));
    private static float DegToRad(float degrees) => (float)(degrees * 0.0174532925199432957692369077);
}
