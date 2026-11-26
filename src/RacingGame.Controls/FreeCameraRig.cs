using System.Numerics;

namespace RacingGame.Controls;

public enum FreeCameraMode { Orbit, Fly }

/// <summary>Réglages de la caméra libre (aucune persistance). Repère : celui de Godot (Y vers le haut, la caméra regarde -Z).</summary>
public sealed record FreeCameraSettings
{
    /// <summary>Sensibilité de la souris, en radians par pixel. Défaut 0,0025 (≈ 0,14°/px).</summary>
    public float MouseSensitivityRadPerPixel { get; init; } = 0.0025f;
    /// <summary>Déplacement du pivot au clic du milieu, en mètres par pixel et par mètre de distance. Défaut 0,0012.</summary>
    public float PanMetersPerPixelPerMeter { get; init; } = 0.0012f;
    /// <summary>Distance minimale du mode orbite, en mètres. Défaut 0,5.</summary>
    public float DistanceMinMeters { get; init; } = 0.5f;
    /// <summary>Distance maximale du mode orbite, en mètres. Défaut 30.</summary>
    public float DistanceMaxMeters { get; init; } = 30f;
    /// <summary>Distance de la pose par défaut, en mètres. Défaut 7.</summary>
    public float DefaultDistanceMeters { get; init; } = 7f;
    /// <summary>Facteur de distance par cran de molette (progression exponentielle). Défaut 1,12.</summary>
    public float ZoomFactorPerNotch { get; init; } = 1.12f;
    /// <summary>Vitesse de base du vol libre, en m/s. Défaut 6.</summary>
    public float FlySpeedMps { get; init; } = 6f;
    /// <summary>Bornes de la vitesse de base du vol libre, en m/s. Défaut 0,25 à 200.</summary>
    public float FlySpeedMinMps { get; init; } = 0.25f;
    public float FlySpeedMaxMps { get; init; } = 200f;
    /// <summary>Facteur de vitesse par cran de molette (clic droit maintenu). Défaut 1,25.</summary>
    public float FlySpeedFactorPerNotch { get; init; } = 1.25f;
    /// <summary>Multiplicateurs de vitesse avec Maj et Alt. Défaut ×4 et ×0,25.</summary>
    public float FastMultiplier { get; init; } = 4f;
    public float SlowMultiplier { get; init; } = 0.25f;
    /// <summary>Bornes du champ de vision vertical, en degrés. Défaut 20 à 100.</summary>
    public float FovMinDegrees { get; init; } = 20f;
    public float FovMaxDegrees { get; init; } = 100f;
    /// <summary>Pas de champ de vision par cran (Ctrl + molette), en degrés. Défaut 2,5.</summary>
    public float FovStepDegrees { get; init; } = 2.5f;
    /// <summary>Raideur du lissage exponentiel de la rotation et du zoom, en 1/s. Défaut 20 et 14.</summary>
    public float RotationSmoothingRate { get; init; } = 20f;
    public float ZoomSmoothingRate { get; init; } = 14f;
    /// <summary>Pivot de l'orbite dans le repère de la voiture (centre de la carrosserie), en mètres. Défaut (0 ; 0,6 ; 0).</summary>
    public Vector3 PivotLocal { get; init; } = new(0f, 0.6f, 0f);
    /// <summary>Pose 3/4 avant : lacet (repère voiture) et élévation de la caméra, en degrés. Défaut 145 et 15.</summary>
    public float ResetYawDegrees { get; init; } = 145f;
    public float ResetElevationDegrees { get; init; } = 15f;
    /// <summary>Orbite : l'angle suit l'orientation de la voiture. Vol : repère attaché à la voiture. Défaut vrai.</summary>
    public bool CarFrame { get; init; } = true;
    /// <summary>Garde au sol : hauteur minimale de la caméra au-dessus de la piste, en mètres. Défaut 0,15.</summary>
    public float GroundClearanceMeters { get; init; } = 0.15f;
    /// <summary>Sans échantillon de piste ni hauteur valide connue : la piste est supposée à cette distance sous l'origine de la voiture, en mètres. Défaut 0,3.</summary>
    public float FallbackGroundBelowCarMeters { get; init; } = 0.3f;
    /// <summary>Raideur de la descente du plancher quand la piste s'abaisse (la montée est immédiate), en 1/s. Défaut 8.</summary>
    public float GroundFloorFallRate { get; init; } = 8f;
}

