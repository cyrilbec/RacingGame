using System.Buffers.Binary;
using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Une pose de tête lue d'un paquet OpenTrack : x, y, z en cm, lacet, tangage, roulis en degrés (valeurs brutes, finies).</summary>
public readonly record struct HeadPoseSample(double XCm, double YCm, double ZCm, double YawDegrees, double PitchDegrees, double RollDegrees);

/// <summary>Décodage du paquet UDP « OpenTrack over UDP » : six doubles little-endian, 48 octets exactement.</summary>
public static class OpenTrackPacket
{
    public const int Size = 48;
    /// <summary>Au-delà de ces valeurs brutes, le paquet est refusé comme absurde (cm, degrés).</summary>
    public const double MaxPositionCm = 1000d, MaxAngleDegrees = 720d;

    /// <summary>Faux si la taille n'est pas 48, si une valeur n'est pas finie ou si elle dépasse les bornes brutes.</summary>
    public static bool TryParse(ReadOnlySpan<byte> data, out HeadPoseSample sample)
    {
        sample = default;
        if (data.Length != Size) return false;
        double x = BinaryPrimitives.ReadDoubleLittleEndian(data[..8]);
        double y = BinaryPrimitives.ReadDoubleLittleEndian(data[8..16]);
        double z = BinaryPrimitives.ReadDoubleLittleEndian(data[16..24]);
        double yaw = BinaryPrimitives.ReadDoubleLittleEndian(data[24..32]);
        double pitch = BinaryPrimitives.ReadDoubleLittleEndian(data[32..40]);
        double roll = BinaryPrimitives.ReadDoubleLittleEndian(data[40..48]);
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) || !double.IsFinite(yaw) || !double.IsFinite(pitch) || !double.IsFinite(roll))
            return false;
        if (Math.Abs(x) > MaxPositionCm || Math.Abs(y) > MaxPositionCm || Math.Abs(z) > MaxPositionCm
            || Math.Abs(yaw) > MaxAngleDegrees || Math.Abs(pitch) > MaxAngleDegrees || Math.Abs(roll) > MaxAngleDegrees)
            return false;
        sample = new HeadPoseSample(x, y, z, yaw, pitch, roll);
        return true;
    }
}

/// <summary>
/// Pose de tête de la vue d'après le suivi : bornée, recentrable, lissée légèrement, ramenée au centre quand le flux s'arrête.
/// Hypothèse d'axes d'OpenTrack (à vérifier avec un casque réel, d'où les trois inversions du lacet, du tangage et du roulis) : x vers
/// la droite, y vers le haut, z vers l'arrière ; lacet positif vers la gauche, tangage positif vers le haut, roulis positif vers la droite.
/// Sortie : décalage en repère ISO de la caisse (X avant, Y gauche, Z haut), en mètres ; angles dans les sens de <see cref="CameraRig"/>
/// (lacet à gauche, tangage vers le bas, roulis à gauche), en radians. Aucune allocation.
/// </summary>
public sealed class HeadTrackingFilter
{
    /// <summary>Bornes de la pose utile : décalage par axe (cm) et angles (degrés).</summary>
    public const double MaxOffsetXCm = 25d, MaxOffsetYCm = 15d, MaxOffsetZCm = 30d, MaxYawDegrees = 120d, MaxPitchDegrees = 60d, MaxRollDegrees = 45d;
    /// <summary>Lissage léger de la pose suivie, en secondes.</summary>
    public const float SmoothingSeconds = 0.025f;
    /// <summary>Silence du flux, en secondes, au bout duquel la tête revient au centre.</summary>
    public const double StaleSeconds = 0.5d;
    /// <summary>Constante de temps du retour au centre, en secondes.</summary>
    public const float ReturnSeconds = 0.4f;

    private HeadPoseSample _smoothed, _center;
    private bool _hasSmoothed, _recenterPending;
    private float _weight;

    public Vector3 OffsetIso { get; private set; }
    public float YawLeftRad { get; private set; }
    public float PitchDownRad { get; private set; }
    public float RollLeftRad { get; private set; }