/// <summary>Logique pure de la caméra libre (sans nœud Godot). Le tangage est celui du regard (positif vers le haut), borné à ±89°.
/// Le suivi de la voiture n'est jamais lissé : seuls le lacet, le tangage et la distance le sont.</summary>
public sealed class FreeCameraRig
{
    public const float MaxPitchRadians = 89f * MathF.PI / 180f;
    private static readonly Vector3 Forward = new(0f, 0f, -1f);

    private float _yaw, _pitch, _distance;
    private float _yawTarget, _pitchTarget, _distanceTarget;
    private Vector3 _pivotLocal;
    private Vector3 _flyPosition;
    private float _dt, _floor, _lastGround;
    private bool _hasFloor, _hasGround;

    public FreeCameraRig(FreeCameraSettings? settings = null)
    {
        Settings = settings ?? new();
        FovDegrees = 72f;
        FlySpeedMps = Settings.FlySpeedMps;
        CarFrame = Settings.CarFrame;
    }

    public FreeCameraSettings Settings { get; }
    /// <summary>Hauteur de la piste (axe Y du repère de la caméra) sous une position monde ; null sans échantillon. Sans délégué, aucune contrainte.</summary>
    public Func<Vector3, float?>? GroundHeight { get; set; }
    public bool Active { get; private set; }
    public FreeCameraMode Mode { get; private set; }
    /// <summary>Orbite : angle dans le repère de la voiture. Vol : caméra attachée à la voiture. Sinon repère du monde.</summary>
    public bool CarFrame { get; private set; }
    public float FovDegrees { get; private set; }
    public float FlySpeedMps { get; private set; }
    public float DistanceMeters => _distance;
    public float YawRadians => _yaw;
    /// <summary>Tangage du regard lissé, en radians (positif vers le haut).</summary>
    public float PitchRadians => _pitch;
    /// <summary>Élévation de la caméra par rapport au pivot, en degrés (négative sous la voiture).</summary>
    public float ElevationDegrees => -_pitch * 180f / MathF.PI;

    /// <summary>Démarre à la pose de la caméra courante, sans saut : le pivot est placé sur l'axe de visée.</summary>
    public void Enter(Vector3 carPosition, Quaternion carRotation, Vector3 cameraPosition, Quaternion cameraRotation, float fovDegrees)
    {
        Active = true;
        Mode = FreeCameraMode.Orbit;
        CarFrame = Settings.CarFrame;
        FlySpeedMps = Settings.FlySpeedMps;
        FovDegrees = Math.Clamp(fovDegrees, Settings.FovMinDegrees, Settings.FovMaxDegrees);
        Vector3 forward = Vector3.Transform(Forward, cameraRotation);
        Vector3 center = carPosition + Vector3.Transform(Settings.PivotLocal, carRotation);
        float distance = Math.Clamp(Vector3.Dot(center - cameraPosition, forward), Settings.DistanceMinMeters, Settings.DistanceMaxMeters);
        Vector3 pivot = cameraPosition + forward * distance;
        _pivotLocal = Vector3.Transform(pivot - carPosition, Quaternion.Inverse(carRotation));
        SetAnglesFromWorldForward(forward, carRotation);
        _distance = _distanceTarget = distance;
        Snap();
        _hasFloor = _hasGround = false;
    }

    public void Exit() => Active = false;

    /// <summary>Remplace la pose par la vue 3/4 avant par défaut (orbite, sans lissage).</summary>
    public void Reset(Quaternion carRotation)
    {
        Mode = FreeCameraMode.Orbit;
        _pivotLocal = Settings.PivotLocal;
        _yawTarget = Settings.ResetYawDegrees * MathF.PI / 180f + (CarFrame ? 0f : Heading(carRotation));
        _pitchTarget = -Settings.ResetElevationDegrees * MathF.PI / 180f;
        _distanceTarget = Math.Clamp(Settings.DefaultDistanceMeters, Settings.DistanceMinMeters, Settings.DistanceMaxMeters);
        Snap();
    }

    public void Snap()
    {
        _yaw = _yawTarget;
        _pitch = _pitchTarget;
        _distance = _distanceTarget;
    }

    public void AddAngles(float yawRadians, float pitchRadians)
    {
        _yawTarget += yawRadians;
        _pitchTarget = Math.Clamp(_pitchTarget + pitchRadians, -MaxPitchRadians, MaxPitchRadians);
    }