    /// <summary>Vrai tant que la pose suivie pèse sur la vue (flux récent).</summary>
    public bool Active => _weight > 1e-3f;

    /// <summary>Le prochain échantillon devient le centre.</summary>
    public void Recenter() => _recenterPending = true;

    public void Reset()
    {
        _smoothed = _center = default;
        _hasSmoothed = _recenterPending = false;
        _weight = 0f;
        OffsetIso = default;
        YawLeftRad = PitchDownRad = RollLeftRad = 0f;
    }

    /// <param name="hasSample"><paramref name="sample"/> est valide.</param>
    /// <param name="sampleAgeSeconds">Âge du dernier paquet reçu ; au-delà de <see cref="StaleSeconds"/> la tête revient au centre.</param>
    public void Update(float deltaSeconds, bool hasSample, in HeadPoseSample sample, double sampleAgeSeconds,
        bool invertYaw, bool invertPitch, bool invertRoll)
    {
        float dt = float.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0f, 0.1f) : 0f;
        bool fresh = hasSample && sampleAgeSeconds <= StaleSeconds;
        if (fresh)
        {
            if (!_hasSmoothed)
            {
                _smoothed = sample;
                _hasSmoothed = true;
            }
            else
            {
                double w = 1d - Math.Exp(-dt / SmoothingSeconds);
                _smoothed = new HeadPoseSample(
                    _smoothed.XCm + (sample.XCm - _smoothed.XCm) * w, _smoothed.YCm + (sample.YCm - _smoothed.YCm) * w,
                    _smoothed.ZCm + (sample.ZCm - _smoothed.ZCm) * w, _smoothed.YawDegrees + (sample.YawDegrees - _smoothed.YawDegrees) * w,
                    _smoothed.PitchDegrees + (sample.PitchDegrees - _smoothed.PitchDegrees) * w,
                    _smoothed.RollDegrees + (sample.RollDegrees - _smoothed.RollDegrees) * w);
            }
            if (_recenterPending)
            {
                _center = sample;
                _smoothed = sample;
                _recenterPending = false;
            }
        }

        _weight += ((fresh ? 1f : 0f) - _weight) * (1f - MathF.Exp(-dt / (fresh ? SmoothingSeconds : ReturnSeconds)));
        if (!_hasSmoothed || _weight < 1e-3f)
        {
            if (_weight < 1e-3f) _weight = 0f;
            OffsetIso = default;
            YawLeftRad = PitchDownRad = RollLeftRad = 0f;
            return;
        }

        double x = Math.Clamp(_smoothed.XCm - _center.XCm, -MaxOffsetXCm, MaxOffsetXCm);
        double y = Math.Clamp(_smoothed.YCm - _center.YCm, -MaxOffsetYCm, MaxOffsetYCm);
        double z = Math.Clamp(_smoothed.ZCm - _center.ZCm, -MaxOffsetZCm, MaxOffsetZCm);
        double yaw = Math.Clamp(_smoothed.YawDegrees - _center.YawDegrees, -MaxYawDegrees, MaxYawDegrees) * (invertYaw ? -1d : 1d);
        double pitch = Math.Clamp(_smoothed.PitchDegrees - _center.PitchDegrees, -MaxPitchDegrees, MaxPitchDegrees) * (invertPitch ? -1d : 1d);
        double roll = Math.Clamp(_smoothed.RollDegrees - _center.RollDegrees, -MaxRollDegrees, MaxRollDegrees) * (invertRoll ? -1d : 1d);
        const double toRad = Math.PI / 180d;
        // ISO : avant = -z (z vers l'arrière), gauche = -x (x vers la droite), haut = +y.
        OffsetIso = new Vector3((float)(-z * 0.01d), (float)(-x * 0.01d), (float)(y * 0.01d)) * _weight;
        YawLeftRad = (float)(yaw * toRad) * _weight;
        PitchDownRad = (float)(-pitch * toRad) * _weight;
        RollLeftRad = (float)(-roll * toRad) * _weight;
    }
}