    /// <summary>Glisser de la souris : vers la droite tourne à droite, vers le bas regarde vers le bas.</summary>
    public void Look(float dxPixels, float dyPixels)
    {
        float s = Settings.MouseSensitivityRadPerPixel;
        AddAngles(-dxPixels * s, -dyPixels * s);
    }

    /// <summary>Molette en orbite : un cran positif rapproche (progression exponentielle).</summary>
    public void Zoom(float notches) => _distanceTarget = Math.Clamp(_distanceTarget * MathF.Pow(Settings.ZoomFactorPerNotch, -notches),
        Settings.DistanceMinMeters, Settings.DistanceMaxMeters);

    public void AdjustFov(float notches) => FovDegrees = Math.Clamp(FovDegrees + notches * Settings.FovStepDegrees,
        Settings.FovMinDegrees, Settings.FovMaxDegrees);

    public void AdjustFlySpeed(float notches) => FlySpeedMps = Math.Clamp(FlySpeedMps * MathF.Pow(Settings.FlySpeedFactorPerNotch, notches),
        Settings.FlySpeedMinMps, Settings.FlySpeedMaxMps);

    /// <summary>Déplace le pivot dans le plan de la caméra (orbite uniquement).</summary>
    public void Pan(float dxPixels, float dyPixels, Quaternion carRotation)
    {
        if (Mode != FreeCameraMode.Orbit) return;
        Quaternion rotation = WorldRotation(carRotation);
        Vector3 right = Vector3.Transform(Vector3.UnitX, rotation), up = Vector3.Transform(Vector3.UnitY, rotation);
        float scale = _distance * Settings.PanMetersPerPixelPerMeter;
        _pivotLocal += Vector3.Transform((-right * dxPixels + up * dyPixels) * scale, Quaternion.Inverse(carRotation));
    }

    /// <summary>Vol libre : x droite, y haut (axe vertical du repère), z avant selon la visée.</summary>
    public void Fly(Vector3 axes, bool fast, bool slow, float dt)
    {
        if (Mode != FreeCameraMode.Fly || axes == Vector3.Zero || dt <= 0f) return;
        float speed = FlySpeedMps * (fast ? Settings.FastMultiplier : 1f) * (slow ? Settings.SlowMultiplier : 1f);
        Quaternion view = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, _pitch);
        Vector3 move = Vector3.Transform(Vector3.UnitX, view) * axes.X + Vector3.UnitY * axes.Y + Vector3.Transform(Forward, view) * axes.Z;
        if (move.LengthSquared() > 1f) move = Vector3.Normalize(move);
        _flyPosition += move * speed * dt;
    }

    /// <summary>Bascule orbite/vol en conservant la pose affichée.</summary>
    public void SetMode(FreeCameraMode mode, Vector3 carPosition, Quaternion carRotation)
    {
        if (mode == Mode) return;
        Evaluate(carPosition, carRotation, out Vector3 position, out Quaternion rotation);
        Mode = mode;
        if (mode == FreeCameraMode.Fly)
            _flyPosition = ToFrame(position, carPosition, carRotation);
        else
        {
            _distanceTarget = _distance = Math.Clamp(_distance, Settings.DistanceMinMeters, Settings.DistanceMaxMeters);
            Vector3 pivot = position + Vector3.Transform(Forward, rotation) * _distance;
            _pivotLocal = Vector3.Transform(pivot - carPosition, Quaternion.Inverse(carRotation));
        }
    }

    /// <summary>Change de repère (voiture / monde) en conservant la position et la direction de visée.</summary>
    public void SetCarFrame(bool carFrame, Vector3 carPosition, Quaternion carRotation)
    {
        if (carFrame == CarFrame) return;
        Evaluate(carPosition, carRotation, out Vector3 position, out Quaternion rotation);
        CarFrame = carFrame;
        SetAnglesFromWorldForward(Vector3.Transform(Forward, rotation), carRotation);
        _yaw = _yawTarget;
        _pitch = _pitchTarget;
        if (Mode == FreeCameraMode.Fly) _flyPosition = ToFrame(position, carPosition, carRotation);
    }

    /// <summary>Lissage exponentiel indépendant du framerate (rotation et distance seulement).</summary>
    public void Update(float dt)
    {
        if (dt <= 0f) return;
        _dt = dt;
        float rotation = 1f - MathF.Exp(-Settings.RotationSmoothingRate * dt);
        float zoom = 1f - MathF.Exp(-Settings.ZoomSmoothingRate * dt);
        _yaw += (_yawTarget - _yaw) * rotation;
        _pitch += (_pitchTarget - _pitch) * rotation;
        _distance += (_distanceTarget - _distance) * zoom;
    }

    public Vector3 Pivot(Vector3 carPosition, Quaternion carRotation) => carPosition + Vector3.Transform(_pivotLocal, carRotation);

    /// <summary>Pose monde de la caméra pour la pose courante de la voiture, contrainte au-dessus de la piste. En vol, la position
    /// interne est ramenée à la position contrainte (aucune dérive quand la contrainte se relâche).</summary>
    public void Evaluate(Vector3 carPosition, Quaternion carRotation, out Vector3 position, out Quaternion rotation)
    {
        rotation = WorldRotation(carRotation);
        bool orbit = Mode == FreeCameraMode.Orbit;
        Vector3 pivot = Pivot(carPosition, carRotation);
        Vector3 forward = Vector3.Transform(Forward, rotation);
        position = orbit ? pivot - forward * _distance
            : CarFrame ? carPosition + Vector3.Transform(_flyPosition, carRotation) : _flyPosition;
        if (!TryFloor(position, carPosition, out float minimum) || position.Y >= minimum) return;
        position.Y = minimum;
        if (!orbit)
        {
            _flyPosition = ToFrame(position, carPosition, carRotation);
            return;
        }
        // Orbite : on remonte la caméra et on garde la visée sur le pivot ; l'élévation mémorisée n'est pas modifiée.
        Vector3 toPivot = pivot - position;
        float length = toPivot.Length();
        if (length < 1e-3f) return;
        rotation = ShortestArc(forward, toPivot / length) * rotation;
    }

    /// <summary>Altitude minimale de la caméra : piste + garde au sol. Sans échantillon : dernière hauteur valide, puis voiture moins
    /// <see cref="FreeCameraSettings.FallbackGroundBelowCarMeters"/>. Le plancher monte aussitôt mais ne descend que progressivement.</summary>
    private bool TryFloor(Vector3 position, Vector3 carPosition, out float minimum)
    {
        minimum = 0f;
        if (GroundHeight is not { } query) return false;
        float raw;
        if (query(position) is { } height && float.IsFinite(height))
        {
            raw = _lastGround = height;
            _hasGround = true;
        }
        else raw = _hasGround ? _lastGround : carPosition.Y - Settings.FallbackGroundBelowCarMeters;
        if (!_hasFloor || raw >= _floor) _floor = raw;
        else _floor += (raw - _floor) * (1f - MathF.Exp(-Settings.GroundFloorFallRate * _dt));
        _hasFloor = true;
        _dt = 0f;
        minimum = _floor + Settings.GroundClearanceMeters;
        return true;
    }

    private static Quaternion ShortestArc(Vector3 from, Vector3 to)
    {
        Vector3 axis = Vector3.Cross(from, to);
        float sine = axis.Length();
        if (sine < 1e-6f) return Quaternion.Identity;
        return Quaternion.CreateFromAxisAngle(axis / sine, MathF.Atan2(sine, Vector3.Dot(from, to)));
    }

    private Quaternion WorldRotation(Quaternion carRotation) =>
        (CarFrame ? carRotation : Quaternion.Identity) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, _yaw) *
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, _pitch);

    private Vector3 ToFrame(Vector3 world, Vector3 carPosition, Quaternion carRotation) =>
        CarFrame ? Vector3.Transform(world - carPosition, Quaternion.Inverse(carRotation)) : world;

    private void SetAnglesFromWorldForward(Vector3 worldForward, Quaternion carRotation)
    {
        Vector3 f = CarFrame ? Vector3.Transform(worldForward, Quaternion.Inverse(carRotation)) : worldForward;
        _yawTarget = MathF.Atan2(-f.X, -f.Z);
        _pitchTarget = Math.Clamp(MathF.Asin(Math.Clamp(f.Y, -1f, 1f)), -MaxPitchRadians, MaxPitchRadians);
    }

    private static float Heading(Quaternion rotation)
    {
        Vector3 f = Vector3.Transform(Forward, rotation);
        return MathF.Atan2(-f.X, -f.Z);
    }
}
